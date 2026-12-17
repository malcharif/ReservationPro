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
    }
}
