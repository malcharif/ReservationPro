using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class CityTbl
    {
        [Key]
        public int CityID { get; set; }
        [StringLength(50)]
        [Required]
        public string CityName { get; set; }
        public virtual List<BranchesTbl> BranchesTbls { get; set; }
    }
}
