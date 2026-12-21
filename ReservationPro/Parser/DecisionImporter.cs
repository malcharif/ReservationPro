using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ReservationPro.Models;
using ReservationPro.Search;

namespace ReservationPro.Parser
{
    public enum ImportStatus
    {
        Imported,
        AlreadyImported,
        Empty,
        Invalid,
        Failed,
        GaveUp,
        /// listed by a scan but deleted before it was read (old files removed by the retention cleanup): not an error
        Missing,
    }

    public sealed class ImportResult
    {
        public string FilePath { get; set; }
        public string FileName => Path.GetFileName(FilePath);
        public string Hash { get; set; }
        public ImportStatus Status { get; set; }
        public long Parsed { get; set; }
        public long Inserted { get; set; }
        public long SkippedExisting { get; set; }
        public long AddedDetails { get; set; }
        public long DuplicatesInFile { get; set; }
        public long WithoutId { get; set; }
        public string Error { get; set; }
        public TimeSpan Duration { get; set; }

        /// Something was added to the DB → matching must run
        public bool HasNewData => Inserted > 0 || AddedDetails > 0;

        public string StatusArabic => Status switch
        {
            ImportStatus.Imported => "تم الإدخال",
            ImportStatus.AlreadyImported => "مُدخل سابقاً",
            ImportStatus.Empty => "ملف فارغ",
            ImportStatus.Invalid => "ملف غير صالح",
            ImportStatus.Failed => "فشل",
            ImportStatus.GaveUp => "فشل متكرر - يحتاج مراجعة",
            ImportStatus.Missing => "حُذف قبل قراءته (ملف قديم)",
            _ => Status.ToString(),
        };
    }

    /// <summary>
    /// Imports a decisions file into the current Data DB, ADDING ONLY WHAT IS NOT ALREADY THERE:
    ///  - a decision whose original id is unknown is inserted with all its people/companies/assets,
    ///  - a decision that already exists gets only the sequester details (people/companies/assets)
    ///    it did not have yet (the national system sometimes adds people to an existing decision),
    ///  - everything else is skipped.
    ///
    /// Safe to run many times on the same file (idempotent), safe if it crashes half-way
    /// (each batch is its own transaction; re-running continues where it stopped).
    /// All imports (timer, scanner, admin upload) are serialized by <see cref="ImportLock"/>.
    /// </summary>
    public sealed class DecisionImporter
    {
        public static readonly SemaphoreSlim ImportLock = new SemaphoreSlim(1, 1);

        private const int BatchSize = 250;
        private readonly IConfiguration _configuration;
        private readonly ILogger _logger;

        public DecisionImporter(IConfiguration configuration, ILogger logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public int MaxAttempts => int.TryParse(_configuration["SKBApp:ImportMaxAttempts"], out var n) && n > 0 ? n : 5;

        private DataDbContext CreateDataDb()
        {
            var builder = new DbContextOptionsBuilder<DataDbContext>();
            SKBAppConfiguration.InitializeDbContextOptionsBuilder(_configuration, builder, false);
            var db = new DataDbContext(builder.Options);
            db.ChangeTracker.AutoDetectChangesEnabled = false;
            db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
            return db;
        }

        /// Import one file. force=true re-reads a file even if it was already imported successfully
        /// (still only adds what is missing).
        public async Task<ImportResult> ImportFileAsync(string path, string source, bool force, CancellationToken ct)
        {
            await ImportLock.WaitAsync(ct);
            ImportResult result;
            var started = DateTimeOffset.UtcNow;
            try
            {
                result = await ImportFileLockedAsync(path, source, force, ct);
            }
            finally
            {
                ImportLock.Release();
            }
            if (result.Status == ImportStatus.Imported || result.Status == ImportStatus.AlreadyImported
                || result.Status == ImportStatus.Empty || result.Status == ImportStatus.GaveUp)
            {
                try
                {
                    var fi = new FileInfo(path);
                    if (fi.Exists) KnownImported[fi.FullName] = (fi.Length, fi.LastWriteTimeUtc);
                }
                catch (IOException) { }
            }
            WriteLog(result, source, started);
            return result;
        }

        private static readonly System.Text.RegularExpressions.Regex WindowInName =
            new System.Text.RegularExpressions.Regex(@"(\d{4}-\d{2}-\d{2})_(\d{4}-\d{2}-\d{2})_decisions", System.Text.RegularExpressions.RegexOptions.Compiled);

        /// Admin log line for an import (files already imported or given up are not logged again on every scan).
        private void WriteLog(ImportResult result, string source, DateTimeOffset started)
        {
            if (result.Status == ImportStatus.GaveUp || result.Status == ImportStatus.Missing) return;
            if (result.Status == ImportStatus.AlreadyImported && !(source ?? "").StartsWith("upload:")) return;
            var entry = new SyncLog
            {
                StartedAt = started,
                Kind = SyncLogKind.Import,
                Source = source != null && source.StartsWith("upload:") ? "upload" : source,
                UserName = source != null && source.StartsWith("upload:") ? source.Substring(7) : null,
                FileName = result.FileName,
                DecisionsRead = (int)Math.Min(int.MaxValue, result.Parsed),
                DecisionsInserted = (int)Math.Min(int.MaxValue, result.Inserted),
                DetailsAdded = (int)Math.Min(int.MaxValue, result.AddedDetails),
                DecisionsExisting = (int)Math.Min(int.MaxValue, result.SkippedExisting),
                Status = result.Status switch
                {
                    ImportStatus.Imported => result.HasNewData ? SyncLogStatus.Ok : SyncLogStatus.NothingNew,
                    ImportStatus.Empty => SyncLogStatus.NothingNew,
                    ImportStatus.AlreadyImported => SyncLogStatus.Skipped,
                    _ => SyncLogStatus.Failed,
                },
                Message = result.StatusArabic + (result.WithoutId > 0 ? $" ({result.WithoutId} قرار بدون رقم تعريف)" : ""),
                Error = result.Error,
            };
            var m = WindowInName.Match(result.FileName ?? "");
            if (m.Success && DateTime.TryParse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var from)
                && DateTime.TryParse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var to))
            {
                entry.WindowFrom = from;
                entry.WindowTo = to;
            }
            SyncLogWriter.Write(_configuration, entry, _logger);
        }

        /// files already in the database (full path → size and time), so every 10-minute scan does not hash them again
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (long, DateTime)> KnownImported =
            new System.Collections.Concurrent.ConcurrentDictionary<string, (long, DateTime)>(StringComparer.OrdinalIgnoreCase);

        private async Task<ImportResult> ImportFileLockedAsync(string path, string source, bool force, CancellationToken ct)
        {
            var watch = Stopwatch.StartNew();
            var result = new ImportResult { FilePath = path };
            var fileInfo = new FileInfo(path);
            if (!fileInfo.Exists)
            {
                // a long scan lists the files first: old ones can be removed by the daily retention cleanup meanwhile
                result.Status = ImportStatus.Missing;
                result.Error = "الملف غير موجود";
                return result;
            }

            // a file already imported and not changed since is skipped without reading it again
            var stamp = (fileInfo.Length, fileInfo.LastWriteTimeUtc);
            if (!force && KnownImported.TryGetValue(fileInfo.FullName, out var known) && known == stamp)
            {
                result.Status = ImportStatus.AlreadyImported;
                result.Duration = watch.Elapsed;
                return result;
            }

            result.Hash = ParserTimedHostedServiceHelper.CalculateFileHash(path);

            using (var db = CreateDataDb())
            {
                var log = await db.SequesterFileLogs.Where(f => f.FileHashMD5 == result.Hash).OrderByDescending(f => f.Id).FirstOrDefaultAsync(ct);
                if (log != null && log.IsParsingSuccessful && !force)
                {
                    result.Status = ImportStatus.AlreadyImported;
                    result.Parsed = log.EntitiesParsedCount;
                    result.Inserted = 0;
                    result.Duration = watch.Elapsed;
                    return result;
                }
                if (log != null && !log.IsParsingSuccessful && !force && log.ImportAttempts >= MaxAttempts)
                {
                    result.Status = ImportStatus.GaveUp;
                    result.Error = log.LastError;
                    result.Duration = watch.Elapsed;
                    return result;
                }

                log ??= new SequesterFileLog { FileHashMD5 = result.Hash };
                log.StartedParsingDate = DateTimeOffset.UtcNow;
                log.FinishedParsingDate = null;
                log.IsParsingSuccessful = false;
                log.UsedDataDBInstance = (int)SKBAppConfiguration.GetCurrentRedundantDatabaseInstanceType(_configuration);
                log.FileName = fileInfo.Name;
                log.FilePath = Truncate(fileInfo.FullName, 1000);
                log.Source = source;
                log.FileSizeBytes = fileInfo.Length;
                log.FileCreationTimeUtc = fileInfo.CreationTimeUtc;
                log.FileLastAccessTimeUtc = fileInfo.LastAccessTimeUtc;
                log.FileLastWriteTimeUtc = fileInfo.LastWriteTimeUtc;
                log.ImportAttempts += 1;
                if (log.Id == 0) db.Add(log); else db.Update(log);
                await db.SaveChangesAsync(ct);

                try
                {
                    var kind = DecisionFileReader.Inspect(path, out var preview);
                    if (kind == DecisionFileContent.Empty)
                    {
                        result.Status = ImportStatus.Empty;
                    }
                    else if (kind == DecisionFileContent.Invalid)
                    {
                        result.Status = ImportStatus.Invalid;
                        result.Error = "محتوى غير متوقع في بداية الملف: " + preview;
                    }
                    else
                    {
                        await ImportEntitiesAsync(path, result, ct);
                        result.Status = ImportStatus.Imported;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    result.Status = ImportStatus.Failed;
                    result.Error = ex.GetType().Name + ": " + ex.Message;
                    _logger.LogError(ex, "[Import] {File} failed after {Parsed} decisions", fileInfo.Name, result.Parsed);
                }

                // an empty file is a valid answer ("no decisions in that period"); an invalid one is retried
                log.IsParsingSuccessful = result.Status == ImportStatus.Imported || result.Status == ImportStatus.Empty;
                log.EntitiesParsedCount = result.Parsed;
                log.EntitiesInsertedCount = result.Inserted;
                log.SkippedExistingCount = result.SkippedExisting;
                log.AddedDetailsCount = result.AddedDetails;
                log.LastError = Truncate(result.Error, 2000);
                log.FinishedParsingDate = DateTimeOffset.UtcNow;
                var duration = log.FinishedParsingDate - log.StartedParsingDate;
                log.ParsingDurationMilliseconds = (int?)duration?.TotalMilliseconds;
                log.ParsingDurationMinutes = (int?)duration?.TotalMinutes;
                db.Update(log);
                await db.SaveChangesAsync(CancellationToken.None);
            }

            result.Duration = watch.Elapsed;
            _logger.LogInformation("[Import] {File} ({Source}): {Status} parsed={Parsed} inserted={Inserted} existing={Existing} addedDetails={Added} in {Ms} ms",
                fileInfo.Name, source, result.Status, result.Parsed, result.Inserted, result.SkippedExisting, result.AddedDetails, (long)result.Duration.TotalMilliseconds);
            return result;
        }

        private async Task ImportEntitiesAsync(string path, ImportResult result, CancellationToken ct)
        {
            var seenInFile = new HashSet<int>();
            var batch = new List<ProvisionallySeizedEntity>(BatchSize);
            await foreach (var entity in DecisionFileReader.ReadAsync(path, ct))
            {
                result.Parsed++;
                if (!entity.ProvisionallySeizedEntityOriginalId.HasValue)
                {
                    // the old importer silently dropped these; count them so they are visible
                    result.WithoutId++;
                    continue;
                }
                if (!seenInFile.Add(entity.ProvisionallySeizedEntityOriginalId.Value))
                {
                    // same decision twice in one file: merge its details into the first occurrence if it is still in the batch
                    result.DuplicatesInFile++;
                    var first = batch.FirstOrDefault(e => e.ProvisionallySeizedEntityOriginalId == entity.ProvisionallySeizedEntityOriginalId);
                    if (first != null) MergeDetails(first, entity);
                    else batch.Add(entity); // earlier batch already saved: handled as "existing decision"
                    continue;
                }
                batch.Add(entity);
                if (batch.Count >= BatchSize)
                {
                    await FlushAsync(batch, result, ct);
                    batch.Clear();
                }
            }
            if (batch.Count > 0)
            {
                await FlushAsync(batch, result, ct);
            }
            if (result.WithoutId > 0)
            {
                result.Error = $"{result.WithoutId} قرار بدون رقم تعريف (id) في الملف";
            }
        }

        private static void MergeDetails(ProvisionallySeizedEntity target, ProvisionallySeizedEntity extra)
        {
            if (extra.DesisionRequesterDetails == null) return;
            target.DesisionRequesterDetails ??= new List<DesisionSequesterDetailsElement>();
            var known = new HashSet<int?>(target.DesisionRequesterDetails.Select(d => d.OriginalDesisionSequesterDetailsElementId));
            foreach (var d in extra.DesisionRequesterDetails)
            {
                if (d.OriginalDesisionSequesterDetailsElementId == null || known.Add(d.OriginalDesisionSequesterDetailsElementId))
                {
                    target.DesisionRequesterDetails.Add(d);
                }
            }
        }

        private async Task FlushAsync(List<ProvisionallySeizedEntity> batch, ImportResult result, CancellationToken ct)
        {
            using var db = CreateDataDb();
            var ids = batch.Select(e => e.ProvisionallySeizedEntityOriginalId.Value).Distinct().ToList();
            var existing = await db.provisionallySeizedEntities.AsNoTracking()
                .Where(e => e.ProvisionallySeizedEntityOriginalId != null && ids.Contains(e.ProvisionallySeizedEntityOriginalId.Value))
                .Select(e => new { e.ProvisionallySeizedEntityId, e.ProvisionallySeizedEntityOriginalId })
                .ToListAsync(ct);
            // if the DB already has duplicates of a decision, attach new details to the first copy
            var existingByOriginal = existing
                .GroupBy(e => e.ProvisionallySeizedEntityOriginalId.Value)
                .ToDictionary(g => g.Key, g => g.Min(e => e.ProvisionallySeizedEntityId.Value));

            Dictionary<int, HashSet<int?>> existingDetails = new Dictionary<int, HashSet<int?>>();
            if (existingByOriginal.Count > 0)
            {
                var pks = existing.Select(e => e.ProvisionallySeizedEntityId).ToList();
                var rows = await db.DesisionSequesterDetailsElements.AsNoTracking()
                    .Where(d => pks.Contains(d.ProvisionallySeizedEntityId))
                    .Select(d => new { d.ProvisionallySeizedEntityId, d.OriginalDesisionSequesterDetailsElementId })
                    .ToListAsync(ct);
                // details may sit under any duplicate copy: group them by ORIGINAL decision id
                var pkToOriginal = existing.ToDictionary(e => e.ProvisionallySeizedEntityId.Value, e => e.ProvisionallySeizedEntityOriginalId.Value);
                foreach (var r in rows)
                {
                    var original = pkToOriginal[r.ProvisionallySeizedEntityId.Value];
                    if (!existingDetails.TryGetValue(original, out var set))
                    {
                        set = new HashSet<int?>();
                        existingDetails[original] = set;
                    }
                    set.Add(r.OriginalDesisionSequesterDetailsElementId);
                }
            }

            var inserted = 0;
            var addedDetails = 0;
            foreach (var entity in batch)
            {
                var originalId = entity.ProvisionallySeizedEntityOriginalId.Value;
                if (!existingByOriginal.TryGetValue(originalId, out var existingPk))
                {
                    SearchIndexer.ApplyDeep(entity);
                    db.Add(entity);
                    existingByOriginal[originalId] = -1; // guard against duplicates later in this batch
                    inserted++;
                    continue;
                }

                if (existingPk < 0)
                {
                    continue; // inserted earlier in this batch (duplicates were merged before)
                }

                result.SkippedExisting++;
                if (entity.DesisionRequesterDetails == null || entity.DesisionRequesterDetails.Count == 0) continue;
                existingDetails.TryGetValue(originalId, out var knownDetails);
                foreach (var detail in entity.DesisionRequesterDetails)
                {
                    if (detail?.OriginalDesisionSequesterDetailsElementId == null) continue;
                    if (knownDetails != null && knownDetails.Contains(detail.OriginalDesisionSequesterDetailsElementId)) continue;
                    // a person/company/asset that was added to an existing decision by the national system
                    detail.ProvisionallySeizedEntityId = existingPk;
                    SearchIndexer.ApplyDeep(detail.RequesterDetail);
                    db.Add(detail);
                    addedDetails++;
                    knownDetails ??= new HashSet<int?>();
                    knownDetails.Add(detail.OriginalDesisionSequesterDetailsElementId);
                    existingDetails[originalId] = knownDetails;
                }
            }

            if (inserted > 0 || addedDetails > 0)
            {
                db.ChangeTracker.DetectChanges();
                await db.SaveChangesAsync(ct);
            }
            result.Inserted += inserted;
            result.AddedDetails += addedDetails;
        }

        private static string Truncate(string s, int max) => s == null ? null : (s.Length <= max ? s : s.Substring(0, max));
    }
}
