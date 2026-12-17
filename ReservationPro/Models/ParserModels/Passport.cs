using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class Passport
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? PassportId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalPassportId { get; set; }

        // - - - PassportNumber - - -
        [JsonPropertyName("passportNumber")]
        public string PassportNumber { get; set; }

        // - - - PassportBdate - - -
        [JsonPropertyName("passportBdate")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        public DateTimeOffset? PassportBdate { get; set; }

        // - - - PassportRdate - - -
        [JsonPropertyName("passportRdate")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        public DateTimeOffset? PassportRdate { get; set; }

        // - - - PassportEdate - - -
        [JsonPropertyName("passportEdate")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        public DateTimeOffset? PassportEdate { get; set; }

        // - - - PassportSide - - -
        [JsonPropertyName("passportSide")]
        public string PassportSide { get; set; }

        // - - - PersonId (FK) - - -
        /// <summary>
        /// Foregin Key for `Person`
        /// </summary>
        [JsonIgnore]
        public int? PersonId { get; set; }

        // - - - FuzzyMatching/FuzzySearch - - -
        [JsonIgnore]
        public bool FuzzyMatched { get; set; }
        [JsonIgnore]
        public Guid? FuzzyMatchOperationGUID { get; set; }
        [JsonIgnore]
        public DateTime? FuzzyMatchDate { get; set; }
    }

}