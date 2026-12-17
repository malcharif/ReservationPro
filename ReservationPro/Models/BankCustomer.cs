using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using CsvHelper.Configuration.Attributes;

namespace ReservationPro.Models
{
    /// <summary>
    /// This model class is used for:
    /// - Reading from CSV File BankCustomer details (except for [Ignore] and unset [Optional] properties)
    /// - Writing to CSV File BankCustomer + FuzzyMatching details (except for [Ignore] and unset [Optional] properties)
    /// - DB Table with relevant columns (except for [NotMapped] properties)
    /// </summary>
    public class BankCustomer
    {
        // Default constructor added here for AutoMapper
        public BankCustomer() { }

        // - - - Id (PK) - - -
        [Key]
        [Ignore]
        public int BankCustomerId { get; set; }

        [Index(0)]
        [Name("رقم العميل")]
        public string AgentNumber { get; set; }

        [Index(1)]
        [Name("رقم الملف الاساسي")]
        public string BasicFileNumber { get; set; }

        [Index(2)]
        [Name("اسم العميل")]
        public string AgentName { get; set; }

        [Index(3)]
        [Name("تصنيف العميل")]
        public string AgentCategory { get; set; }

        [Index(4)]
        [Name("رقم السجل التجاري")]
        public string CompanyRecord { get; set; }

        [Index(5)]
        [Name("DWH")]
        public string DWH { get; set; }

        [Index(6)]
        [Name("اسم الاب")]
        public string FatherName { get; set; }

        [Index(7)]
        [Name("اسم الام")]
        public string MotherName { get; set; }

        [Index(8)]
        [Name("تاريخ الميلاد")]
        public string BirthDate { get; set; }

        [Index(9)]
        [Name("مكان الولادة")]
        public string BirthPlace { get; set; }

        [Index(10)]
        [Name("تاريخ التسجيل")]
        public string CompanyRecordDate { get; set; }

        [Index(11)]
        [Name("الجنسية")]
        public string Nationality { get; set; }

        [Index(12)]
        [Name("الرقم الوطني")]
        public string NationalNumber { get; set; }

        [Index(13)]
        [Name("رقم الوثيقة")]
        public string DocumentNumber { get; set; }

        [Index(14)]
        [Name("نوع الوثيقة")]
        public string DocumentType { get; set; }

        [Index(15)]
        [Name("نشاط العميل")]
        public string AgentOccupation { get; set; }

        [Index(16)]
        [Name("عنوان العميل")]
        public string AgentAddress { get; set; }

        // - - - Computed/Compound Properties - - -
        [Optional]
        public string CompanyName { get; set; }
        [Optional]
        public string FamilyNumber { get; set; }
        [Optional]
        public string PassportNumber { get; set; }
        [Optional]
        public string TemporaryCardNumber { get; set; }
        [Optional]
        [Name("تاريخ إدخال العميل")]
        public DateTime? BankCustomerInsertDate { get; set; }

        // - - - Fuzzy Matched Specifiers - - -
        // These fields are used for CSV writing only. Some notes:
        // 1. [NotMapped] to DB (we don't want it materialized in DB, already have FuzzyMatchedCustomer for that)
        // 2. [Optional] ignored on CSV reading (we only need it for writing)

        // Matching DateTime stamp, determines when the Matching happened
        [NotMapped]
        [Optional]
        [Name("تاريخ المطابقة")]
        public DateTime? MatchingDateTime { get; set; }

        [NotMapped]
        [Optional]
        public bool? MatchedName { get; set; }
        [NotMapped]
        [Optional]
        public bool? MatchedNationalNumber { get; set; }
        [NotMapped]
        [Optional]
        public bool? MatchedFamilyNumber { get; set; }
        [NotMapped]
        [Optional]
        public bool? MatchedTemporaryCardNumber { get; set; }
        [NotMapped]
        [Optional]
        public bool? MatchedPassportNumber { get; set; }
        [NotMapped]
        [Optional]
        public bool? MatchedCompanyName { get; set; }
        [NotMapped]
        [Optional]
        public bool? MatchedCompanyRecord { get; set; }

        // MatchingOperationGUID is used when writing to CSV. It is assigned from FuzzyMatchedCustomer thus `NotMapped` to SQL DB. Refer to `FuzzyMatchOperationGUID` below which: 1. Is mapped to SQL DB 2. Belongs to BankCustomer model 3. Is not used in CSV writing.
        [NotMapped]
        [Optional]
        public Guid? MatchingOperationGUID { get; set; } 

        // - - - Match explanation (CSV writing only, Dec 2026) - - -
        [NotMapped]
        [Optional]
        [Name("درجة الثقة")]
        public int? MatchScore { get; set; }
        [NotMapped]
        [Optional]
        [Name("سبب المطابقة")]
        public string MatchReason { get; set; }
        [NotMapped]
        [Optional]
        [Name("الاسم في القرار")]
        public string MatchedDecisionName { get; set; }
        [NotMapped]
        [Optional]
        [Name("أرقام القرارات")]
        public string MatchedDecisionNumbers { get; set; }

        // - - - FuzzyMatching/FuzzySearch - - -
        [Ignore]
        public bool FuzzyMatched { get; set; }
        [Ignore]
        public Guid? FuzzyMatchOperationGUID { get; set; }
        [Ignore]
        public DateTime? FuzzyMatchDate { get; set; }
    }
}
