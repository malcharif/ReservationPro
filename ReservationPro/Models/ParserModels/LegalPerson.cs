using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class LegalPerson
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? LegalPersonId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalLegalPersonId { get; set; }

        // - - - Area - - -
        [JsonPropertyName("area")]
        public virtual Area Area { get; set; }

        // - - - CompanyType - - -
        [JsonPropertyName("companyType")]
        public virtual CompanyType CompanyType { get; set; }

        // - - - Name - - -
        [JsonPropertyName("name")]
        public string Name { get; set; }

        // - - - CompanyRecord - - -
        [JsonPropertyName("companyRecord")]
        public string CompanyRecord { get; set; }

        // - - - CompanyRecordDate - - -
        [JsonPropertyName("companyRecordDate")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        public DateTimeOffset? CompanyRecordDate { get; set; }

        // - - - CompanyAddress - - -
        [JsonPropertyName("companyAddress")]
        public string CompanyAddress { get; set; }

        // - - - FuzzyMatching/FuzzySearch - - -
        [JsonIgnore]
        public bool FuzzyMatched { get; set; }
        [JsonIgnore]
        public Guid? FuzzyMatchOperationGUID { get; set; }
        [JsonIgnore]
        public DateTime? FuzzyMatchDate { get; set; }

        // - - - Normalized search columns (filled by Search.SearchIndexer) - - -
        [JsonIgnore, MaxLength(400)]
        public string SearchName { get; set; }
        [JsonIgnore, MaxLength(400)]
        public string SearchNameCompact { get; set; }
        [JsonIgnore]
        public byte? SearchIndexVersion { get; set; }
    }
}