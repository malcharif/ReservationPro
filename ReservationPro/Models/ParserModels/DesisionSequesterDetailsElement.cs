using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class DesisionSequesterDetailsElement
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? DesisionSequesterDetailsElementId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalDesisionSequesterDetailsElementId { get; set; }

        // - - - Currency - - -
        [JsonPropertyName("curncy")]
        public virtual Currency Currency { get; set; }

        // - - - RequesterDetail - - -
        [JsonPropertyName("sequesterDetail")]
        public virtual RequesterDetail RequesterDetail { get; set; }

        // - - - Characterization - - -
        [JsonPropertyName("characterization")]
        public virtual Characterization Characterization { get; set; }

        // - - - Amount - - -
        [JsonPropertyName("amount")]
        public double? Amount { get; set; }

        // - - - Order - - -
        [JsonPropertyName("order")]
        public int? Order { get; set; }

        // - - - IsMovablesAndImmovables - - -
        [JsonPropertyName("movables_and_immovables")]
        public bool? IsMovablesAndImmovables { get; set; }

        // - - - ProvisionallySeizedEntityId (FK) - - -
        /// <summary>
        /// Foregin Key for `ProvisionallySeizedEntity`
        /// </summary>
        [JsonIgnore]
        public int? ProvisionallySeizedEntityId { get; set; }
    }

}