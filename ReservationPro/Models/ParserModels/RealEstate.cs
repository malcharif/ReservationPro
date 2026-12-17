using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class RealEstate
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? RealEstateId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalRealEstateId { get; set; }

        // - - - Region - - -
        [JsonPropertyName("region")]
        public virtual Region Region { get; set; }

        // - - - RealEstateNumber - - -
        [JsonPropertyName("realEstateNo")]
        public string RealEstateNumber { get; set; }

        // - - - Equity - - -
        [JsonPropertyName("equity")]
        public string Equity { get; set; }
    }
}