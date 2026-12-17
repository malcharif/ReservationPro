using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class CautionRequesterDecisionRelatedForRelatedDecisionElement
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? CautionRequesterDecisionRelatedForRelatedDecisionElementId { get; set; }

        // - - - ProvisionallySeizedEntityId (FK) - - -
        /// <summary>
        /// Foregin Key for `ProvisionallySeizedEntity`
        /// </summary>
        [JsonIgnore]
        public int? ProvisionallySeizedEntityId { get; set; }
    }
}