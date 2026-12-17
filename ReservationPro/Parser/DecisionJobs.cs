using System;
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
        public string RequestedBy { get; set; }
        public DecisionJobState State { get; set; } = DecisionJobState.Queued;
        public DateTimeOffset Created { get; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? Started { get; set; }
        public DateTimeOffset? Finished { get; set; }
        public int FilesTotal { get; set; }
        public int FilesDone { get; set; }
        public string Message { get; set; }
        public List<ImportResult> Results { get; } = new List<ImportResult>();
        public MatchRunStats Match { get; set; }

        public long Inserted => Results.Sum(r => r.Inserted);
        public long AddedDetails => Results.Sum(r => r.AddedDetails);
        public long SkippedExisting => Results.Sum(r => r.SkippedExisting);
        public long Parsed => Results.Sum(r => r.Parsed);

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
                    job.Results.Add(r);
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
                            lock (job.Results) job.Results.Add(r);
                        }, ct);
                    job.Message = $"{results.Count} ملف: {results.Count(r => r.Status == ImportStatus.Imported)} أُدخل، {results.Count(r => r.Status == ImportStatus.AlreadyImported)} مُدخل سابقاً، {results.Count(r => r.Status == ImportStatus.Failed || r.Status == ImportStatus.Invalid || r.Status == ImportStatus.GaveUp)} بمشاكل";
                    if (results.Any(r => r.HasNewData))
                    {
                        job.Match = await CustomerMatchingService.RunAsync(_configuration, _logger, MatchScope.Incremental, true, ct);
                    }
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
