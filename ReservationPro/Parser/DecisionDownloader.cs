using System;
using ReservationPro.Models;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ReservationPro.Configuration;

namespace ReservationPro.Parser
{
    public sealed class DownloadStatus
    {
        public DateTimeOffset? LastAttempt { get; set; }
        public DateTimeOffset? LastSuccess { get; set; }
        public string LastResult { get; set; }
        public string LastError { get; set; }
        public string LastWindow { get; set; }
        public long LastBytes { get; set; }
        public int ConsecutiveFailures { get; set; }
    }

    /// <summary>
    /// Downloads decisions from the national system (replaces the WebClient code).
    ///  - HttpClient with timeout and 3 retries (network errors / 5xx),
    ///  - overlapping date window (SKBApp:DownloadOverlapDays, default 3) so decisions entered late
    ///    or around midnight are never missed — duplicates are harmless because import adds only new data,
    ///  - the response is validated before it is stored: HTML/error pages go to SKB_IO/input/rejected
    ///    and the date is NOT advanced, so the same window is downloaded again next time,
    ///  - identical downloads (same content as the last stored file or an already imported file) are discarded.
    /// </summary>
    public static class DecisionDownloader
    {
        private static readonly HttpClient Client = CreateClient();
        public static DownloadStatus Status { get; } = new DownloadStatus();

        private static HttpClient CreateClient()
        {
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            };
            return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        }

        public static string RejectedDirectory => Path.Combine(SKBConfiguration.ContentRootPath, "SKB_IO", "input", "rejected");

        /// Automatic download (every cycle): from the last download date (minus the overlap days) to tomorrow.
        /// Returns the path of a NEW file to import, or null.
        public static async Task<string> DownloadAsync(IConfiguration configuration, ILogger logger, CancellationToken ct)
        {
            var overlapDays = int.TryParse(configuration["SKBApp:DownloadOverlapDays"], out var o) && o >= 1 ? o : 3;
            var last = SKBAppConfiguration.GetLastInputFileDownloadDateUTC(configuration) ?? DateTimeOffset.UtcNow;
            var fromDate = last.AddDays(-overlapDays).ToLocalTime().Date;
            var toDate = DateTimeOffset.Now.AddDays(1).Date.AddHours(23).AddMinutes(59).AddSeconds(59);
            return await DownloadWindowAsync(configuration, logger, fromDate, toDate, automatic: true, user: null, ct);
        }

        /// Downloads one date window. automatic = the scheduled download (updates the status and the last download date,
        /// skips content identical to the last download). Otherwise (super admin re-fetch) nothing of that is touched
        /// and the file is always returned so it can be re-read.
        public sealed class Outcome
        {
            /// the download failed (vs. no file because the period has no decisions)
            public bool Failed { get; set; }
            public string Error { get; set; }
        }

        public static async Task<string> DownloadWindowAsync(IConfiguration configuration, ILogger logger, DateTime fromDate, DateTime toDate, bool automatic, string user, CancellationToken ct, Outcome outcome = null)
        {
            var started = DateTimeOffset.UtcNow;
            if (automatic) Status.LastAttempt = started;
            const string parameterDateFormat = "dd/MM/yyyy";
            var timeoutMinutes = int.TryParse(configuration["SKBApp:DownloadTimeoutMinutes"], out var t) && t > 0 ? t : 15;
            var fromParam = fromDate.ToString(parameterDateFormat, CultureInfo.InvariantCulture);
            var toParam = toDate.ToString(parameterDateFormat, CultureInfo.InvariantCulture);
            if (automatic) Status.LastWindow = fromParam + " → " + toParam;
            var log = new SyncLog
            {
                StartedAt = started, Kind = SyncLogKind.Download, Source = automatic ? "auto" : "refetch", UserName = user,
                WindowFrom = fromDate.Date, WindowTo = toDate.Date,
            };
            void Fail(string error, ILogger lg)
            {
                if (automatic)
                {
                    Status.LastError = error;
                    Status.LastResult = "فشل التحميل";
                    Status.ConsecutiveFailures++;
                }
                lg.LogError("[Download] {Window} failed: {Error}", fromParam + " → " + toParam, error);
                log.Status = SyncLogStatus.Failed;
                log.Error = error;
                if (outcome != null) { outcome.Failed = true; outcome.Error = error; }
                SyncLogWriter.Write(configuration, log, lg);
            }
            void Succeed(string result, DateTimeOffset advanceTo, string status, string file)
            {
                if (automatic)
                {
                    Status.LastSuccess = DateTimeOffset.UtcNow;
                    Status.LastResult = result;
                    Status.LastError = null;
                    Status.ConsecutiveFailures = 0;
                    SKBAppConfiguration.SetLastInputFileDownloadDateUTC(advanceTo);
                }
                log.Status = status;
                log.Message = result;
                log.FileName = file;
                SyncLogWriter.Write(configuration, log, logger);
                if (automatic) SyncLogWriter.ResolveAutomaticDownloadFailures(configuration, logger);
            }

            var baseUri = configuration["SKBApp:InputFileDownloadURL"];
            if (string.IsNullOrWhiteSpace(baseUri))
            {
                Fail("SKBApp:InputFileDownloadURL is not configured", logger);
                return null;
            }
            var uriBuilder = new UriBuilder(baseUri);
            var existingQuery = uriBuilder.Query.TrimStart('?');
            var separator = string.IsNullOrWhiteSpace(existingQuery) ? string.Empty : "&";
            // Keep '/' in date values because this endpoint rejects encoded %2F dates.
            uriBuilder.Query = $"{existingQuery}{separator}fromDate={fromParam}&toDate={toParam}";
            var uri = uriBuilder.Uri;

            var authValue = configuration["SKBApp:ApiAuthBase64"];
            if (string.IsNullOrWhiteSpace(authValue))
            {
                authValue = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{configuration["SKBApp:Username"]}:{configuration["SKBApp:Password"]}"));
            }

            Directory.CreateDirectory(SKBConfiguration.TemporaryDownloadDirectory);
            Directory.CreateDirectory(SKBConfiguration.PartialJSONInputFilesDirectory);
            var tempPath = Path.Combine(SKBConfiguration.TemporaryDownloadDirectory,
                $"{toDate:yyyy-MM-dd}_{fromDate:yyyy-MM-dd}_decisions_{DateTime.Now.Ticks}.txt");

            string remoteFileName = null;
            Exception lastError = null;
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                    request.Headers.Authorization = new AuthenticationHeaderValue("Basic", authValue);
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromMinutes(timeoutMinutes));
                    logger.LogInformation("[Download] GET {Url} (attempt {Attempt})", uri.GetLeftPart(UriPartial.Path) + "?" + uriBuilder.Query.TrimStart('?'), attempt);
                    using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                    if ((int)response.StatusCode >= 500)
                    {
                        throw new HttpRequestException("HTTP " + (int)response.StatusCode);
                    }
                    if (!response.IsSuccessStatusCode)
                    {
                        // 401/403/404: retrying won't help
                        Fail("HTTP " + (int)response.StatusCode + " " + response.ReasonPhrase, logger);
                        return null;
                    }
                    remoteFileName = response.Content.Headers.ContentDisposition?.FileNameStar ?? response.Content.Headers.ContentDisposition?.FileName;
                    await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true))
                    {
                        await response.Content.CopyToAsync(fs, timeout.Token);
                    }
                    lastError = null;
                    break;
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is IOException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
                {
                    lastError = ex;
                    TryDelete(tempPath);
                    logger.LogWarning("[Download] attempt {Attempt} failed: {Error}", attempt, ex.Message);
                    if (attempt < 3) await Task.Delay(TimeSpan.FromSeconds(attempt == 1 ? 10 : 60), ct);
                }
            }
            if (lastError != null)
            {
                Fail(lastError.Message, logger);
                return null;
            }

            var size = new FileInfo(tempPath).Length;
            if (automatic) Status.LastBytes = size;
            log.Bytes = size;
            var kind = DecisionFileReader.Inspect(tempPath, out var preview);
            if (kind == DecisionFileContent.Invalid)
            {
                Directory.CreateDirectory(RejectedDirectory);
                var rejected = Path.Combine(RejectedDirectory, Path.GetFileName(tempPath));
                File.Move(tempPath, rejected, true);
                log.FileName = Path.GetFileName(rejected);
                Fail("رد غير صالح من المنظومة (تم حفظه في rejected): " + preview, logger);
                return null;
            }

            // the request succeeded: from now on the window can move forward
            var advanceTo = DateTimeOffset.UtcNow;
            if (kind == DecisionFileContent.Empty)
            {
                TryDelete(tempPath);
                Succeed("لا توجد قرارات جديدة في الفترة", advanceTo, SyncLogStatus.NothingNew, null);
                return null;
            }

            var hash = ParserTimedHostedServiceHelper.CalculateFileHash(tempPath);
            if (automatic && IsKnownContent(configuration, hash, logger))
            {
                TryDelete(tempPath);
                Succeed("نفس محتوى آخر تحميل (لا جديد)", advanceTo, SyncLogStatus.NothingNew, null);
                return null;
            }

            // optional backup copy (SKBApp:DownloadBackupDirectory, empty = disabled)
            var backupDirectory = SKBConfiguration.DownloadBackupDirectory(configuration);
            if (!string.IsNullOrWhiteSpace(backupDirectory))
            {
                try
                {
                    Directory.CreateDirectory(backupDirectory);
                    File.Copy(tempPath, Path.Combine(backupDirectory, DateTime.Now.Ticks + ".txt"), true);
                }
                catch (Exception ex)
                {
                    logger.LogWarning("[Download] could not write backup copy: {Error}", ex.Message);
                }
            }

            var fileName = SafeFileName(remoteFileName) ?? Path.GetFileName(tempPath);
            if (!fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) fileName += ".txt";
            var destination = Path.Combine(SKBConfiguration.PartialJSONInputFilesDirectory, DateTime.Now.Ticks + "_" + fileName);
            File.Move(tempPath, destination, true);
            Succeed("تم تحميل ملف " + Path.GetFileName(destination), advanceTo, SyncLogStatus.Ok, Path.GetFileName(destination));
            return destination;
        }

        private static bool IsKnownContent(IConfiguration configuration, string hash, ILogger logger)
        {
            try
            {
                var latestStored = new DirectoryInfo(SKBConfiguration.PartialJSONInputFilesDirectory)
                    .GetFiles(SKBConfiguration.PartialJSONInputFileSearchPattern)
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .FirstOrDefault();
                if (latestStored != null && ParserTimedHostedServiceHelper.CalculateFileHash(latestStored.FullName) == hash)
                {
                    return true;
                }
                using var db = Matching.CustomerMatchingService.CreateDataDb(configuration);
                return db.SequesterFileLogs.AsNoTracking().Any(f => f.FileHashMD5 == hash && f.IsParsingSuccessful);
            }
            catch (Exception ex)
            {
                logger.LogWarning("[Download] could not compare with previous downloads: {Error}", ex.Message);
                return false;
            }
        }

        private static string SafeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            name = Path.GetFileName(name.Trim().Trim('"'));
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return string.IsNullOrWhiteSpace(name) ? null : (name.Length > 120 ? name.Substring(0, 120) : name);
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}
