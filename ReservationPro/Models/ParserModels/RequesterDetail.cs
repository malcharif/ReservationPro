using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class RequesterDetail
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? RequesterDetailId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalRequesterDetailId { get; set; }

        // - - - PersonLegalPerson - - -
        [JsonPropertyName("personLegalPerson")]
        public virtual PersonLegalPerson PersonLegalPerson { get; set; }

        // - - - DeterminedMoneyPerson - - -
        [JsonPropertyName("determinedMoneyPerson")]
        public virtual DeterminedMoneyPerson DeterminedMoneyPerson { get; set; }

        // - - - Person - - -
        [JsonIgnore]
        public int? PersonId { get; set; }

        [JsonPropertyName("person")]
        public virtual Person Person { get; set; }
    }
}