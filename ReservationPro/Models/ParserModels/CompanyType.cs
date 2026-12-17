using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class CompanyType
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? CompanyTypeId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalCompanyTypeId { get; set; }

        // - - - ArabicName - - -
        [JsonPropertyName("arabicName")]
        public string ArabicName { get; set; }

        // - - - EnglishName - - -
        [JsonPropertyName("englishName")]
        public string EnglishName { get; set; }
    }

}