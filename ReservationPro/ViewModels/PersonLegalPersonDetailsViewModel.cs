using ReservationPro.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.ViewModels
{
    public class PersonLegalPersonDetailsViewModel
    {
        public PersonLegalPerson PersonLegalPerson { get; set; }
        public List<PersonLegalPersonDetailsDecisionElement> PersonLegalPersonDetailsDecisionElements { get; set; }
    }

    public class PersonLegalPersonDetailsDecisionElement
    {
        // main decision -- cautionSequesterDecision
        public DecisionViewModel DecisionViewModel { get; set; }
        // decision detail -- desisionSequesterDetail
        public DesisionSequesterDetailsElement DesisionSequesterDetailsElement { get; set; }
    }
}
