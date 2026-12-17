using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class SKBPersistentConfiguration
    {
        [Key]
        public int Id { get; set; }

        // TODO
        // SUCCESS?
        // MODIFIED DATE?
        // FileSize?
        // FileHash?
        // DB Name? (1 or 2?)
        // Number of affected rows (inserted ProvisionallySeizedEntities)


        //[]
        //public DateTimeOffset parsingDateTimeOffset { get; set; }
    }
}
