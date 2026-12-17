using System;
using System.ComponentModel.DataAnnotations;

namespace ReservationPro.Models
{
    public class FuzzyMatchedCustomer
    {
        // - - - Id (PK) - - -
        [Key]
        public int Id { get; set; }

        // - - - Related Properties Identifiers- - -
        // IMPORTANT NOTE:
        // - {OriginalLegalPersonId, OriginalPassportId, OriginalPersonId} ARE CURRENTLY UNUSED. As we don't care what ID caused the fuzzy-match. We just care about which customer was matched and which field caused the match (BUT NOT THE ID)
        // NOTES:
        //  1. We are using those OriginalX properties to store unique/distinct identifiers that are guaranteed not to change on JSON/Customer re-parse or re-match.
        //  2. Actual FKs/Relationships were left out here on purpose. To force developer fetch related records based on this unique data, and not depend on FK bound to a PK that can be changed on JSON/Customer re-parse or re-match.
        // BankCustomer
        public string OriginalBankCustomerAgentNumber { get; set; }
        public string OriginalBankCustomerBasicFileNumber { get; set; }
        // UNUSED LegalPerson
        public int? OriginalLegalPersonId { get; set; }
        // UNUSED Passport
        public int? OriginalPassportId { get; set; }
        // UNUSED Person
        public int? OriginalPersonId { get; set; }

        // - - - Matching Properties- - -
        // Note: These properties help identify why this match happened (this is used instead of the under-performing bitmask which combines multiple values into one coulmn)

        // Matching threshold used when matching was done and [this] record was generated
        public int? MatchingThresholdUsed { get; set; }

        // Matching Operation GUID
        public Guid? MatchingOperationGUID { get; set; }

        // Matching DateTime stamp, determines when the Matching happened
        public DateTime? MatchingDateTime { get; set; }

        // Used matching / Matching Specifiers (determine matched attributes -- default null)
        public bool? MatchedName { get; set; }
        public bool? MatchedNationalNumber { get; set; }
        public bool? MatchedFamilyNumber { get; set; }
        public bool? MatchedTemporaryCardNumber { get; set; }
        public bool? MatchedPassportNumber { get; set; }
        public bool? MatchedCompanyName { get; set; }
        public bool? MatchedCompanyRecord { get; set; }

        // UNUSED in matching (possible future use)
        public bool? MatchedBirthDate { get; set; }
        public bool? MatchedBirthPlace { get; set; }
        public bool? MatchedFatherName { get; set; }
        public bool? MatchedMotherName { get; set; }

        // - - - Match explanation (filled by the in-app matcher, shown in the matching file) - - -
        /// Name / number as written in the decision that caused the match
        [MaxLength(400)]
        public string MatchedDecisionName { get; set; }
        /// Decision numbers in which the matched person/company appears
        [MaxLength(1000)]
        public string MatchedDecisionNumbers { get; set; }
        /// Human readable reason, e.g. "الاسم الأول + الكنية + اسم الأب"
        [MaxLength(400)]
        public string MatchReason { get; set; }
        /// 0-100 confidence (100 = identity number / exact full name)
        public int? MatchScore { get; set; }
    }
}
