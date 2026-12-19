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

        public sealed class LogsBucket
        {
            public DateTime Start { get; set; }
            public int Downloads { get; set; }
            public int DecisionsInserted { get; set; }
            public int DetailsAdded { get; set; }
            public int NewMatches { get; set; }
            public int Failures { get; set; }
        }

        public sealed class LogsViewModel
        {
            public DateTime Day { get; set; }
            public System.Collections.Generic.List<LogsBucket> Buckets { get; set; } = new System.Collections.Generic.List<LogsBucket>();
            public System.Collections.Generic.List<SyncLog> Failures { get; set; } = new System.Collections.Generic.List<SyncLog>();
            public System.Collections.Generic.List<SyncLog> Recent { get; set; } = new System.Collections.Generic.List<SyncLog>();
            public bool DownloadEnabled { get; set; }
            public int IntervalMinutes { get; set; }
            public bool ServiceAlive { get; set; }
            public bool ServiceStarting { get; set; }
            public int DayDecisionsInserted { get; set; }
            public int DayDetailsAdded { get; set; }
            public int DayNewMatches { get; set; }
            public int DayDownloads { get; set; }
            public int DayFailures { get; set; }
            public int PendingPersons { get; set; }
            public int PendingCustomers { get; set; }
            public bool ShowResolved { get; set; }
            public string Error { get; set; }
        }

        /// Logs and statistics: decisions inserted every 15 minutes, matching state, failures that need a re-fetch.
        [HttpGet]
        public async Task<IActionResult> Logs(DateTime? day, bool showResolved = false, [FromServices] IConfiguration configuration = null)
        {
            var model = new LogsViewModel { Day = (day ?? DateTime.Now).Date, ShowResolved = showResolved };
            model.IntervalMinutes = int.TryParse(configuration?["SKBApp:ParserTimedHostedServiceTimeIntervalMinutes"], out var m) && m > 0 ? m : 10;
            model.DownloadEnabled = !string.Equals(configuration?["SKBApp:DownloadEnabled"], "false", StringComparison.OrdinalIgnoreCase);
            var last = ParserTimedHostedService.LastCycleFinished ?? ParserTimedHostedService.LastCycleStarted;
            model.ServiceAlive = last.HasValue && DateTimeOffset.UtcNow - last.Value < TimeSpan.FromMinutes(model.IntervalMinutes * 2 + 2);
            var upFor = DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime;
            model.ServiceStarting = !last.HasValue && upFor < TimeSpan.FromMinutes(model.IntervalMinutes * 2 + 2);

            for (var t = model.Day; t < model.Day.AddDays(1); t = t.AddMinutes(15))
                model.Buckets.Add(new LogsBucket { Start = t });
            try
            {
                var from = new DateTimeOffset(model.Day);
                var to = from.AddDays(1);
                var dayLogs = await _appDb.SyncLogs.AsNoTracking()
                    .Where(l => l.StartedAt >= from && l.StartedAt < to)
                    .ToListAsync();
                foreach (var l in dayLogs)
                {
                    var local = l.StartedAt.ToLocalTime().DateTime;
                    var index = (int)((local - model.Day).TotalMinutes / 15);
                    if (index < 0 || index >= model.Buckets.Count) continue;
                    var b = model.Buckets[index];
                    if (l.Kind == SyncLogKind.Download && l.Status != SyncLogStatus.Failed) b.Downloads++;
                    if (l.Kind == SyncLogKind.Import)
                    {
                        b.DecisionsInserted += l.DecisionsInserted ?? 0;
                        b.DetailsAdded += l.DetailsAdded ?? 0;
                    }
                    if (l.Kind == SyncLogKind.Match) b.NewMatches += l.NewMatches ?? 0;
                    if (l.Status == SyncLogStatus.Failed && l.Kind != SyncLogKind.Refetch) b.Failures++; // a re-fetch summary repeats its windows' failures
                }
                model.DayDownloads = model.Buckets.Sum(b => b.Downloads);
                model.DayDecisionsInserted = model.Buckets.Sum(b => b.DecisionsInserted);
                model.DayDetailsAdded = model.Buckets.Sum(b => b.DetailsAdded);
                model.DayNewMatches = model.Buckets.Sum(b => b.NewMatches);
                model.DayFailures = model.Buckets.Sum(b => b.Failures);

                var failures = _appDb.SyncLogs.AsNoTracking().Where(l => l.Status == SyncLogStatus.Failed);
                if (!showResolved) failures = failures.Where(l => !l.Resolved);
                model.Failures = await failures.OrderByDescending(l => l.Id).Take(200).ToListAsync();
                model.Recent = await _appDb.SyncLogs.AsNoTracking().OrderByDescending(l => l.Id).Take(60).ToListAsync();
                model.PendingPersons = await _dataDb.Person.CountAsync(p => !p.FuzzyMatched);
                model.PendingCustomers = await _appDb.BankCustomers.CountAsync(c => !c.FuzzyMatched);
            }
            catch (Exception ex)
            {
                model.Error = ex.Message;
                _logger.LogError(ex, "DecisionImport logs failed");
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
