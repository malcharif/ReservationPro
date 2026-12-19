using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReservationPro.Configuration;
using ReservationPro.Matching;
using ReservationPro.Parser.Customer;

namespace ReservationPro.Parser
{
    /// <summary>
    /// Every SKBApp:ParserTimedHostedServiceTimeIntervalMinutes (default 10):
    ///   1. download new decisions from the national system (<see cref="DecisionDownloader"/>),
    ///   2. import every file in SKB_IO/input/downloaded and SKB_IO/input/manual that is not imported yet
    ///      (<see cref="DecisionImporter"/>: adds only what is missing, one bad file never blocks the others),
    ///   3. match new decisions / new customers (<see cref="CustomerMatchingService"/>),
    ///   4. delete old temporary files.
    /// Cycles never overlap.
    /// </summary>
    public class ParserTimedHostedService : BackgroundService
    {
        private readonly ILogger<ParserTimedHostedService> _logger;
        private readonly IConfiguration _configuration;

        public static DateTimeOffset? LastCycleStarted { get; private set; }
        public static DateTimeOffset? LastCycleFinished { get; private set; }
        public static string LastCycleSummary { get; private set; }

        public ParserTimedHostedService(ILogger<ParserTimedHostedService> logger, IConfiguration configuration)
        {
            _logger = logger;
            _configuration = configuration;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var minutes = int.TryParse(_configuration["SKBApp:ParserTimedHostedServiceTimeIntervalMinutes"], out var m) && m > 0 ? m : 10;
            var downloadEnabled = !string.Equals(_configuration["SKBApp:DownloadEnabled"], "false", StringComparison.OrdinalIgnoreCase);
            _logger.LogInformation("Decisions service running every {Minutes} min (download {State})", minutes, downloadEnabled ? "on" : "off");

            // short delay so the web app finishes starting first
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { return; }

            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));
            do
            {
                await RunCycleAsync(downloadEnabled, stoppingToken);
            }
            while (await WaitNextAsync(timer, stoppingToken));
        }

        private static async Task<bool> WaitNextAsync(PeriodicTimer timer, CancellationToken ct)
        {
            try { return await timer.WaitForNextTickAsync(ct); }
            catch (OperationCanceledException) { return false; }
        }

        private async Task RunCycleAsync(bool downloadEnabled, CancellationToken ct)
        {
            LastCycleStarted = DateTimeOffset.UtcNow;
            var summary = "";
            try
            {
                if (downloadEnabled)
                {
                    try
                    {
                        await DecisionDownloader.DownloadAsync(_configuration, _logger, ct);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException))
                    {
                        _logger.LogError(ex, "[Cycle] download failed");
                    }
                }

                var importer = new DecisionImporter(_configuration, _logger);
                var results = await DecisionFileScanner.ScanAsync(importer,
                    new[] { SKBConfiguration.PartialJSONInputFilesDirectory, DecisionFileScanner.ManualUploadDirectory },
                    "download", force: false, progress: null, ct);
                var imported = results.Where(r => r.Status == ImportStatus.Imported).ToList();
                if (imported.Any(r => r.Inserted + r.AddedDetails > 0)) MemoryRelief.AfterHeavyWork();
                summary = $"files={results.Count}, imported={imported.Count}, newDecisions={imported.Sum(r => r.Inserted)}, addedDetails={imported.Sum(r => r.AddedDetails)}, problems={results.Count(r => r.Status == ImportStatus.Failed || r.Status == ImportStatus.Invalid)}";

                // always run: it returns immediately when there is nothing new, and it also
                // picks up customers uploaded / decisions imported while a previous run was busy
                await SKBFuzzyMatcher.PerformMatch(_configuration, _logger, true);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                summary = "ERROR: " + ex.Message;
                _logger.LogError(ex, "[Cycle] failed");
            }
            finally
            {
                try
                {
                    ParserTimedHostedServiceHelper.CleanupOldFiles(_logger, _configuration);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[Cycle] cleanup failed");
                }
                LastCycleFinished = DateTimeOffset.UtcNow;
                LastCycleSummary = summary;
                _logger.LogInformation("[Cycle] done: {Summary}", summary);
            }
        }
    }

    public class ParserTimedHostedServiceHelper
    {
        /// DISK: delete runtime files that were previously kept forever.
        /// - downloaded inputs + backup copies older than SKBApp:RetentionDays (default 30)
        ///   (their content is in the database; the hash log prevents re-importing them)
        /// - temp files and exported CSVs older than 1 day, rejected responses older than 30 days
        static public void CleanupOldFiles(ILogger logger, IConfiguration configuration)
        {
            var retentionDays = 30;
            if (int.TryParse(configuration["SKBApp:RetentionDays"], out var configuredDays) && configuredDays > 0)
            {
                retentionDays = configuredDays;
            }

            DeleteFilesOlderThan(SKBConfiguration.PartialJSONInputFilesDirectory, TimeSpan.FromDays(retentionDays), logger);
            DeleteFilesOlderThan(SKBConfiguration.DownloadBackupDirectory(configuration), TimeSpan.FromDays(retentionDays), logger);
            DeleteFilesOlderThan(SKBConfiguration.TemporaryParsingDirectory, TimeSpan.FromDays(1), logger);
            DeleteFilesOlderThan(SKBConfiguration.TemporaryDownloadDirectory, TimeSpan.FromDays(1), logger);
            DeleteFilesOlderThan(SKBConfiguration.CsvWritingOutputDirectory, TimeSpan.FromDays(1), logger);
            DeleteFilesOlderThan(DecisionDownloader.RejectedDirectory, TimeSpan.FromDays(30), logger);

            if (_lastLogCleanup.Date != DateTime.Today)
            {
                _lastLogCleanup = DateTime.Today;
                SyncLogWriter.Cleanup(configuration, logger);
            }
        }

        private static DateTime _lastLogCleanup;

        static private void DeleteFilesOlderThan(string directory, TimeSpan maxAge, ILogger logger)
        {
            if (String.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return;
            }

            var cutoff = DateTime.UtcNow - maxAge;
            var deleted = 0;
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles())
            {
                if (file.LastWriteTimeUtc >= cutoff)
                {
                    continue;
                }
                try
                {
                    file.Delete();
                    deleted++;
                }
                catch (Exception ex)
                {
                    logger.LogWarning($"[Warning] Cleanup could not delete {file.FullName}: {ex.Message}");
                }
            }
            if (deleted > 0)
            {
                logger.LogInformation($"[Info] Cleanup deleted {deleted} file(s) older than {maxAge.TotalDays} day(s) from {directory}");
            }
        }

        static public void DeleteTempFile(string filePath, ILogger logger)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch (Exception ex)
            {
                logger.LogError("ERROR: Could not delete temp file! " + ex.ToString());
            }
        }

        static public string CalculateFileHash(string path)
        {
            using var md5 = MD5.Create();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
            var hash = md5.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
    }
}
