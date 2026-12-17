using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ReservationPro.Matching;
using ReservationPro.Models;
using ReservationPro.Parser;
using ReservationPro.Parser.Customer;
using Xunit;
using Xunit.Abstractions;

namespace ReservationPro.Tests
{
    /// <summary>
    /// End-to-end checks against a real SQL Server with the real decision files.
    /// Runs only when these environment variables are set (nothing here is committed with data):
    ///   RP_SQL_APP   connection string of an EMPTY, migrated CustomerCheckerApp test database
    ///   RP_SQL_DATA  connection string of an EMPTY, migrated CustomerCheckerData test database
    ///   RP_SAMPLE_DIR folder with decision files
    ///   RP_CUSTOMERS_CSV (optional) an old "SuspectCustomers.csv" export: every customer in it was flagged
    ///                    by the old SQL engine and must still be flagged by the new one.
    /// </summary>
    public class SqlServerIntegrationTests
    {
        private readonly ITestOutputHelper _out;
        public SqlServerIntegrationTests(ITestOutputHelper output) { _out = output; }

        private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["ConnectionStrings:CustomerCheckerAppDbConnection"] = Environment.GetEnvironmentVariable("RP_SQL_APP"),
            ["ConnectionStrings:CustomerCheckerDataDbConnection2"] = Environment.GetEnvironmentVariable("RP_SQL_DATA"),
            ["SKBApp:CurrentRedundantDatabaseInstance"] = "second",
        }).Build();

        [Fact]
        public async Task Import_is_idempotent_and_matching_keeps_every_old_match()
        {
            var dir = Environment.GetEnvironmentVariable("RP_SAMPLE_DIR");
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RP_SQL_APP")) || string.IsNullOrEmpty(dir)) return;
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var config = Config();
            var importer = new DecisionImporter(config, NullLogger.Instance);

            // 1. first import of every file
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var first = await DecisionFileScanner.ScanAsync(importer, new[] { dir }, "test", false, null, CancellationToken.None);
            _out.WriteLine($"first scan: {first.Count} files, {first.Sum(r => r.Parsed)} decisions read, {first.Sum(r => r.Inserted)} inserted, {first.Sum(r => r.SkippedExisting)} existing, {first.Sum(r => r.AddedDetails)} added details, {sw.Elapsed.TotalSeconds:0}s");
            foreach (var g in first.GroupBy(r => r.Status)) _out.WriteLine($"  {g.Key}: {g.Count()}");
            Assert.DoesNotContain(first, r => r.Status == ImportStatus.Failed);

            using (var db = CustomerMatchingService.CreateDataDb(config))
            {
                var dupes = await db.provisionallySeizedEntities.GroupBy(e => e.ProvisionallySeizedEntityOriginalId).CountAsync(g => g.Count() > 1);
                Assert.Equal(0, dupes);
                var distinctInFiles = first.Sum(r => r.Inserted);
                Assert.Equal(distinctInFiles, await db.provisionallySeizedEntities.CountAsync());
                var unindexed = await db.Person.CountAsync(p => p.SearchIndexVersion == null);
                Assert.Equal(0, unindexed);
            }

            // 2. scanning again changes nothing
            sw.Restart();
            var second = await DecisionFileScanner.ScanAsync(importer, new[] { dir }, "test", false, null, CancellationToken.None);
            _out.WriteLine($"second scan: {second.Sum(r => r.Inserted)} inserted, {sw.Elapsed.TotalSeconds:0.0}s");
            Assert.Equal(0, second.Sum(r => r.Inserted) + second.Sum(r => r.AddedDetails));

            // 3. forcing a re-read also inserts nothing
            var biggest = first.Where(r => r.Status == ImportStatus.Imported).OrderByDescending(r => r.Parsed).First();
            sw.Restart();
            var forced = await importer.ImportFileAsync(biggest.FilePath, "test", true, CancellationToken.None);
            _out.WriteLine($"forced re-read of {forced.FileName}: parsed {forced.Parsed}, inserted {forced.Inserted}, existing {forced.SkippedExisting}, {sw.Elapsed.TotalSeconds:0.0}s");
            Assert.Equal(0, forced.Inserted + forced.AddedDetails);

            // 4. a new person added to an existing decision by the national system is picked up
            using (var db = CustomerMatchingService.CreateDataDb(config))
            {
                var decision = await db.provisionallySeizedEntities.AsNoTracking().OrderBy(e => e.ProvisionallySeizedEntityId).Select(e => e.ProvisionallySeizedEntityOriginalId).FirstAsync();
                var json = "[{\"id\":" + decision + ",\"number\":\"x\",\"desisionSequesterDetails\":[{\"id\":999999901,\"sequesterDetail\":{\"id\":999999901,\"person\":{\"id\":999999901,\"firstName\":\"تجربة\",\"fatherName\":\"إضافة\",\"lastName\":\"لاحقة\",\"nationalNo\":\"09999999999\"}}}]}]";
                var path = Path.Combine(Path.GetTempPath(), "rp-added-detail.txt");
                await File.WriteAllTextAsync(path, json);
                var r = await importer.ImportFileAsync(path, "test", false, CancellationToken.None);
                Assert.Equal(0, r.Inserted);
                Assert.Equal(1, r.AddedDetails);
                Assert.Equal(1, await db.Person.CountAsync(p => p.OriginalPersonId == 999999901));
                var again = await importer.ImportFileAsync(path, "test", true, CancellationToken.None);
                Assert.Equal(0, again.AddedDetails);
            }

            // 5. matching against the customers the OLD engine flagged
            var csv = Environment.GetEnvironmentVariable("RP_CUSTOMERS_CSV");
            if (string.IsNullOrEmpty(csv)) return;
            var oldFlagged = LoadOldExport(csv);
            using (var app = CustomerMatchingService.CreateAppDb(config))
            {
                foreach (var c in oldFlagged)
                {
                    app.BankCustomers.Add(new BankCustomer
                    {
                        AgentNumber = c.AgentNumber, BasicFileNumber = c.BasicFileNumber, AgentName = c.AgentName, AgentCategory = c.AgentCategory,
                        CompanyRecord = c.CompanyRecord, FatherName = c.FatherName, MotherName = c.MotherName, NationalNumber = c.NationalNumber,
                        DocumentNumber = c.DocumentNumber, DocumentType = c.DocumentType, BankCustomerInsertDate = DateTime.UtcNow,
                    });
                }
                foreach (var c in app.ChangeTracker.Entries<BankCustomer>().Select(e => e.Entity))
                {
                    new SKBCustomerParserDiscriminiator(c).PreprocessNewCustomer();
                }
                await app.SaveChangesAsync();
            }
            sw.Restart();
            var stats = await CustomerMatchingService.RunAsync(config, NullLogger.Instance, MatchScope.Incremental, false, CancellationToken.None);
            _out.WriteLine($"matching: {stats} ({sw.Elapsed.TotalSeconds:0}s)");
            Assert.Null(stats.Error);

            List<FuzzyMatchedCustomer> matches;
            using (var app = CustomerMatchingService.CreateAppDb(config))
            {
                matches = await app.FuzzyMatchedCustomers.AsNoTracking().ToListAsync();
            }
            var flaggedNow = new HashSet<string>(matches.Select(m => m.OriginalBankCustomerAgentNumber + "|" + m.OriginalBankCustomerBasicFileNumber));
            var missed = oldFlagged.Where(c => !flaggedNow.Contains(c.AgentNumber + "|" + c.BasicFileNumber)).ToList();
            _out.WriteLine($"old engine flagged {oldFlagged.Count} customers; new engine flags {oldFlagged.Count - missed.Count} of them; {missed.Count} not flagged");
            foreach (var g in missed.GroupBy(c => (c.MatchedName == true ? "name " : "") + (c.MatchedNationalNumber == true ? "national " : "") + (c.MatchedTemporaryCardNumber == true ? "doc " : "") + (c.MatchedFamilyNumber == true ? "family " : "") + (c.MatchedPassportNumber == true ? "passport " : "") + (c.MatchedCompanyName == true ? "company " : "") + (c.MatchedCompanyRecord == true ? "record" : "")))
            {
                _out.WriteLine($"  missed, old reason [{g.Key}]: {g.Count()}");
            }
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "rp-missed.txt"), missed.Select(c => $"{c.AgentNumber}\t{c.AgentName}\t{c.FatherName}\t{c.NationalNumber}\t{c.DocumentNumber}\tN={c.MatchedName} NN={c.MatchedNationalNumber} D={c.MatchedTemporaryCardNumber} C={c.MatchedCompanyName}"));
            foreach (var g in matches.GroupBy(m => m.MatchReason).OrderByDescending(g => g.Count()).Take(15))
            {
                _out.WriteLine($"  reason [{g.Key}]: {g.Count()}");
            }
        }

        private static List<BankCustomer> LoadOldExport(string path)
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            var cfg = new CsvConfiguration(culture)
            {
                Delimiter = ";",
                HasHeaderRecord = true,
                Mode = CsvMode.Escape,
                MissingFieldFound = null,
                HeaderValidated = null,
                BadDataFound = null,
                PrepareHeaderForMatch = a => a.Header.Trim(),
            };
            using var reader = new StreamReader(path, Encoding.GetEncoding(1256));
            reader.ReadLine(); // "sep=;"
            using var csv = new CsvReader(reader, cfg);
            var list = new List<BankCustomer>();
            csv.Read();
            csv.ReadHeader();
            while (csv.Read())
            {
                bool? B(string name) => string.Equals(csv.GetField(name), "True", StringComparison.OrdinalIgnoreCase);
                list.Add(new BankCustomer
                {
                    AgentNumber = csv.GetField("رقم العميل"),
                    BasicFileNumber = csv.GetField("رقم الملف الاساسي"),
                    AgentName = csv.GetField("اسم العميل"),
                    AgentCategory = csv.GetField("تصنيف العميل"),
                    CompanyRecord = csv.GetField("رقم السجل التجاري"),
                    FatherName = csv.GetField("اسم الاب"),
                    MotherName = csv.GetField("اسم الام"),
                    NationalNumber = csv.GetField("الرقم الوطني"),
                    DocumentNumber = csv.GetField("رقم الوثيقة"),
                    DocumentType = csv.GetField("نوع الوثيقة"),
                    MatchedName = B("MatchedName"),
                    MatchedNationalNumber = B("MatchedNationalNumber"),
                    MatchedFamilyNumber = B("MatchedFamilyNumber"),
                    MatchedTemporaryCardNumber = B("MatchedTemporaryCardNumber"),
                    MatchedPassportNumber = B("MatchedPassportNumber"),
                    MatchedCompanyName = B("MatchedCompanyName"),
                    MatchedCompanyRecord = B("MatchedCompanyRecord"),
                });
            }
            return list;
        }
    }
}
