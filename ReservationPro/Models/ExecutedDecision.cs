using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace ReservationPro.Models
{
    public class ExecutedDecision
    {
        // - - - Id (PK) - - -
        [Key]
        public int? Id { get; set; }

        // - - - FK of decision - - -
        public int? ProvisionallySeizedEntityOriginalId { get; set; }

        // - - - Is Decision Executed? - - -
        public bool? IsExecuted { get; set; }

        // - - - Updated/Created Date -- developer is responsible to update this manually - - -
        public DateTimeOffset? UpdatedDate { get; set; }
    }
}
