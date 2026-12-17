using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class DeterminedMoney
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? DeterminedMoneyId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalDeterminedMoneyId { get; set; }

        // - - - RealEstate - - -
        [JsonPropertyName("realEstate")]
        public virtual RealEstate RealEstate { get; set; }

        // - - - Vehicle - - -
        [JsonPropertyName("vehicle")]
        public virtual Vehicle Vehicle { get; set; }
    }
}