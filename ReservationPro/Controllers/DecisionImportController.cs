using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ReservationPro.Matching;
using ReservationPro.Models;
using ReservationPro.Parser;
using ReservationPro.Search;

namespace ReservationPro.Controllers
{
    /// <summary>
    /// Admin screen: upload a decisions file (imported in the background, adding only what is missing),
    /// scan all decision files already on the server, re-run the full matching, and see the status of
    /// the national-system download, the import log and the matching.
    /// </summary>
    [Authorize(Roles = "admin")]
    public class DecisionImportController : Controller
    {
        private const long MaxUploadBytes = 1024L * 1024 * 1024; // 1 GB

        private readonly DataDbContext _dataDb;
        private readonly AppDbContext _appDb;
        private readonly DecisionJobQueue _jobs;
        private readonly ILogger<DecisionImportController> _logger;

        public DecisionImportController(DataDbContext dataDb, AppDbContext appDb, DecisionJobQueue jobs, ILogger<DecisionImportController> logger)
        {
            _dataDb = dataDb;
            _appDb = appDb;
            _jobs = jobs;
            _logger = logger;
        }

        public sealed class IndexViewModel
        {
            public System.Collections.Generic.IReadOnlyList<DecisionJob> Jobs { get; set; }
            public System.Collections.Generic.List<SequesterFileLog> Logs { get; set; }
            public DecisionJob SelectedJob { get; set; }
            public int DecisionsCount { get; set; }
            public int PendingPersons { get; set; }
            public int PendingCustomers { get; set; }
            public int CustomersCount { get; set; }
            public int MatchedCustomersCount { get; set; }
            public string StatsError { get; set; }
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? job)
        {
            var model = new IndexViewModel
            {
                Jobs = _jobs.Recent,
                SelectedJob = job.HasValue ? _jobs.Find(job.Value) : _jobs.Recent.FirstOrDefault(),
                Logs = new System.Collections.Generic.List<SequesterFileLog>(),
            };
            try
            {
                model.Logs = await _dataDb.SequesterFileLogs.AsNoTracking().OrderByDescending(l => l.Id).Take(40).ToListAsync();
                model.DecisionsCount = await _dataDb.provisionallySeizedEntities.CountAsync();
                model.PendingPersons = await _dataDb.Person.CountAsync(p => !p.FuzzyMatched);
                model.CustomersCount = await _appDb.BankCustomers.CountAsync();
                model.PendingCustomers = await _appDb.BankCustomers.CountAsync(c => !c.FuzzyMatched);
                model.MatchedCustomersCount = await _appDb.FuzzyMatchedCustomers
                    .Select(f => new { f.OriginalBankCustomerAgentNumber, f.OriginalBankCustomerBasicFileNumber }).Distinct().CountAsync();
            }
            catch (Exception ex)
            {
                // e.g. the Dec 2026 migration was not applied yet
                model.StatsError = ex.Message;
                _logger.LogError(ex, "DecisionImport stats failed");
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxUploadBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
        public async Task<IActionResult> Upload(IFormFile decisionsFile, bool force = false)
        {
            if (decisionsFile == null || decisionsFile.Length == 0)
            {
                TempData["Error"] = "الرجاء اختيار ملف قرارات.";
                return RedirectToAction(nameof(Index));
            }
            var ext = Path.GetExtension(decisionsFile.FileName ?? "").ToLowerInvariant();
            if (ext != ".txt" && ext != ".json")
            {
                TempData["Error"] = "يجب أن يكون الملف بصيغة txt أو json كما يصدر من المنظومة الوطنية.";
                return RedirectToAction(nameof(Index));
            }

            Directory.CreateDirectory(DecisionFileScanner.ManualUploadDirectory);
            var safeName = string.Concat(Path.GetFileNameWithoutExtension(decisionsFile.FileName).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            if (safeName.Length > 80) safeName = safeName.Substring(0, 80);
            var path = Path.Combine(DecisionFileScanner.ManualUploadDirectory, $"{DateTime.Now:yyyyMMdd-HHmmss}_{safeName}{ext}");
            await using (var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
            {
                await decisionsFile.CopyToAsync(fs);
            }

            var kind = DecisionFileReader.Inspect(path, out var preview);
            if (kind == DecisionFileContent.Invalid)
            {
                System.IO.File.Delete(path);
                TempData["Error"] = "الملف ليس ملف قرارات صالح (يجب أن يبدأ بـ [ ). بداية الملف: " + preview;
                return RedirectToAction(nameof(Index));
            }
            if (kind == DecisionFileContent.Empty)
            {
                System.IO.File.Delete(path);
                TempData["Error"] = "الملف فارغ (لا يحتوي قرارات).";
                return RedirectToAction(nameof(Index));
            }

            var job = _jobs.Enqueue(new DecisionJob
            {
                Kind = DecisionJobKind.ImportFile,
                Title = "رفع ملف: " + decisionsFile.FileName,
                FilePath = path,
                Force = force,
                RequestedBy = User?.Identity?.Name,
            });
            _logger.LogInformation("Decisions file uploaded by {User}: {File} ({Bytes} bytes) → job {Job}", User?.Identity?.Name, decisionsFile.FileName, decisionsFile.Length, job.Id);
            TempData["Message"] = "تم استلام الملف وبدأت قراءته وإدخال الجديد فقط. تتحدث هذه الصفحة تلقائياً.";
            return RedirectToAction(nameof(Index), new { job = job.Id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ScanAll(bool force = false)
        {
            var job = _jobs.Enqueue(new DecisionJob
            {
                Kind = DecisionJobKind.ScanAll,
                Title = force ? "فحص كل ملفات القرارات (إعادة قراءة الكل)" : "فحص كل ملفات القرارات الموجودة على الخادم",
                Force = force,
                RequestedBy = User?.Identity?.Name,
            });
            TempData["Message"] = "بدأ فحص ملفات القرارات. سيتم إدخال أي قرار أو شخص غير موجود فقط.";
            return RedirectToAction(nameof(Index), new { job = job.Id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Rematch()
        {
            var job = _jobs.Enqueue(new DecisionJob
            {
                Kind = DecisionJobKind.FullRematch,
                Title = "إعادة مطابقة كل العملاء مع كل القرارات",
                RequestedBy = User?.Identity?.Name,
            });
            TempData["Message"] = "بدأت إعادة المطابقة الكاملة. تضاف المطابقات الجديدة فقط إلى ملف المطابقة.";
            return RedirectToAction(nameof(Index), new { job = job.Id });
        }
    }
}
