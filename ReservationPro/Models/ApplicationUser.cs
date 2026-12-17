using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class ApplicationUser:IdentityUser
    {
        [StringLength(50)]
        public string FirstName { get; set; }
        [StringLength(50)]
        public string MiddleName { get; set; }
        [StringLength(50)]
        public string LastName { get; set; }
        public int BranchID { get; set; }
        [ForeignKey("BranchID")]
        public virtual BranchesTbl BranchesTbl { get; set; }

        public bool IsAccountlock { get; set; }
    }
}
