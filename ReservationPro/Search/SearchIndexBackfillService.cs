using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReservationPro.Matching;

namespace ReservationPro.Search
{
    /// <summary>
    /// Fills the normalized search columns for rows imported before they existed (or indexed
    /// with older normalization rules). Runs once at startup in the background, in small batches,
    /// and resumes where it stopped after a restart. New imports are indexed at insert time.
    /// </summary>
    public sealed class SearchIndexBackfillService : BackgroundService
    {
        private const int BatchSize = 2000;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SearchIndexBackfillService> _logger;

        public static string Status { get; private set; } = "لم يبدأ";
        public static long Indexed { get; private set; }

        public SearchIndexBackfillService(IConfiguration configuration, ILogger<SearchIndexBackfillService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); } catch (OperationCanceledException) { return; }
            var v = ArabicNormalizer.Version;
            try
            {
                Status = "فهرسة الأشخاص...";
                await BackfillAsync("Person", stoppingToken, async (db, lastId, ct) =>
                {
                    var rows = await db.Person.Where(p => p.PersonId > lastId && (p.SearchIndexVersion == null || p.SearchIndexVersion < v))
                        .OrderBy(p => p.PersonId).Take(BatchSize).ToListAsync(ct);
                    foreach (var p in rows) SearchIndexer.Apply(p);
                    return (rows.Count, rows.Count == 0 ? lastId : rows[^1].PersonId.Value);
                });
                Status = "فهرسة الشركات...";
                await BackfillAsync("LegalPeople", stoppingToken, async (db, lastId, ct) =>
                {
                    var rows = await db.LegalPeople.Where(p => p.LegalPersonId > lastId && (p.SearchIndexVersion == null || p.SearchIndexVersion < v))
                        .OrderBy(p => p.LegalPersonId).Take(BatchSize).ToListAsync(ct);
                    foreach (var p in rows) SearchIndexer.Apply(p);
                    return (rows.Count, rows.Count == 0 ? lastId : rows[^1].LegalPersonId.Value);
                });
                Status = "فهرسة أرقام القرارات...";
                await BackfillAsync("Decisions", stoppingToken, async (db, lastId, ct) =>
                {
                    var rows = await db.provisionallySeizedEntities.Where(p => p.ProvisionallySeizedEntityId > lastId && (p.SearchIndexVersion == null || p.SearchIndexVersion < v))
                        .OrderBy(p => p.ProvisionallySeizedEntityId).Take(BatchSize).ToListAsync(ct);
                    foreach (var p in rows) SearchIndexer.Apply(p);
                    return (rows.Count, rows.Count == 0 ? lastId : rows[^1].ProvisionallySeizedEntityId.Value);
                });
                Status = "مكتمل";
            }
            catch (OperationCanceledException)
            {
                Status = "توقف";
            }
            catch (Exception ex)
            {
                // most likely the database migration (search columns) has not been applied yet
                Status = "خطأ: " + ex.Message;
                _logger.LogError(ex, "[SearchIndex] backfill failed. Was the Dec 2026 database migration applied?");
            }
        }

        private async Task BackfillAsync(string name, CancellationToken ct, Func<Models.DataDbContext, int, CancellationToken, Task<(int Count, int LastId)>> batch)
        {
            var lastId = 0;
            long total = 0;
            while (!ct.IsCancellationRequested)
            {
                using var db = CustomerMatchingService.CreateDataDb(_configuration);
                var (count, newLast) = await batch(db, lastId, ct);
                if (count == 0) break;
                await db.SaveChangesAsync(ct);
                lastId = newLast;
                total += count;
                Indexed += count;
                if (total % 50000 < BatchSize) _logger.LogInformation("[SearchIndex] {Name}: {Total} rows indexed", name, total);
                await Task.Delay(50, ct); // stay gentle with the database
            }
            if (total > 0) _logger.LogInformation("[SearchIndex] {Name}: done, {Total} rows indexed", name, total);
        }
    }
}
