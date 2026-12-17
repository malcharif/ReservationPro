using System;
using System.Collections.Generic;
using ReservationPro.Models;

namespace ReservationPro.ViewModels
{
    public class DecisionViewModel
    {
        public ProvisionallySeizedEntity ProvisionallySeizedEntity { get; set; }
        public ExecutedDecision ExecutedDecision { get; set; }
    }
}
