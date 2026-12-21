using System;
using ReservationPro.Models;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReservationPro.Matching;

namespace ReservationPro.Parser
{
    public enum DecisionJobKind
    {
        /// Import one uploaded file
        ImportFile,
        /// Import every not-yet-imported file in all known folders
        ScanAll,
        /// Re-match all customers against all decisions (adds only missing matches)
        FullRematch,
        /// Super admin: download a date range again from the national system, re-read it (adds only what is missing), re-match
        RefetchRange,
    }

    public enum DecisionJobState { Queued, Running, Done, Failed }

    public sealed class DecisionJob
    {
        private static int _nextId;
        public int Id { get; } = Interlocked.Increment(ref _nextId);
        public DecisionJobKind Kind { get; set; }
        public string Title { get; set; }
        public string FilePath { get; set; }
        public bool Force { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int ChunkDays { get; set; } = 7;
        /// re-fetch only: also re-match ALL customers against ALL decisions afterwards
        public bool FullRematchAfter { get; set; }
        /// re-fetch only: admin log lines (failures) that this re-fetch replaces
        public List<long> ResolvesLogIds { get; set; } = new List<long>();
        public string RequestedBy { get; set; }
        public DecisionJobState State { get; set; } = DecisionJobState.Queued;
        public DateTimeOffset Created { get; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? Started { get; set; }
        public DateTimeOffset? Finished { get; set; }
        public int FilesTotal { get; set; }
        public int FilesDone { get; set; }
        public string Message { get; set; }
        // The job thread adds results while admin pages (refreshing every 5 s) read them:
        // every access goes through the lock, and pages only get copies.
        private readonly List<ImportResult> _results = new List<ImportResult>();
        private long _inserted, _addedDetails, _skippedExisting, _parsed;

        public void AddResult(ImportResult r)
        {
            if (r == null) return;
            lock (_results)
            {
                _results.Add(r);
                _inserted += r.Inserted;
                _addedDetails += r.AddedDetails;
                _skippedExisting += r.SkippedExisting;
                _parsed += r.Parsed;
            }
        }

        /// Copy of all results (safe while the job is still running).
        public List<ImportResult> Results { get { lock (_results) return _results.ToList(); } }

        public int ResultsCount { get { lock (_results) return _results.Count; } }

        /// Results to show on a page: problems first, then files that added data, then the rest, at most <paramref name="max"/>.
        public List<ImportResult> ResultsForDisplay(int max)
        {
            var all = Results;
            return all
                .OrderBy(r => r.Status == ImportStatus.Failed || r.Status == ImportStatus.Invalid || r.Status == ImportStatus.GaveUp ? 0
                              : r.Status == ImportStatus.Imported ? 1 : 2)
                .ThenBy(r => r.Status)
                .Take(max)
                .ToList();
        }

        public MatchRunStats Match { get; set; }

        public long Inserted { get { lock (_results) return _inserted; } }
        public long AddedDetails { get { lock (_results) return _addedDetails; } }
        public long SkippedExisting { get { lock (_results) return _skippedExisting; } }
        public long Parsed { get { lock (_results) return _parsed; } }

        public string StateArabic => State switch
        {
            DecisionJobState.Queued => "بالانتظار",
            DecisionJobState.Running => "قيد التنفيذ",
            DecisionJobState.Done => "انتهى",
            DecisionJobState.Failed => "فشل",
            _ => State.ToString(),
        };
    }

    /// Queue of admin-triggered jobs (uploads, scans, re-match). Singleton.
    public sealed class DecisionJobQueue
    {
        private readonly Channel<DecisionJob> _channel = Channel.CreateUnbounded<DecisionJob>();
        private readonly ConcurrentQueue<DecisionJob> _recent = new ConcurrentQueue<DecisionJob>();

        public DecisionJob Enqueue(DecisionJob job)
        {
            _recent.Enqueue(job);
            while (_recent.Count > 30 && _recent.TryDequeue(out _)) { }
            _channel.Writer.TryWrite(job);
            return job;
        }

        public IReadOnlyList<DecisionJob> Recent => _recent.Reverse().ToList();
        public DecisionJob Find(int id) => _recent.FirstOrDefault(j => j.Id == id);
        internal ChannelReader<DecisionJob> Reader => _channel.Reader;
    }

    /// Runs queued jobs one at a time in the background (so uploads never time out the web request).
    public sealed class DecisionJobService : BackgroundService
    {
        private readonly DecisionJobQueue _queue;
        private readonly IConfiguration _configuration;
        private readonly ILogger<DecisionJobService> _logger;

        public DecisionJobService(DecisionJobQueue queue, IConfiguration configuration, ILogger<DecisionJobService> logger)
        {
            _queue = queue;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                job.State = DecisionJobState.Running;
                job.Started = DateTimeOffset.UtcNow;
                try
                {
                    await RunAsync(job, stoppingToken);
                    job.State = DecisionJobState.Done;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    job.State = DecisionJobState.Failed;
                    job.Message = "توقف التطبيق قبل انتهاء المهمة";
                    break;
                }
                catch (Exception ex)
                {
                    job.State = DecisionJobState.Failed;
                    job.Message = ex.Message;
                    _logger.LogError(ex, "[Jobs] job {Id} {Kind} failed", job.Id, job.Kind);
                }
                finally
                {
                    job.Finished = DateTimeOffset.UtcNow;
                    MemoryRelief.AfterHeavyWork();
                }
            }
        }

        private async Task RunAsync(DecisionJob job, CancellationToken ct)
        {
            var importer = new DecisionImporter(_configuration, _logger);
            switch (job.Kind)
            {
                case DecisionJobKind.ImportFile:
                {
                    job.FilesTotal = 1;
                    var r = await importer.ImportFileAsync(job.FilePath, "upload:" + job.RequestedBy, job.Force, ct);
                    job.AddResult(r);
                    job.FilesDone = 1;
                    job.Message = r.StatusArabic + (string.IsNullOrEmpty(r.Error) ? "" : " - " + r.Error);
                    if (r.HasNewData)
                    {
                        job.Match = await CustomerMatchingService.RunAsync(_configuration, _logger, MatchScope.Incremental, true, ct);
                    }
                    break;
                }
                case DecisionJobKind.ScanAll:
                {
                    var dirs = DecisionFileScanner.AllDirectories(_configuration);
                    var results = await DecisionFileScanner.ScanAsync(importer, dirs, "scan:" + job.RequestedBy, job.Force,
                        (done, total, r) =>
                        {
                            job.FilesDone = done;
                            job.FilesTotal = total;
                            job.AddResult(r);
                        }, ct);
                    job.Message = $"{results.Count} ملف: {results.Count(r => r.Status == ImportStatus.Imported)} أُدخل، {results.Count(r => r.Status == ImportStatus.AlreadyImported)} مُدخل سابقاً، {results.Count(r => r.Status == ImportStatus.Failed || r.Status == ImportStatus.Invalid || r.Status == ImportStatus.GaveUp)} بمشاكل" + (results.Any(r => r.Status == ImportStatus.Missing) ? $"، {results.Count(r => r.Status == ImportStatus.Missing)} حُذف قبل قراءته (ملفات قديمة، ليس خطأ)" : "");
                    if (results.Any(r => r.HasNewData))
                    {
                        job.Match = await CustomerMatchingService.RunAsync(_configuration, _logger, MatchScope.Incremental, true, ct);
                    }
                    break;
                }
                case DecisionJobKind.RefetchRange:
                {
                    // the national system can time out on long periods: download in chunks
                    var from = job.From.Value.Date;
                    var to = job.To.Value.Date;
                    var chunk = Math.Clamp(job.ChunkDays, 1, 31);
                    var windows = new List<(DateTime from, DateTime to)>();
                    for (var d = from; d <= to; d = d.AddDays(chunk))
                    {
                        var end = d.AddDays(chunk - 1);
                        windows.Add((d, end > to ? to : end));
                    }
                    job.FilesTotal = windows.Count;
                    var failures = 0;
                    var newData = false;
                    foreach (var w in windows)
                    {
                        ct.ThrowIfCancellationRequested();
                        var outcome = new DecisionDownloader.Outcome();
                        var path = await DecisionDownloader.DownloadWindowAsync(_configuration, _logger, w.from, w.to.AddHours(23).AddMinutes(59).AddSeconds(59), automatic: false, user: job.RequestedBy, ct, outcome);
                        if (path == null)
                        {
                            // no file: either the period is empty (logged as nothing-new) or the download failed (logged as failed)
                            if (outcome.Failed) failures++;
                        }
                        else
                        {
                            var r = await importer.ImportFileAsync(path, "refetch:" + job.RequestedBy, force: true, ct);
                            job.AddResult(r);
                            if (r.Status == ImportStatus.Failed || r.Status == ImportStatus.Invalid) failures++;
                            newData |= r.HasNewData;
                        }
                        job.FilesDone++;
                    }
                    if (newData)
                    {
                        job.Match = await CustomerMatchingService.RunAsync(_configuration, _logger, MatchScope.Incremental, true, ct);
                    }
                    if (job.FullRematchAfter)
                    {
                        job.Match = await CustomerMatchingService.RunAsync(_configuration, _logger, MatchScope.FullRescan, true, ct);
                    }
                    if (failures == 0)
                    {
                        if (job.ResolvesLogIds.Count > 0) SyncLogWriter.MarkResolved(_configuration, job.ResolvesLogIds, _logger);
                        SyncLogWriter.ResolveFailuresWithin(_configuration, from, to, _logger);
                    }
                    job.Message = $"{windows.Count} فترة، قرارات جديدة: {job.Inserted}، تفاصيل مضافة: {job.AddedDetails}، موجودة سابقاً: {job.SkippedExisting}"
                        + (failures > 0 ? $"، فشل {failures} فترة (انظر السجل)" : "")
                        + (job.Match != null ? $"، مطابقات جديدة: {job.Match.NewMatches}" : "");
                    SyncLogWriter.Write(_configuration, new SyncLog
                    {
                        StartedAt = job.Started ?? DateTimeOffset.UtcNow,
                        FinishedAt = DateTimeOffset.UtcNow,
                        Kind = SyncLogKind.Refetch,
                        Source = "superadmin",
                        UserName = job.RequestedBy,
                        Status = failures > 0 ? SyncLogStatus.Failed : (job.Inserted + job.AddedDetails > 0 ? SyncLogStatus.Ok : SyncLogStatus.NothingNew),
                        WindowFrom = from,
                        WindowTo = to.AddHours(23).AddMinutes(59),
                        DecisionsRead = (int)Math.Min(int.MaxValue, job.Parsed),
                        DecisionsInserted = 0, // already counted by the import lines (keeps the 15-minute totals exact)
                        DecisionsExisting = (int)Math.Min(int.MaxValue, job.SkippedExisting),
                        Message = job.Message + $" (جديدة {job.Inserted}، مضافة {job.AddedDetails})",
                        // the failed windows have their own lines in the log, which stay unresolved
                        Error = failures > 0 ? $"فشل {failures} فترة" : null,
                        Resolved = failures > 0,
                    }, _logger);
                    if (failures > 0) throw new InvalidOperationException(job.Message);
                    break;
                }
                case DecisionJobKind.FullRematch:
                {
                    job.Match = await CustomerMatchingService.RunAsync(_configuration, _logger, MatchScope.FullRescan, true, ct);
                    job.Message = job.Match.Skipped ? "مطابقة أخرى قيد التنفيذ، أعد المحاولة بعد انتهائها" : (job.Match.Error ?? $"مطابقات جديدة: {job.Match.NewMatches}");
                    break;
                }
            }
        }
    }
}
