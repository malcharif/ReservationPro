using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class FuzzyMatchingLog
    {
        [Key]
        public int Id { get; set; }

        // GUID/UniqueIdentifier used for logging, goal is to group logs of usp_DoFuzzyMatchComplete & usp_DoFuzzyMatchPartial that were generated from the same initial invokation of usp_DoFuzzyMatchComplete
        public Guid? FuzzyMatchOperationGUID { get; set; }

        #region Fuzzy Matching Properties
        /// <summary>
        /// Was fuzzy matching successful?
        /// </summary>
        public bool? IsFuzzyMatchingSuccessful { get; set; }

        // FuzzyMatching start/end date
        public DateTimeOffset? MatchingStartDate { get; set; }
        public DateTimeOffset? MatchingEndDate { get; set; }
        public int? MatchingDurationMilliseconds { get; set; }
        public int? MatchingDurationMinutes { get; set; }

        // Was FuzzyMatching triggered by a decision/ProvisionallySeizedEntity CRUD operation (only insert for now)
        public bool? MatchingTriggerdByDecisions { get; set; }
        // Was FuzzyMatching triggered by an agent/BankCustomers CRUD operation (only insert for now)
        public bool? MatchingTriggerdByBankCustomers { get; set; }
        #endregion

        #region Fuzzy Matching Parameters
        // # Common parameters for both Complete & Partial procedures
        // 1 or 2: specify which instance of CustomerCheckerData database to use (CustomerCheckerData1 or CustomerCheckerData2)
        public int? DatabaseInstanceOfCustomerCheckerData { get; set; }
        // 0-100: percentage of FuzzyMatch threshold. Highly recommended not to change this flag from its default value (95). If changed from the last full re-scan, then `DatabaseInstanceOfCustomerCheckerData` should be set to TRUE to do a full re-scan.
        public int? FuzzyMatchThreshold { get; set; }
        // NULL OR [0~SELECT COUNT(BankCustomers)]: null or constant number representing of BankCustomers rows to iterate. Useful when doing partial cumulative matching. Use NULL as * (iterating over all rows)
        public int? CustomerRowsNumberToUse { get; set; }

        // # Complete Procedure parameters
        // true: match new BankCustomers that are unvisited (FuzzyMatched is FALSE) and UPDATE FuzzyMatched to TRUE
        public bool? MatchOnlyNewBankCustomers { get; set; }
        // true: match new decisions (Person, Passports, LegalPeople) that are unvisited (FuzzyMatched is FALSE) and UPDATE FuzzyMatched to TRUE
        public bool? MatchOnlyNewDecisions { get; set; }

        // # Partial Procedure parameters
        // true: check Customers against all Decisions then Decisions against all Customers. false: check ONLY Customers against all decisions
        public bool? BilateralCustomerDecisionCheck { get; set; }
        // true: reset all FuzzyMatched flag on all customers & decisions rows (full re-scan), may also TRUNCATE & resets FuzzyMatchedCustomers
        public bool? ResetCustomersFuzzyMatchedFlag { get; set; }
        #endregion

        #region Fuzzy Matching Generic Logging Values
        // Reserved for generalized use (Key-Value Pair logging)
        public string GenericLogItemKey { get; set; }
        public string GenericLogItemValue { get; set; }
        #endregion

        #region Fuzzy Matching TempTables Stats
        public int? MatchingStatsTempCustomerCount { get; set; }
        public int? MatchingStatsTempPersonCount { get; set; }
        public int? MatchingStatsTempPersonUniqueCount { get; set; }
        public int? MatchingStatsTempPassportCount { get; set; }
        public int? MatchingStatsTempCompanyCount { get; set; }
        public int? MatchingStatsTempFuzzyMatchedCustomersCount { get; set; }
        #endregion

        #region DB Meta Info Properties
        /// <summary>
        /// Redundant DataDB instance used for inserting matched entities
        /// Stored from C# and not TSQL
        /// 
        /// Accepted values are:
        /// - "1" i.e. `RedundantDatabaseInstanceType.first`
        /// - "2" i.e. `RedundantDatabaseInstanceType.second`
        /// </summary>
        public int? UsedDataDBInstance { get; set; }

        /// <summary>
        /// BankCustomers matched (not necessarily inserted)
        /// </summary>
        public Int64? EntitiesMatchedCount { get; set; }

        /// <summary>
        /// BankCustoemrs inserted (<= EntitiesMatchedCount)
        /// </summary>
        public Int64? EntitiesInsertedCount { get; set; }
        #endregion
    }
}
