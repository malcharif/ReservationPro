using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class PersonLegalPerson
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? PersonLegalPersonId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalPersonLegalPersonId { get; set; }

        // - - - Person - - -
        [JsonPropertyName("person")]
        public virtual Person Person { get; set; }

        // - - - LegalPerson - - -
        [JsonPropertyName("legalPerson")]
        public virtual LegalPerson LegalPerson { get; set; }
    }
}