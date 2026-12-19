using System;
using System.ComponentModel.DataAnnotations;

namespace ReservationPro.Models
{
    public static class SyncLogKind
    {
        public const string Download = "download";
        public const string Import = "import";
        public const string Match = "match";
        public const string Customers = "customers";
        public const string Refetch = "refetch";
    }

    public static class SyncLogStatus
    {
        public const string Ok = "ok";
        public const string NothingNew = "nothing-new";
        public const string Failed = "failed";
        public const string Skipped = "skipped";
        public const string Started = "started";
    }

    /// <summary>
    /// One line of the admin log: a download from the national system, a decisions file import,
    /// a matching run, a customers upload or a super admin re-fetch. Used for the 15-minute statistics
    /// and the list of failures that need a re-fetch.
    /// </summary>
    public class SyncLog
    {
        public long Id { get; set; }
        public DateTimeOffset StartedAt { get; set; }
        public DateTimeOffset? FinishedAt { get; set; }
        [MaxLength(20)] public string Kind { get; set; }
        [MaxLength(30)] public string Source { get; set; }
        [MaxLength(20)] public string Status { get; set; }
        public DateTime? WindowFrom { get; set; }
        public DateTime? WindowTo { get; set; }
        [MaxLength(300)] public string FileName { get; set; }
        public long? Bytes { get; set; }
        public int? DecisionsRead { get; set; }
        public int? DecisionsInserted { get; set; }
        public int? DetailsAdded { get; set; }
        public int? DecisionsExisting { get; set; }
        public int? NewMatches { get; set; }
        public int? CustomersAdded { get; set; }
        public int? CustomersUpdated { get; set; }
        [MaxLength(1000)] public string Message { get; set; }
        [MaxLength(2000)] public string Error { get; set; }
        [MaxLength(100)] public string UserName { get; set; }
        /// a failure that was later fixed (re-fetched successfully, or re-imported)
        public bool Resolved { get; set; }
    }
}
