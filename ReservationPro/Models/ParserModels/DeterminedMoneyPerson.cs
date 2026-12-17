using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ReservationPro.Models
{
    public class DeterminedMoneyPerson
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? DeterminedMoneyPersonId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalDeterminedMoneyPersonId { get; set; }

        // - - - Person - - -
        [JsonPropertyName("person")]
        public virtual Person Person { get; set; }

        // - - - DeterminedMoney - - -
        [JsonPropertyName("determinedMoney")]
        public virtual DeterminedMoney DeterminedMoney { get; set; }
    }

}