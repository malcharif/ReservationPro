using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class EntityMap
    {
        // - - - Id (PK) - - -
        [Key]
        [JsonIgnore]
        public int EntityMapId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public string OriginalEntityMapId { get; set; }

        //[Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        //[JsonIgnore]//[JsonPropertyName("id")]
        //public string EntityMapId { get; set; }

        // - - - ArabicName - - -
        [JsonPropertyName("arabic_name")]
        public string ArabicName { get; set; }

        // - - - EnglishName - - -
        [JsonPropertyName("english_name")]
        public string EnglishName { get; set; }
    }
}