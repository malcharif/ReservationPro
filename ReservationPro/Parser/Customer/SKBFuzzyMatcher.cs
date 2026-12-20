using System;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>
        /// Done after inserting new decisions or new BankCustomers
        /// </summary>
        public static async Task PerformMatch(IConfiguration configuration, ILogger logger, bool isMatchingTriggerdByDecisions)
        {
            // Dec 2026: the in-app engine (Matching/CustomerMatchingService) is the default.
            // Set SKBApp:MatchingEngine = "SqlClr" to use the legacy SQLCLR stored procedure below.
            if (!string.Equals(configuration["SKBApp:MatchingEngine"], "SqlClr", StringComparison.OrdinalIgnoreCase))
            {
                await ReservationPro.Matching.CustomerMatchingService.RunAsync(configuration, logger, ReservationPro.Matching.MatchScope.Incremental, isMatchingTriggerdByDecisions, System.Threading.CancellationToken.None);
                return;
            }

            // FIXME REMOVEME DEBUG TESTING ONLY
            //return;

            // legacy path: share the lock with the in-app engine (the old static bool was never reset
            // when SaveChanges threw, which silently stopped all matching until the app restarted)
            if (!await ReservationPro.Matching.CustomerMatchingService.MatchLock.WaitAsync(TimeSpan.FromSeconds(1)))
            {
                logger.LogInformation("[INFO]: SKBFuzzyMatcher cannot execute PerformMatch, as fuzzy matching is already in progress.");
                return;
            }
            try
            {

            // initialize appDbContext
            var appDbOptionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
            // wait for 1 hour -- timeout used for command execution: 1. https://stackoverflow.com/a/47313244 2. https://docs.microsoft.com/en-us/dotnet/api/system.data.sqlclient.sqlcommand.commandtimeout
            var commandTimeoutTimespan = TimeSpan.FromHours(1);
            appDbOptionsBuilder.UseSqlServer(
                   configuration.GetConnectionString("CustomerCheckerAppDbConnection"), sqlServerOptions => ReservationPro.Models.SqlCompat.Apply(sqlServerOptions.CommandTimeout((int)commandTimeoutTimespan.TotalSeconds))).UseLazyLoadingProxies();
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

            }
            finally
            {
                ReservationPro.Matching.CustomerMatchingService.MatchLock.Release();
            }
        }

        /// <summary>
        /// Builds the matching file ("SuspectCustomers.csv"): one row per flagged customer with
        /// what matched, the confidence, the name as written in the decision and the decision numbers.
        /// Dec 2026: computed here instead of the usp_ExtractFuzzyMatchCustomersFullData stored procedure
        /// (the deployed procedure returned a different date column than the code expected).
        /// </summary>
        public static List<BankCustomer> FetchMatchResults(AppDbContext appDbContext, ILogger logger)
        {
            var matches = appDbContext.FuzzyMatchedCustomers.AsNoTracking().ToList();
            var groups = matches
                .GroupBy(m => (m.OriginalBankCustomerAgentNumber ?? "") + "\u001F" + (m.OriginalBankCustomerBasicFileNumber ?? ""))
                .ToDictionary(g => g.Key, g => g.ToList());

            var customers = appDbContext.BankCustomers.AsNoTracking().ToList()
                .GroupBy(c => (c.AgentNumber ?? "") + "\u001F" + (c.BasicFileNumber ?? ""))
                .ToDictionary(g => g.Key, g => g.First());

            var result = new List<(BankCustomer Customer, int Cumulative, int Score, int FirstId)>();
            foreach (var kv in groups)
            {
                if (!customers.TryGetValue(kv.Key, out var source)) continue;
                var rows = kv.Value;
                var c = new BankCustomer
                {
                    AgentNumber = source.AgentNumber,
                    BasicFileNumber = source.BasicFileNumber,
                    AgentName = source.AgentName,
                    AgentCategory = source.AgentCategory,
                    CompanyRecord = source.CompanyRecord,
                    DWH = source.DWH,
                    FatherName = source.FatherName,
                    MotherName = source.MotherName,
                    BirthDate = source.BirthDate,
                    BirthPlace = source.BirthPlace,
                    CompanyRecordDate = source.CompanyRecordDate,
                    Nationality = source.Nationality,
                    NationalNumber = source.NationalNumber,
                    DocumentNumber = source.DocumentNumber,
                    DocumentType = source.DocumentType,
                    AgentOccupation = source.AgentOccupation,
                    AgentAddress = source.AgentAddress,
                    CompanyName = source.CompanyName ?? "NotFound",
                    FamilyNumber = source.FamilyNumber ?? "NotFound",
                    PassportNumber = source.PassportNumber ?? "NotFound",
                    TemporaryCardNumber = source.TemporaryCardNumber ?? "NotFound",
                    BankCustomerInsertDate = source.BankCustomerInsertDate,
                    MatchingDateTime = rows.Max(r => r.MatchingDateTime),
                    MatchedName = rows.Any(r => r.MatchedName == true),
                    MatchedNationalNumber = rows.Any(r => r.MatchedNationalNumber == true),
                    MatchedFamilyNumber = rows.Any(r => r.MatchedFamilyNumber == true),
                    MatchedTemporaryCardNumber = rows.Any(r => r.MatchedTemporaryCardNumber == true),
                    MatchedPassportNumber = rows.Any(r => r.MatchedPassportNumber == true),
                    MatchedCompanyName = rows.Any(r => r.MatchedCompanyName == true),
                    MatchedCompanyRecord = rows.Any(r => r.MatchedCompanyRecord == true),
                    MatchingOperationGUID = rows.OrderByDescending(r => r.MatchingDateTime).Select(r => r.MatchingOperationGUID).FirstOrDefault(),
                    MatchScore = rows.Max(r => r.MatchScore ?? r.MatchingThresholdUsed),
                    MatchReason = JoinDistinct(rows.Select(r => r.MatchReason), 400),
                    MatchedDecisionName = JoinDistinct(rows.Select(r => r.MatchedDecisionName), 600),
                    MatchedDecisionNumbers = JoinDistinct(rows.SelectMany(r => (r.MatchedDecisionNumbers ?? "").Split(" ، ")), 1500),
                };
                var cumulative = new[] { c.MatchedName, c.MatchedNationalNumber, c.MatchedFamilyNumber, c.MatchedTemporaryCardNumber, c.MatchedPassportNumber, c.MatchedCompanyName, c.MatchedCompanyRecord }.Count(b => b == true);
                result.Add((c, cumulative, c.MatchScore ?? 0, rows.Min(r => r.Id)));
            }

            return result
                .OrderByDescending(r => r.Cumulative)
                .ThenByDescending(r => r.Score)
                .ThenBy(r => r.FirstId)
                .Select(r => r.Customer)
                .ToList();
        }

        private static string JoinDistinct(IEnumerable<string> values, int max)
        {
            var s = string.Join(" ، ", values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct());
            return s.Length <= max ? s : s.Substring(0, max) + "…";
        }
    }
}
