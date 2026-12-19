using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using ReservationPro.Configuration;

namespace ReservationPro.Parser
{
    /// <summary>
    /// Finds decision files that are already on the server (downloaded, uploaded, backups, extra folders)
    /// and imports every one that was not imported successfully yet. Re-running it is always safe.
    /// </summary>
    public static class DecisionFileScanner
    {
        public static string ManualUploadDirectory => Path.Combine(SKBConfiguration.ContentRootPath, "SKB_IO", "input", "manual");
        public static string BackupDirectory => Path.Combine(SKBConfiguration.ContentRootPath, "SKB_IO", "input", "backup");

        /// Folders scanned by "scan all": downloaded + manual uploads + local backups + configured backup + SKBApp:ScanDirectories
        public static List<string> AllDirectories(IConfiguration configuration)
        {
            var dirs = new List<string>
            {
                SKBConfiguration.PartialJSONInputFilesDirectory,
                ManualUploadDirectory,
                BackupDirectory,
            };
            var backup = SKBConfiguration.DownloadBackupDirectory(configuration);
            if (!string.IsNullOrWhiteSpace(backup)) dirs.Add(backup);
            foreach (var extra in configuration.GetSection("SKBApp:ScanDirectories").GetChildren().Select(c => c.Value))
            {
                if (!string.IsNullOrWhiteSpace(extra)) dirs.Add(extra);
            }
            return dirs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<string> FindFiles(IEnumerable<string> directories)
        {
            var skip = new[] { SKBConfiguration.TemporaryDownloadDirectory, SKBConfiguration.TemporaryParsingDirectory, DecisionDownloader.RejectedDirectory }
                .Select(d => Path.GetFullPath(d).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar)
                .ToList();
            var files = new List<FileInfo>();
            foreach (var dir in directories)
            {
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
                foreach (var pattern in new[] { "*.txt", "*.json" })
                {
                    foreach (var f in new DirectoryInfo(dir).EnumerateFiles(pattern, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive }))
                    {
                        var full = f.FullName;
                        if (skip.Any(s => full.StartsWith(s, StringComparison.OrdinalIgnoreCase))) continue;
                        files.Add(f);
                    }
                }
            }
            // oldest first, so later exports can add people to decisions created by earlier ones
            return files
                .GroupBy(f => f.FullName, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                .OrderBy(f => f.LastWriteTimeUtc).ThenBy(f => f.FullName, StringComparer.Ordinal)
                .Select(f => f.FullName)
                .ToList();
        }

        public static async Task<List<ImportResult>> ScanAsync(DecisionImporter importer, IEnumerable<string> directories, string source, bool force,
            Action<int, int, ImportResult> progress, CancellationToken ct)
        {
            var files = FindFiles(directories);
            var results = new List<ImportResult>(files.Count);
            for (var i = 0; i < files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                ImportResult r;
                try
                {
                    r = await importer.ImportFileAsync(files[i], source, force, ct);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // one bad file must never stop the others (the old loop aborted on the first exception)
                    r = new ImportResult { FilePath = files[i], Status = ImportStatus.Failed, Error = ex.Message };
                }
                results.Add(r);
                progress?.Invoke(i + 1, files.Count, r);
            }
            return results;
        }
    }
}
