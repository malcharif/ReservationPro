using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class BranchesTbl
    {
        [Key]
        public int BranchID { get; set; }
        [StringLength(50)]
        [Required]
        public string BranchName { get; set; }
       
        public virtual List<ApplicationUser> ApplicationUsers { get; set; }
        public int CityID { get; set; }
        [ForeignKey("CityID")]
        public virtual CityTbl cityTbl { get; set; }
        public string BranchAddress { get; set; }
        public string BranchPhone { get; set; }
    }
}
