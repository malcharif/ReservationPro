using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ReservationPro.Models;

namespace ReservationPro.Parser
{
    /// Writes admin log lines. Never throws: a logging problem must not stop a download or an import.
    public static class SyncLogWriter
    {
        public static void Write(IConfiguration configuration, SyncLog entry, ILogger logger)
        {
            try
            {
                entry.FinishedAt ??= DateTimeOffset.UtcNow;
                if (entry.Error != null && entry.Error.Length > 2000) entry.Error = entry.Error.Substring(0, 2000);
                if (entry.Message != null && entry.Message.Length > 1000) entry.Message = entry.Message.Substring(0, 1000);
                if (entry.FileName != null && entry.FileName.Length > 300) entry.FileName = entry.FileName.Substring(0, 300);
                using var db = Matching.CustomerMatchingService.CreateAppDb(configuration);
                db.SyncLogs.Add(entry);
                db.SaveChanges();
            }
            catch (Exception ex)
            {
                logger?.LogWarning("[SyncLog] could not write log line: {Error}", ex.Message);
            }
        }

        public static void MarkResolved(IConfiguration configuration, IEnumerable<long> ids, ILogger logger)
        {
            try
            {
                var list = ids.ToList();
                using var db = Matching.CustomerMatchingService.CreateAppDb(configuration);
                foreach (var l in db.SyncLogs.Where(l => list.Contains(l.Id))) l.Resolved = true;
                db.SaveChanges();
            }
            catch (Exception ex)
            {
                logger?.LogWarning("[SyncLog] could not mark resolved: {Error}", ex.Message);
            }
        }
        /// An automatic download that succeeded covers the windows of the automatic downloads that failed before it
        /// (the "last download date" only moves forward on success), so those failures are fixed.
        public static void ResolveAutomaticDownloadFailures(IConfiguration configuration, ILogger logger)
        {
            try
            {
                using var db = Matching.CustomerMatchingService.CreateAppDb(configuration);
                foreach (var l in db.SyncLogs.Where(l => !l.Resolved && l.Status == SyncLogStatus.Failed && l.Kind == SyncLogKind.Download && l.Source == "auto"))
                    l.Resolved = true;
                db.SaveChanges();
            }
            catch (Exception ex)
            {
                logger?.LogWarning("[SyncLog] could not resolve automatic failures: {Error}", ex.Message);
            }
        }

        /// A successful re-fetch of [from, to] fixes every failed download/import whose decisions window lies inside it.
        public static int ResolveFailuresWithin(IConfiguration configuration, DateTime from, DateTime to, ILogger logger)
        {
            try
            {
                var start = from.Date;
                var end = to.Date.AddDays(1);
                using var db = Matching.CustomerMatchingService.CreateAppDb(configuration);
                var rows = db.SyncLogs.Where(l => !l.Resolved && l.Status == SyncLogStatus.Failed
                        && (l.Kind == SyncLogKind.Download || l.Kind == SyncLogKind.Import)
                        && l.WindowFrom != null && l.WindowFrom >= start && l.WindowTo != null && l.WindowTo <= end)
                    .ToList();
                foreach (var l in rows) l.Resolved = true;
                db.SaveChanges();
                return rows.Count;
            }
            catch (Exception ex)
            {
                logger?.LogWarning("[SyncLog] could not resolve failures in range: {Error}", ex.Message);
                return 0;
            }
        }
        /// Keeps the admin log small: "nothing new" lines (one per automatic download, 144 a day) for 14 days,
        /// everything else for 180 days. Failures that are not fixed yet are never deleted.
        public static void Cleanup(IConfiguration configuration, ILogger logger)
        {
            try
            {
                var quietCutoff = DateTimeOffset.UtcNow.AddDays(-14);
                var cutoff = DateTimeOffset.UtcNow.AddDays(-180);
                using var db = Matching.CustomerMatchingService.CreateAppDb(configuration);
                var deleted = db.SyncLogs
                    .Where(l => (l.Status == SyncLogStatus.NothingNew && l.StartedAt < quietCutoff)
                             || (l.StartedAt < cutoff && (l.Status != SyncLogStatus.Failed || l.Resolved)))
                    .ExecuteDelete();
                if (deleted > 0) logger?.LogInformation("[SyncLog] cleanup deleted {Count} old lines", deleted);
            }
            catch (Exception ex)
            {
                logger?.LogWarning("[SyncLog] cleanup failed: {Error}", ex.Message);
            }
        }
    }
}
