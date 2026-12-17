using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ReservationPro.Configuration;
using ReservationPro.Models;

namespace ReservationPro.Parser.Customer
{
    public static class SKBFuzzyMatcher
    {
        private static bool IsCurrentlyMatching = false;

        /// <summary>
        /// Done after inserting new decisions or new BankCustomers
        /// </summary>
        public static async Task PerformMatch(IConfiguration configuration, ILogger logger, bool isMatchingTriggerdByDecisions)
        {
            // FIXME REMOVEME DEBUG TESTING ONLY
            //return;

            if (IsCurrentlyMatching)
            {
                logger.LogInformation("[INFO]: SKBFuzzyMatcher cannot execute PerformMatch, as fuzzy matching is already in progress.");
                return;
            }
            IsCurrentlyMatching = true;

            // initialize appDbContext
            var appDbOptionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
            // wait for 1 hour -- timeout used for command execution: 1. https://stackoverflow.com/a/47313244 2. https://docs.microsoft.com/en-us/dotnet/api/system.data.sqlclient.sqlcommand.commandtimeout
            var commandTimeoutTimespan = TimeSpan.FromHours(1);
            appDbOptionsBuilder.UseSqlServer(
                   configuration.GetConnectionString("CustomerCheckerAppDbConnection"), sqlServerOptions => sqlServerOptions.CommandTimeout((int)commandTimeoutTimespan.TotalSeconds)).UseLazyLoadingProxies();
            using AppDbContext appDbContext = new AppDbContext(appDbOptionsBuilder.Options);
            appDbContext.Database.SetCommandTimeout(commandTimeoutTimespan);
            var currentRedundantDatabaseInstanceTypeInt = (int)SKBAppConfiguration.GetCurrentRedundantDatabaseInstanceType(configuration); // 1 or 2
            var fuzzyMatchOperationGUID = Guid.NewGuid().ToString();

            // - - - 1. PRE-MATCH - - -
            logger.LogInformation("- - - - - STARTED FUZZY MATCHING - - - - -");
            var fuzzyWatch = System.Diagnostics.Stopwatch.StartNew();
            var matchingBaseLogGuid = Guid.NewGuid();
            var matchingStartDate = DateTimeOffset.UtcNow;
            {
                // log starting
                var fuzzyMatchingLogStarting = new FuzzyMatchingLog
                {
                    FuzzyMatchOperationGUID = matchingBaseLogGuid,
                    MatchingStartDate = matchingStartDate,
                    MatchingTriggerdByDecisions = isMatchingTriggerdByDecisions,
                    MatchingTriggerdByBankCustomers = !isMatchingTriggerdByDecisions,
                    UsedDataDBInstance = currentRedundantDatabaseInstanceTypeInt,
                };
                appDbContext.Add(fuzzyMatchingLogStarting);
                appDbContext.SaveChanges();
            }
            // - - - 2. MATCH - - -
            // Do perform Fuzzy Matching (lengthy TSQL Stored Procedure call)-
            // usp_DoFuzzyMatchComplete -- stored procedure to do fuzzy matching of the recently-added decisions (Person, Passports, LegalPeople)
            FormattableString spQuery = $"EXEC CustomerCheckerApp.dbo.usp_DoFuzzyMatchComplete @DatabaseInstanceOfCustomerCheckerData = {currentRedundantDatabaseInstanceTypeInt} , @FullNameFuzzyMatchThreshold = {SKBCustomerParser.fuzzyMatchThreshold}, @CustomerRowsNumberToUse = NULL, @BilateralCustomerDecisionCheck = 1, @ResetCustomersFuzzyMatchedFlag = 0, @FuzzyMatchOperationGUID = {fuzzyMatchOperationGUID}";
            try
            {
                Console.WriteLine("###EXEC" + spQuery);
                int execResult = await appDbContext.Database.ExecuteSqlInterpolatedAsync(spQuery);
                Console.WriteLine("###EXEC" + execResult);
            }
            catch (SqlException ex)
            {
                StringBuilder errorMessages = new StringBuilder();
                for (int i = 0; i < ex.Errors.Count; i++)
                {
                    errorMessages.Append("Index #" + i + "\n" +
                        "Message: " + ex.Errors[i].Message + "\n" +
                        "LineNumber: " + ex.Errors[i].LineNumber + "\n" +
                        "Source: " + ex.Errors[i].Source + "\n" +
                        "Procedure: " + ex.Errors[i].Procedure + "\n");
                }
                logger.LogError("ERROR: FuzzyMatching Failed due to error in MS SQL Server execution, probably due to timeout. Supplied reason: " + errorMessages.ToString());
            }
        // - - - 3. POST-MATCH - - -
        var matchingEndtDate = DateTimeOffset.UtcNow;
            var matchingDurationTimeSpan = matchingEndtDate - matchingStartDate;
            {
                // log ending
                var fuzzyMatchingLogEnding = new FuzzyMatchingLog
                {
                    FuzzyMatchOperationGUID = matchingBaseLogGuid,
                    MatchingEndDate = DateTimeOffset.UtcNow,
                    MatchingDurationMilliseconds = (int?)matchingDurationTimeSpan.TotalMilliseconds,
                    MatchingDurationMinutes = (int?)matchingDurationTimeSpan.TotalMinutes,
                    MatchingTriggerdByDecisions = isMatchingTriggerdByDecisions,
                    MatchingTriggerdByBankCustomers = !isMatchingTriggerdByDecisions,
                    UsedDataDBInstance = currentRedundantDatabaseInstanceTypeInt,
                };
                appDbContext.Add(fuzzyMatchingLogEnding);
                appDbContext.SaveChanges();
            }
            fuzzyWatch.Stop();
            var fuzzyMatchingElapsedMs = fuzzyWatch.ElapsedMilliseconds;
            logger.LogInformation($"- - - - - FINISHED FUZZY MATCHING IN {fuzzyMatchingElapsedMs} Milliseconds ({fuzzyMatchingElapsedMs / 1000} Seconds) ({fuzzyMatchingElapsedMs / 1000 / 60} Minutes) - - - - -");

            // important to reset this control flag, allows carrying out further matches
            IsCurrentlyMatching = false;
        }

        /// <summary>
        /// Done as per request of customer_manager user
        /// </summary>
        public static List<BankCustomer> FetchMatchResults(AppDbContext appDbContext, ILogger logger)
        {
            // COURTESY OF https://docs.microsoft.com/en-us/sql/relational-databases/clr-integration-database-objects-user-defined-functions/clr-table-valued-functions?view=sql-server-2016#sample-returning-the-results-of-a-sql-server-query
            using (SqlConnection connection = new SqlConnection(appDbContext.Database.GetDbConnection().ConnectionString))
            {
                var bankCustomers = new List<BankCustomer>();
                connection.Open();

                using (SqlCommand getFuzzyMatchedCustomers = new SqlCommand(
                    "EXEC usp_ExtractFuzzyMatchCustomersFullData;",
                    connection))
                {
                    // this prevents DB/Server timeout timeout
                    getFuzzyMatchedCustomers.CommandTimeout = 0;

                    using (SqlDataReader fuzzyMatchedCustomersReader = getFuzzyMatchedCustomers.ExecuteReader())
                    {
                        while (fuzzyMatchedCustomersReader.Read())
                        {
                            const string k_NotFound = "NotFound";

                            var bankCustomer = new BankCustomer
                            {
                                // Check for null values before getting the string/bool

                                // BankCustomer fields (original)
                                AgentNumber = fuzzyMatchedCustomersReader.GetSqlString(0).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(0).Value,
                                BasicFileNumber = fuzzyMatchedCustomersReader.GetSqlString(1).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(1).Value,
                                AgentName = fuzzyMatchedCustomersReader.GetSqlString(2).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(2).Value,
                                AgentCategory = fuzzyMatchedCustomersReader.GetSqlString(3).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(3).Value,
                                CompanyRecord = fuzzyMatchedCustomersReader.GetSqlString(4).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(4).Value,
                                DWH = fuzzyMatchedCustomersReader.GetSqlString(5).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(5).Value,
                                FatherName = fuzzyMatchedCustomersReader.GetSqlString(6).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(6).Value,
                                MotherName = fuzzyMatchedCustomersReader.GetSqlString(7).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(7).Value,
                                BirthDate = fuzzyMatchedCustomersReader.GetSqlString(8).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(8).Value,
                                BirthPlace = fuzzyMatchedCustomersReader.GetSqlString(9).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(9).Value,
                                CompanyRecordDate = fuzzyMatchedCustomersReader.GetSqlString(10).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(10).Value,
                                Nationality = fuzzyMatchedCustomersReader.GetSqlString(11).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(11).Value,
                                NationalNumber = fuzzyMatchedCustomersReader.GetSqlString(12).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(12).Value,
                                DocumentNumber = fuzzyMatchedCustomersReader.GetSqlString(13).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(13).Value,
                                DocumentType = fuzzyMatchedCustomersReader.GetSqlString(14).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(14).Value,
                                AgentOccupation = fuzzyMatchedCustomersReader.GetSqlString(15).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(15).Value,
                                AgentAddress = fuzzyMatchedCustomersReader.GetSqlString(16).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(16).Value,
                                // Computed fields
                                CompanyName = fuzzyMatchedCustomersReader.GetSqlString(17).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(17).Value,
                                FamilyNumber = fuzzyMatchedCustomersReader.GetSqlString(18).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(18).Value,
                                PassportNumber = fuzzyMatchedCustomersReader.GetSqlString(19).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(19).Value,
                                TemporaryCardNumber = fuzzyMatchedCustomersReader.GetSqlString(20).IsNull ? k_NotFound : fuzzyMatchedCustomersReader.GetSqlString(20).Value,
                                BankCustomerInsertDate = !fuzzyMatchedCustomersReader.GetName(21).Equals("BankCustomerInsertDate", StringComparison.InvariantCultureIgnoreCase) ? null : (DateTime?)fuzzyMatchedCustomersReader.GetDateTime(21),
                                // IsMatched fields
                                MatchingDateTime = !fuzzyMatchedCustomersReader.GetName(22).Equals("MatchingDateTime", StringComparison.InvariantCultureIgnoreCase) ? null : (DateTime?)fuzzyMatchedCustomersReader.GetDateTime(22),
                                MatchedName = fuzzyMatchedCustomersReader.GetSqlByte(23).IsNull ? false : Convert.ToBoolean(fuzzyMatchedCustomersReader.GetSqlByte(23).Value),
                                MatchedNationalNumber = fuzzyMatchedCustomersReader.GetSqlByte(24).IsNull ? false : Convert.ToBoolean(fuzzyMatchedCustomersReader.GetSqlByte(24).Value),
                                MatchedFamilyNumber = fuzzyMatchedCustomersReader.GetSqlByte(25).IsNull ? false : Convert.ToBoolean(fuzzyMatchedCustomersReader.GetSqlByte(25).Value),
                                MatchedTemporaryCardNumber = fuzzyMatchedCustomersReader.GetSqlByte(26).IsNull ? false : Convert.ToBoolean(fuzzyMatchedCustomersReader.GetSqlByte(26).Value),
                                MatchedPassportNumber = fuzzyMatchedCustomersReader.GetSqlByte(27).IsNull ? false : Convert.ToBoolean(fuzzyMatchedCustomersReader.GetSqlByte(27).Value),
                                MatchedCompanyName = fuzzyMatchedCustomersReader.GetSqlByte(28).IsNull ? false : Convert.ToBoolean(fuzzyMatchedCustomersReader.GetSqlByte(28).Value),
                                MatchedCompanyRecord = fuzzyMatchedCustomersReader.GetSqlByte(29).IsNull ? false : Convert.ToBoolean(fuzzyMatchedCustomersReader.GetSqlByte(29).Value),
                                MatchingOperationGUID = fuzzyMatchedCustomersReader.GetSqlGuid(30).IsNull ? null : (Guid?)fuzzyMatchedCustomersReader.GetSqlGuid(30).Value,
                            };

                            bankCustomers.Add(bankCustomer);
                        }
                    }
                }
                connection.Close();
                return bankCustomers;
            }
        }
    }
}
