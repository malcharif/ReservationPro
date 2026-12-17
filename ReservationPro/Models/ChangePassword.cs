using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class ChangePassword
    {
        // Ignored by the controller (the signed-in user is used); kept so the existing form still binds.
        public string UserId { get; set; }
        [Required, DataType(DataType.Password)]
        public string OldPassword { get; set; }
        [Required, DataType(DataType.Password)]
        public string NewPassword { get; set; }
        [Required, DataType(DataType.Password), Compare("NewPassword", ErrorMessage = "يجب ان تتطابق كلمة المرور مع التأكيد")]
        public string ConfirmPassword { get; set; }
    }
}
