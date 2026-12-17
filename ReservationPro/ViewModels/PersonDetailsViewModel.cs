using ReservationPro.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.ViewModels
{
    public class PersonDetailsViewModel
    {
        public Person Person { get; set; }
        public List<PersonDetailsDecisionElement> PersonDetailsDecisionElements { get; set; }
    }

    public class PersonDetailsDecisionElement
    {
        // main decision -- cautionSequesterDecision
        public DecisionViewModel DecisionViewModel { get; set; }
        // decision detail -- desisionSequesterDetail
        public DesisionSequesterDetailsElement DesisionSequesterDetailsElement { get; set; }
    }
}
