using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ReservationPro.Models;

namespace ReservationPro.Matching
{
    public enum MatchScope
    {
        /// new customers × all decisions, then all customers × new decisions
        Incremental,
        /// all customers × all decisions (adds only matches that are not stored yet)
        FullRescan,
    }

    public sealed class MatchRunStats
    {
        public MatchScope Scope { get; set; }
        public int CustomersIndexed { get; set; }
        public int NewCustomers { get; set; }
        public long PersonsChecked { get; set; }
        public long PassportsChecked { get; set; }
        public long CompaniesChecked { get; set; }
        public long NewMatches { get; set; }
        public TimeSpan Duration { get; set; }
        public bool Skipped { get; set; }
        public string Error { get; set; }

        public override string ToString() =>
            $"customers={CustomersIndexed} (new {NewCustomers}), persons={PersonsChecked}, passports={PassportsChecked}, companies={CompaniesChecked}, newMatches={NewMatches}, {Duration.TotalSeconds:0}s";
    }

    /// <summary>
    /// Matches decision people / passports / companies against bank customers using <see cref="NameMatcher"/>
    /// and stores results in FuzzyMatchedCustomers (the table behind the matching file).
    ///
    /// Replaces the SQLCLR stored procedure (usp_DoFuzzyMatchComplete) by default:
    ///  - works for both Data DB instances (the stored procedure only handled instance 2),
    ///  - Arabic-aware (hamza, ta marbuta, ya, diacritics, compound names, "ال"),
    ///  - linear time instead of customers × decisions, so a full re-scan takes minutes not hours,
    ///  - progress is saved per batch: a crash never loses or skips a decision.
    /// Set SKBApp:MatchingEngine = "SqlClr" to go back to the stored procedure.
    /// </summary>
    public static class CustomerMatchingService
    {
        public static readonly SemaphoreSlim MatchLock = new SemaphoreSlim(1, 1);
        private const int StreamBatchSize = 5000;

        public static MatchRunStats LastRun { get; private set; }
        public static DateTimeOffset? LastRunAt { get; private set; }
        public static bool IsRunning => MatchLock.CurrentCount == 0;

        public static async Task<MatchRunStats> RunAsync(IConfiguration configuration, ILogger logger, MatchScope scope, bool triggeredByDecisions, CancellationToken ct)
        {
            var stats = new MatchRunStats { Scope = scope };
            if (!await MatchLock.WaitAsync(TimeSpan.FromSeconds(1), ct))
            {
                // another run is in progress; rows it has not seen yet keep FuzzyMatched = 0 and are picked up next time
                logger.LogInformation("[Match] already running, skipped");
                stats.Skipped = true;
                return stats;
            }
            var watch = Stopwatch.StartNew();
            var operationGuid = Guid.NewGuid();
            try
            {
                using var appDb = CreateAppDb(configuration);
                using var dataDb = CreateDataDb(configuration);
                var instance = (int)SKBAppConfiguration.GetCurrentRedundantDatabaseInstanceType(configuration);

                if (scope == MatchScope.Incremental)
                {
                    // cheap checks (filtered indexes): nothing new → nothing to do
                    var anyNew = await appDb.BankCustomers.AnyAsync(c => !c.FuzzyMatched, ct)
                        || await dataDb.Person.AnyAsync(p => !p.FuzzyMatched, ct)
                        || await dataDb.Passports.AnyAsync(p => !p.FuzzyMatched, ct)
                        || await dataDb.LegalPeople.AnyAsync(p => !p.FuzzyMatched, ct);
                    if (!anyNew)
                    {
                        stats.Duration = watch.Elapsed;
                        return stats;
                    }
                }

                appDb.FuzzyMatchingLogs.Add(new FuzzyMatchingLog
                {
                    FuzzyMatchOperationGUID = operationGuid,
                    MatchingStartDate = DateTimeOffset.UtcNow,
                    MatchingTriggerdByDecisions = triggeredByDecisions,
                    MatchingTriggerdByBankCustomers = !triggeredByDecisions,
                    UsedDataDBInstance = instance,
                    DatabaseInstanceOfCustomerCheckerData = instance,
                    ResetCustomersFuzzyMatchedFlag = scope == MatchScope.FullRescan,
                    GenericLogItemKey = "engine",
                    GenericLogItemValue = "InApp v1",
                });
                await appDb.SaveChangesAsync(ct);

                var known = await LoadExistingPairsAsync(appDb, ct);
                var store = new MatchStore(appDb, dataDb, known, operationGuid);

                if (scope == MatchScope.Incremental)
                {
                    // 1. NEW customers against ALL decisions
                    var newCustomers = await LoadCustomersAsync(appDb, onlyNew: true, ct);
                    stats.NewCustomers = newCustomers.Count;
                    if (newCustomers.Count > 0)
                    {
                        var matcher = new NameMatcher(newCustomers.Select(c => c.Record));
                        await StreamDecisionsAsync(dataDb, matcher, store, stats, onlyNew: false, markMatched: false, ct);
                        await MarkCustomersAsync(appDb, newCustomers.Max(c => c.Id), operationGuid, ct);
                    }

                    // 2. ALL customers against NEW decisions
                    var allCustomers = await LoadCustomersAsync(appDb, onlyNew: false, ct);
                    stats.CustomersIndexed = allCustomers.Count;
                    var fullMatcher = new NameMatcher(allCustomers.Select(c => c.Record));
                    await StreamDecisionsAsync(dataDb, fullMatcher, store, stats, onlyNew: true, markMatched: true, ct);
                }
                else
                {
                    var allCustomers = await LoadCustomersAsync(appDb, onlyNew: false, ct);
                    stats.CustomersIndexed = allCustomers.Count;
                    var fullMatcher = new NameMatcher(allCustomers.Select(c => c.Record));
                    await StreamDecisionsAsync(dataDb, fullMatcher, store, stats, onlyNew: false, markMatched: true, ct);
                    if (allCustomers.Count > 0)
                    {
                        await MarkCustomersAsync(appDb, allCustomers.Max(c => c.Id), operationGuid, ct);
                    }
                }

                stats.NewMatches = store.Inserted;
                stats.Duration = watch.Elapsed;
                appDb.FuzzyMatchingLogs.Add(new FuzzyMatchingLog
                {
                    FuzzyMatchOperationGUID = operationGuid,
                    MatchingEndDate = DateTimeOffset.UtcNow,
                    MatchingDurationMilliseconds = (int)Math.Min(int.MaxValue, watch.ElapsedMilliseconds),
                    MatchingDurationMinutes = (int)watch.Elapsed.TotalMinutes,
                    IsFuzzyMatchingSuccessful = true,
                    MatchingTriggerdByDecisions = triggeredByDecisions,
                    MatchingTriggerdByBankCustomers = !triggeredByDecisions,
                    UsedDataDBInstance = instance,
                    MatchingStatsTempCustomerCount = stats.CustomersIndexed,
                    MatchingStatsTempPersonCount = (int)Math.Min(int.MaxValue, stats.PersonsChecked),
                    MatchingStatsTempPassportCount = (int)Math.Min(int.MaxValue, stats.PassportsChecked),
                    MatchingStatsTempCompanyCount = (int)Math.Min(int.MaxValue, stats.CompaniesChecked),
                    MatchingStatsTempFuzzyMatchedCustomersCount = (int)Math.Min(int.MaxValue, stats.NewMatches),
                    GenericLogItemKey = "engine",
                    GenericLogItemValue = "InApp v1 " + scope,
                });
                await appDb.SaveChangesAsync(CancellationToken.None);
                logger.LogInformation("[Match] {Scope} done: {Stats}", scope, stats);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                stats.Error = ex.Message;
                stats.Duration = watch.Elapsed;
                logger.LogError(ex, "[Match] {Scope} failed", scope);
            }
            finally
            {
                LastRun = stats;
                LastRunAt = DateTimeOffset.UtcNow;
                MatchLock.Release();
            }
            if (stats.Error != null || stats.NewCustomers > 0 || stats.PersonsChecked > 0 || stats.CompaniesChecked > 0 || scope == MatchScope.FullRescan)
            {
                Parser.MemoryRelief.AfterHeavyWork();
                Parser.SyncLogWriter.Write(configuration, new SyncLog
                {
                    StartedAt = DateTimeOffset.UtcNow - stats.Duration,
                    Kind = SyncLogKind.Match,
                    Source = scope == MatchScope.FullRescan ? "full" : (triggeredByDecisions ? "decisions" : "customers"),
                    Status = stats.Error != null ? SyncLogStatus.Failed : (stats.NewMatches > 0 ? SyncLogStatus.Ok : SyncLogStatus.NothingNew),
                    NewMatches = (int)Math.Min(int.MaxValue, stats.NewMatches),
                    Message = $"عملاء: {stats.CustomersIndexed} (جدد {stats.NewCustomers})، أشخاص: {stats.PersonsChecked}، شركات: {stats.CompaniesChecked}، مدة: {stats.Duration.TotalSeconds:0} ث",
                    Error = stats.Error,
                }, logger);
            }
            return stats;
        }

        // ------------------------------------------------------------------ loading

        private sealed class LoadedCustomer
        {
            public int Id;
            public CustomerRecord Record;
        }

        private static async Task<List<LoadedCustomer>> LoadCustomersAsync(AppDbContext appDb, bool onlyNew, CancellationToken ct)
        {
            var query = appDb.BankCustomers.AsNoTracking();
            if (onlyNew) query = query.Where(c => !c.FuzzyMatched);
            return (await query.Select(c => new
            {
                c.BankCustomerId, c.AgentNumber, c.BasicFileNumber, c.AgentName, c.FatherName, c.AgentCategory, c.NationalNumber,
                c.DocumentNumber, c.FamilyNumber, c.PassportNumber, c.TemporaryCardNumber, c.CompanyName, c.CompanyRecord,
            }).ToListAsync(ct)).Select(c => new LoadedCustomer
            {
                Id = c.BankCustomerId,
                Record = new CustomerRecord
                {
                    AgentNumber = c.AgentNumber, BasicFileNumber = c.BasicFileNumber, AgentName = c.AgentName, FatherName = c.FatherName,
                    AgentCategory = c.AgentCategory, NationalNumber = c.NationalNumber, DocumentNumber = c.DocumentNumber,
                    FamilyNumber = c.FamilyNumber, PassportNumber = c.PassportNumber, TemporaryCardNumber = c.TemporaryCardNumber,
                    CompanyName = c.CompanyName, CompanyRecord = c.CompanyRecord,
                },
            }).ToList();
        }

        private static async Task<HashSet<string>> LoadExistingPairsAsync(AppDbContext appDb, CancellationToken ct)
        {
            var rows = await appDb.FuzzyMatchedCustomers.AsNoTracking()
                .Select(f => new { f.OriginalBankCustomerAgentNumber, f.OriginalBankCustomerBasicFileNumber, f.OriginalPersonId, f.OriginalPassportId, f.OriginalLegalPersonId })
                .ToListAsync(ct);
            return new HashSet<string>(rows.Select(r => PairKey(r.OriginalBankCustomerAgentNumber, r.OriginalBankCustomerBasicFileNumber, r.OriginalPersonId, r.OriginalPassportId, r.OriginalLegalPersonId)), StringComparer.Ordinal);
        }

        internal static string PairKey(string agent, string basic, int? personId, int? passportId, int? legalPersonId)
            => $"{agent}\u001F{basic}\u001F{personId}\u001F{passportId}\u001F{legalPersonId}";

        // ------------------------------------------------------------------ streaming decisions

        private static async Task StreamDecisionsAsync(DataDbContext dataDb, NameMatcher matcher, MatchStore store, MatchRunStats stats, bool onlyNew, bool markMatched, CancellationToken ct)
        {
            if (matcher.CustomerCount == 0 && !markMatched) return;

            // Persons
            var lastId = 0;
            while (true)
            {
                var q = dataDb.Person.AsNoTracking().Where(p => p.PersonId > lastId);
                if (onlyNew) q = q.Where(p => !p.FuzzyMatched);
                var batch = await q.OrderBy(p => p.PersonId).Take(StreamBatchSize)
                    .Select(p => new { p.PersonId, p.OriginalPersonId, p.FirstName, p.FatherName, p.LastName, p.MotherName, p.NationalNumber, p.IdentityNumber, p.TemporaryCardNumber, p.FamilyNumber })
                    .ToListAsync(ct);
                if (batch.Count == 0) break;
                var hits = new List<MatchHit>();
                foreach (var p in batch)
                {
                    // every row is checked: the same person id can come with more data (e.g. a national number) in a later decision
                    stats.PersonsChecked++;
                    hits.AddRange(matcher.MatchPerson(new DecisionPersonRecord
                    {
                        OriginalPersonId = p.OriginalPersonId, FirstName = p.FirstName, FatherName = p.FatherName, LastName = p.LastName,
                        MotherName = p.MotherName, NationalNumber = p.NationalNumber, IdentityNumber = p.IdentityNumber,
                        TemporaryCardNumber = p.TemporaryCardNumber, FamilyNumber = p.FamilyNumber,
                    }));
                }
                await store.SaveAsync(hits, ct);
                var from = batch[0].PersonId.Value;
                lastId = batch[batch.Count - 1].PersonId.Value;
                if (markMatched)
                {
                    var to = lastId;
                    var now = DateTime.UtcNow;
                    await dataDb.Person.Where(p => p.PersonId >= from && p.PersonId <= to && !p.FuzzyMatched)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.FuzzyMatched, true).SetProperty(p => p.FuzzyMatchDate, now).SetProperty(p => p.FuzzyMatchOperationGUID, store.OperationGuid), ct);
                }
            }

            // Passports
            lastId = 0;
            while (true)
            {
                var q = dataDb.Passports.AsNoTracking().Where(p => p.PassportId > lastId);
                if (onlyNew) q = q.Where(p => !p.FuzzyMatched);
                var batch = await q.OrderBy(p => p.PassportId).Take(StreamBatchSize)
                    .Select(p => new { p.PassportId, p.OriginalPassportId, p.PassportNumber, p.PersonId })
                    .ToListAsync(ct);
                if (batch.Count == 0) break;
                var hits = new List<MatchHit>();
                foreach (var p in batch)
                {
                    if (string.IsNullOrWhiteSpace(p.PassportNumber)) continue;
                    stats.PassportsChecked++;
                    hits.AddRange(matcher.MatchPassport(new DecisionPassportRecord { OriginalPassportId = p.OriginalPassportId, PassportNumber = p.PassportNumber }));
                }
                await store.SaveAsync(hits, ct);
                var from = batch[0].PassportId.Value;
                lastId = batch[batch.Count - 1].PassportId.Value;
                if (markMatched)
                {
                    var to = lastId;
                    var now = DateTime.UtcNow;
                    await dataDb.Passports.Where(p => p.PassportId >= from && p.PassportId <= to && !p.FuzzyMatched)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.FuzzyMatched, true).SetProperty(p => p.FuzzyMatchDate, now).SetProperty(p => p.FuzzyMatchOperationGUID, store.OperationGuid), ct);
                }
            }

            // Companies
            lastId = 0;
            while (true)
            {
                var q = dataDb.LegalPeople.AsNoTracking().Where(p => p.LegalPersonId > lastId);
                if (onlyNew) q = q.Where(p => !p.FuzzyMatched);
                var batch = await q.OrderBy(p => p.LegalPersonId).Take(StreamBatchSize)
                    .Select(p => new { p.LegalPersonId, p.OriginalLegalPersonId, p.Name, p.CompanyRecord })
                    .ToListAsync(ct);
                if (batch.Count == 0) break;
                var hits = new List<MatchHit>();
                foreach (var c in batch)
                {
                    stats.CompaniesChecked++;
                    hits.AddRange(matcher.MatchCompany(new DecisionCompanyRecord { OriginalLegalPersonId = c.OriginalLegalPersonId, Name = c.Name, CompanyRecord = c.CompanyRecord }));
                }
                await store.SaveAsync(hits, ct);
                var from = batch[0].LegalPersonId.Value;
                lastId = batch[batch.Count - 1].LegalPersonId.Value;
                if (markMatched)
                {
                    var to = lastId;
                    var now = DateTime.UtcNow;
                    await dataDb.LegalPeople.Where(p => p.LegalPersonId >= from && p.LegalPersonId <= to && !p.FuzzyMatched)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.FuzzyMatched, true).SetProperty(p => p.FuzzyMatchDate, now).SetProperty(p => p.FuzzyMatchOperationGUID, store.OperationGuid), ct);
                }
            }
        }

        private static async Task MarkCustomersAsync(AppDbContext appDb, int maxId, Guid operationGuid, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            await appDb.BankCustomers.Where(c => c.BankCustomerId <= maxId && !c.FuzzyMatched)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.FuzzyMatched, true).SetProperty(c => c.FuzzyMatchDate, now).SetProperty(c => c.FuzzyMatchOperationGUID, operationGuid), ct);
        }

        // ------------------------------------------------------------------ storing

        private sealed class MatchStore
        {
            private readonly AppDbContext _appDb;
            private readonly DataDbContext _dataDb;
            private readonly HashSet<string> _known;
            public Guid OperationGuid { get; }
            public long Inserted { get; private set; }

            public MatchStore(AppDbContext appDb, DataDbContext dataDb, HashSet<string> known, Guid operationGuid)
            {
                _appDb = appDb;
                _dataDb = dataDb;
                _known = known;
                OperationGuid = operationGuid;
            }

            public async Task SaveAsync(List<MatchHit> hits, CancellationToken ct)
            {
                var fresh = new List<MatchHit>();
                foreach (var h in hits)
                {
                    var key = PairKey(h.Customer.AgentNumber, h.Customer.BasicFileNumber, h.OriginalPersonId, h.OriginalPassportId, h.OriginalLegalPersonId);
                    if (_known.Add(key)) fresh.Add(h);
                }
                if (fresh.Count == 0) return;

                var numbers = await DecisionNumberLookup.FindAsync(_dataDb,
                    fresh.Where(h => h.OriginalPersonId.HasValue).Select(h => h.OriginalPersonId.Value).Distinct().ToList(),
                    fresh.Where(h => h.OriginalPassportId.HasValue).Select(h => h.OriginalPassportId.Value).Distinct().ToList(),
                    fresh.Where(h => h.OriginalLegalPersonId.HasValue).Select(h => h.OriginalLegalPersonId.Value).Distinct().ToList(),
                    ct);

                var now = DateTime.Now;
                foreach (var h in fresh)
                {
                    numbers.TryGetValue(DecisionNumberLookup.Key(h), out var info);
                    _appDb.FuzzyMatchedCustomers.Add(new FuzzyMatchedCustomer
                    {
                        OriginalBankCustomerAgentNumber = h.Customer.AgentNumber,
                        OriginalBankCustomerBasicFileNumber = h.Customer.BasicFileNumber,
                        OriginalPersonId = h.OriginalPersonId,
                        OriginalPassportId = h.OriginalPassportId,
                        OriginalLegalPersonId = h.OriginalLegalPersonId,
                        MatchingThresholdUsed = h.Score,
                        MatchScore = h.Score,
                        MatchingOperationGUID = OperationGuid,
                        MatchingDateTime = now,
                        MatchedName = h.Kind.HasFlag(MatchKind.Name) ? true : null,
                        MatchedNationalNumber = h.Kind.HasFlag(MatchKind.NationalNumber) ? true : null,
                        MatchedFamilyNumber = h.Kind.HasFlag(MatchKind.FamilyNumber) ? true : null,
                        MatchedTemporaryCardNumber = h.Kind.HasFlag(MatchKind.TemporaryCardNumber) ? true : null,
                        MatchedPassportNumber = h.Kind.HasFlag(MatchKind.PassportNumber) ? true : null,
                        MatchedCompanyName = h.Kind.HasFlag(MatchKind.CompanyName) ? true : null,
                        MatchedCompanyRecord = h.Kind.HasFlag(MatchKind.CompanyRecord) ? true : null,
                        MatchReason = Truncate(h.Reason, 400),
                        MatchedDecisionName = Truncate(info?.Name ?? h.DecisionName, 400),
                        MatchedDecisionNumbers = Truncate(info?.Numbers, 1000),
                    });
                }
                await _appDb.SaveChangesAsync(ct);
                _appDb.ChangeTracker.Clear();
                Inserted += fresh.Count;
            }
        }

        private static string Truncate(string s, int max) => s == null ? null : (s.Length <= max ? s : s.Substring(0, max));

        // ------------------------------------------------------------------ contexts

        public static AppDbContext CreateAppDb(IConfiguration configuration)
        {
            var builder = new DbContextOptionsBuilder<AppDbContext>();
            builder.UseSqlServer(configuration.GetConnectionString("CustomerCheckerAppDbConnection"), o => o.CommandTimeout(600).Apply());
            return new AppDbContext(builder.Options);
        }

        public static DataDbContext CreateDataDb(IConfiguration configuration)
        {
            var builder = new DbContextOptionsBuilder<DataDbContext>();
            SKBAppConfiguration.InitializeDbContextOptionsBuilder(configuration, builder, false);
            var db = new DataDbContext(builder.Options);
            db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
            return db;
        }
    }
}
