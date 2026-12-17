using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class Vehicle
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? VehicleId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalVehicleId { get; set; }

        // - - - PlateNumber - - -
        [JsonPropertyName("plateNumber")]
        public String PlateNumber { get; set; }

        // - - - Model - - -
        [JsonPropertyName("model")]
        public string Model { get; set; }

        // - - - Color - - -
        [JsonPropertyName("color")]
        public string Color { get; set; }

        // - - - City - - -
        [JsonPropertyName("city")]
        public virtual City City { get; set; }
    }

}