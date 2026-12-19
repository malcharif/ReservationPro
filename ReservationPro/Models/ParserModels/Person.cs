using System;
using System.Text.Json.Serialization;
using ReservationPro.Converters;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Collections.Generic;

namespace ReservationPro.Models
{
    public class Person
    {
        // - - - Id (PK) - - -
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.None)]
        [JsonIgnore]//[JsonPropertyName("id")]
        public int? PersonId { get; set; }

        // - - - Original JSON Id PK -- Used for uniquely referencing to the same object even after re-initializing our DB from scratch - - -
        [JsonPropertyName("id")]
        public int? OriginalPersonId { get; set; }

        // - - - Area - - -
        [JsonPropertyName("area")]
        public virtual Area Area { get; set; }

        // - - - Nationality - - -
        [JsonPropertyName("nationality")]
        public virtual Nationality Nationality { get; set; }

        // - - - NationalNumber - - -
        [JsonPropertyName("nationalNo")]
        public string NationalNumber { get; set; }

        // - - - IdentityNumber - - -
        [JsonPropertyName("identityNo")]
        public string IdentityNumber { get; set; }

        // - - - TemporaryCardNumber - - -
        [JsonPropertyName("temporaryCardNo")]
        public string TemporaryCardNumber { get; set; }

        // - - - FirstName - - -
        [JsonPropertyName("firstName")]
        public string FirstName { get; set; }

        // - - - LastName - - -
        [JsonPropertyName("lastName")]
        public string LastName { get; set; }

        // - - - MotherName - - -
        [JsonPropertyName("motherName")]
        public string MotherName { get; set; }

        // - - - FatherName - - -
        [JsonPropertyName("fatherName")]
        public string FatherName { get; set; }

        // - - - BirthPlace - - -
        [JsonPropertyName("birthPlace")]
        public string BirthPlace { get; set; }

        // - - - BirthDate - - -
        [JsonPropertyName("birthDate")]
        [JsonConverter(typeof(DateTimeOffsetConverter))]
        public DateTimeOffset? BirthDate { get; set; }

        // - - - Address - - -
        [JsonPropertyName("address")]
        public string Address { get; set; }

        // - - - Entry - - -
        [JsonPropertyName("entry")]
        public string Entry { get; set; }

        // - - - Gender - - -
        [JsonPropertyName("gender")]
        public bool? Gender { get; set; }

        // - - - MaritalStatus - - -
        [JsonPropertyName("maretalStatus")]
        public bool? MaritalStatus { get; set; }

        // - - - Employer - - -
        [JsonPropertyName("employer")]
        public string Employer { get; set; }

        // - - - Comment - - -
        [JsonPropertyName("comment")]
        public string Comment { get; set; }

        // - - - IsSyrianOrPalestinianOrOther - - -
        [JsonPropertyName("syrOrPalestOrOther")]
        public bool? IsSyrianOrPalestinianOrOther { get; set; }

        // - - - FamilyNumber - - -
        [JsonPropertyName("familyNumber")]
        public string FamilyNumber { get; set; }

        // - - - Passports - - -
        [JsonPropertyName("passports")]
        public virtual ICollection<Passport> Passports { get; set; }

        // - - - PersonType - - -
        /*
        /// <summary>
        /// Object/s of #Uknown value #?
        /// </summary>
        [JsonPropertyName("personType")]
        public virtual PersonType PersonType { get; set; }
        */

        // - - - Computed/Compound Properties - - -
        // set in DataDbContext on insert
        [JsonIgnore]
        public string FullName { get; private set; }

        // set in DataDbContext on insert
        [JsonIgnore]
        public string FirstLastName { get; private set; }

        // - - - FuzzyMatching/FuzzySearch - - -
        [JsonIgnore]
        public bool FuzzyMatched { get; set; }
        [JsonIgnore]
        public Guid? FuzzyMatchOperationGUID { get; set; }
        [JsonIgnore]
        public DateTime? FuzzyMatchDate { get; set; }

        // - - - Normalized search columns (filled by Search.SearchIndexer) - - -
        [JsonIgnore, MaxLength(400)]
        public string SearchFullName { get; set; }
        [JsonIgnore, MaxLength(400)]
        public string SearchFullNameCompact { get; set; }
        [JsonIgnore, MaxLength(200)]
        public string SearchFirstName { get; set; }
        [JsonIgnore, MaxLength(200)]
        public string SearchFatherName { get; set; }
        [JsonIgnore, MaxLength(200)]
        public string SearchLastName { get; set; }
        [JsonIgnore, MaxLength(200)]
        public string SearchMotherName { get; set; }
        [JsonIgnore, MaxLength(200)]
        public string SearchNationalNumber { get; set; }
        [JsonIgnore]
        public byte? SearchIndexVersion { get; set; }
    }
}