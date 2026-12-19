using System;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using ReservationPro.Parser;
using ReservationPro.Security;

namespace ReservationPro.Controllers
{
    /// <summary>
    /// Darsoft super admin only (hidden from admins): re-fetch any date range of decisions from the national
    /// system, re-parse them, insert what is missing and re-match. The logs/statistics page is shared with admins
    /// (DecisionImport/Logs).
    /// </summary>
    [Authorize(Roles = SuperAdmin.Role)]
    public class SuperAdminController : Controller
    {
        /// the national system serves decisions from this date on (older ranges are refused to avoid typos like 0202)
        private static readonly DateTime MinDate = new DateTime(2015, 1, 1);
        private const int MaxRangeDays = 3 * 366;

        private readonly DecisionJobQueue _jobs;
        private readonly ILogger<SuperAdminController> _logger;

        public SuperAdminController(DecisionJobQueue jobs, ILogger<SuperAdminController> logger)
        {
            _jobs = jobs;
            _logger = logger;
        }

        public sealed class IndexViewModel
        {
            public System.Collections.Generic.IReadOnlyList<DecisionJob> Jobs { get; set; }
            public DecisionJob SelectedJob { get; set; }
        }

        [HttpGet]
        public IActionResult Index(int? job)
        {
            var refetchJobs = _jobs.Recent.Where(j => j.Kind == DecisionJobKind.RefetchRange).ToList();
            return View(new IndexViewModel
            {
                Jobs = refetchJobs,
                SelectedJob = job.HasValue ? _jobs.Find(job.Value) : refetchJobs.FirstOrDefault(),
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Refetch(DateTime? from, DateTime? to, int chunkDays = 7, bool fullRematch = false, long? resolvesLogId = null)
        {
            string error = null;
            if (!from.HasValue || !to.HasValue) error = "الرجاء تحديد تاريخ البداية والنهاية.";
            else if (from.Value.Date > to.Value.Date) error = "تاريخ البداية بعد تاريخ النهاية.";
            else if (from.Value.Date < MinDate) error = "تاريخ البداية قديم جداً.";
            else if (to.Value.Date > DateTime.Today) error = "تاريخ النهاية في المستقبل.";
            else if ((to.Value.Date - from.Value.Date).TotalDays > MaxRangeDays) error = "الفترة أطول من 3 سنوات، الرجاء تقسيمها.";
            if (error != null)
            {
                TempData["Error"] = error;
                return resolvesLogId.HasValue ? RedirectToAction("Logs", "DecisionImport") : RedirectToAction(nameof(Index));
            }

            var job = new DecisionJob
            {
                Kind = DecisionJobKind.RefetchRange,
                Title = $"إعادة سحب القرارات من {from.Value:yyyy/MM/dd} إلى {to.Value:yyyy/MM/dd}",
                From = from.Value.Date,
                To = to.Value.Date,
                ChunkDays = Math.Clamp(chunkDays, 1, 31),
                FullRematchAfter = fullRematch,
                RequestedBy = User?.Identity?.Name,
            };
            if (resolvesLogId.HasValue) job.ResolvesLogIds.Add(resolvesLogId.Value);
            _jobs.Enqueue(job);
            _logger.LogInformation("[SuperAdmin] {User} re-fetch {From:yyyy-MM-dd} → {To:yyyy-MM-dd} (chunk {Chunk}, full rematch {Full}) → job {Job}",
                job.RequestedBy, job.From, job.To, job.ChunkDays, fullRematch, job.Id);
            TempData["Message"] = "بدأت إعادة السحب: تحميل القرارات من المنظومة الوطنية، قراءتها، إدخال الناقص فقط، ثم المطابقة. تتحدث هذه الصفحة تلقائياً.";
            return RedirectToAction(nameof(Index), new { job = job.Id });
        }
    }
}
