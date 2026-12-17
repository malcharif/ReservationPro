using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class CautionRequesterDecisionRelatedForCautionRequesterDecisionElement
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? CautionRequesterDecisionRelatedForCautionRequesterDecisionElementId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalCautionRequesterDecisionRelatedForCautionRequesterDecisionElementId { get; set; }

        // - - - ProvisionallySeizedEntityId (FK) - - -
        /// <summary>
        /// Foregin Key for `ProvisionallySeizedEntity`
        /// </summary>
        [JsonIgnore]
        public int? ProvisionallySeizedEntityId { get; set; }
    }
}