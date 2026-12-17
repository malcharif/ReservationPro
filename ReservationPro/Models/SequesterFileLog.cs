using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class SequesterFileLog
    {
        [Key]
        public int Id { get; set; }

        #region Parsing Properties
        // Parsing start/end date
        public DateTimeOffset? StartedParsingDate { get; set; }
        public DateTimeOffset? FinishedParsingDate { get; set; }
        public int? ParsingDurationMilliseconds { get; set; }
        public int? ParsingDurationMinutes { get; set; }

        /// <summary>
        /// Was parsing successful?
        /// </summary>
        public bool IsParsingSuccessful { get; set; }
        #endregion

        #region DB Meta Info Properties
        /// <summary>
        /// Redundant DataDB instance used for inserting parsed entities
        /// 
        /// Accepted values are:
        /// - "1" i.e. `RedundantDatabaseInstanceType.first`
        /// - "2" i.e. `RedundantDatabaseInstanceType.second`
        /// </summary>
        public int UsedDataDBInstance { get; set; }

        /// <summary>
        /// ProvisionallySeizedEntities (Root JSON Entities) parsed (not necessarily inserted)
        /// </summary>
        public Int64 EntitiesParsedCount { get; set; }

        /// <summary>
        /// ProvisionallySeizedEntities (Root JSON Entities) inserted (<= EntitiesParsedCount)
        /// </summary>
        public Int64 EntitiesInsertedCount { get; set; }
        #endregion

        #region File Meta Info Properties
        /// <summary>
        ///  Parsed File Name
        /// </summary>
        public string FileName { get; set; }

        /// <summary>
        ///  MD5 Hash of Parsed File
        /// </summary>
        public string FileHashMD5 { get; set; }

        /// <summary>
        /// Parsed File Size in Bytes
        /// </summary>
        public Int64 FileSizeBytes { get; set; }

        // File Date Meta Data
        public DateTimeOffset? FileCreationTimeUtc { get; set; }
        public DateTimeOffset? FileLastAccessTimeUtc { get; set; }
        public DateTimeOffset? FileLastWriteTimeUtc { get; set; }
        #endregion

        #region Import details (Dec 2026)
        /// Where the file came from: download / scan / upload
        [MaxLength(50)]
        public string Source { get; set; }
        /// Full path of the file when it was imported (for admin screen / re-import)
        [MaxLength(1000)]
        public string FilePath { get; set; }
        /// Number of import attempts (failed files are retried a limited number of times)
        public int ImportAttempts { get; set; }
        /// Decisions found in the file that already existed in the DB
        public long SkippedExistingCount { get; set; }
        /// New persons/companies/assets added to decisions that already existed
        public long AddedDetailsCount { get; set; }
        /// Empty / Invalid / Failed reason
        [MaxLength(2000)]
        public string LastError { get; set; }
        #endregion
    }
}
