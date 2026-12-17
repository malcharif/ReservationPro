using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReservationPro.Controllers;
using ReservationPro.Models;
using CsvHelper;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using System.Linq;
using System.IO;
using System.Text;
using CsvHelper.Configuration;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Serialization.Formatters.Binary;
using ReservationPro.Configuration;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;

namespace ReservationPro.Parser.Customer
{
    public class SKBCustomerParser
    {
        private readonly ILogger<CustomerController> _logger;
        private readonly AppDbContext appDb;
        private readonly DataDbContext dataDb;
        private readonly IConfiguration _configuration;

        /// https://joshclose.github.io/CsvHelper/api/CsvHelper.Configuration/Configuration
        private readonly CsvConfiguration csvConfig;
        const int bufferSizeBytes = 2 * 1024;
        static public int fuzzyMatchThreshold = 90;
        const string shortDateTimeFormat = "dd/MM/yyyy";
        public const string longDateTimeFormat = "yyyy/MM/dd H:mm:ss zzz";

        public SKBCustomerParser(ILogger<CustomerController> logger, AppDbContext appDb, DataDbContext dataDb, IConfiguration configuration)
        {
            this._logger = logger;
            this.appDb = appDb;
            this.dataDb = dataDb;
            this._configuration = configuration;
            this.csvConfig = CreateCsvConfig();
        }

        private CsvConfiguration CreateCsvConfig()
        {
            // CSV Reader -- Clone Current CultureInfo
            var cultureInfo = System.Globalization.CultureInfo.CurrentCulture.Clone() as CultureInfo;
            cultureInfo.DateTimeFormat.ShortDatePattern = shortDateTimeFormat;
            _logger.LogInformation("Current culture is:");
            _logger.LogInformation(cultureInfo.ToString());

            // NOTES:
            // - As of now" use OPTION B.1
            // - OPTION A: CSVHelper (<=19.0.0)
            // - Using the latest version of CSVHelper (>19.0.0)
            //  - OPTION B.1 Normal setters (C# 8.0 and below)
            //  - OPTION B.2: Init-Only Setters can only be used in C# 9.0 and above
            //      - Init-Only Setter: https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-9.0/init
            //      - Versions: https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/configure-language-version#defaults

            // OPTION A
            ///*
            var csvConfig = new CsvConfiguration(cultureInfo)
            {
                //csvConfig.BadDataFound = (ReadingContext context) => _logger.LogError(context.ToString());
                BufferSize = bufferSizeBytes,
                Delimiter = ";",
                Encoding = Encoding.GetEncoding(1256), // used for counting bytes only, disabled by default since it's slow
                HasHeaderRecord = true,
                NewLine = "\r\n",//NewLine.CRLF;  // "\r\n" NewLine.CRLF (Windows) as opposed to "\n" NewLine.LF (Linux/MacOS)
                Mode = CsvMode.Escape, // escape text, reason this was used is to escape double quotes found in some AgentName field values
                SanitizeForInjection = true // https://github.com/JoshClose/CsvHelper/issues/1586
            };
            //*/

            // OPTION B.1
            // C# 8.0 and below (.NET Core 3.x)
            // https://github.com/JoshClose/CsvHelper/blob/master/src/CsvHelper/Configuration/CsvConfiguration.cs
            /*
            var csvConfig = new CsvConfiguration(
                cultureInfo, // cultureInfo, keep this argument without a name, only other arguments are named
                allowComments: null,
                badDataFound: null,
                bufferSize: bufferSizeBytes,
                cacheFields: null,
                comment: null,
                countBytes: null,
                delimiter: ";",
                detectColumnCountChanges: null,
                dynamicPropertySort: null,
                encoding: Encoding.GetEncoding(1256),// encoding // used for counting bytes only, disabled by default since it's slow
                escape: null,
                getConstructor: null,
                getDynamicPropertyName: null,
                hasHeaderRecord: true,
                headerValidated: null,
                ignoreBlankLines: null,
                ignoreReferences: null,
                includePrivateMembers: null,
                injectionCharacters: null,
                injectionEscapeCharacter: null,
                leaveOpen: null,
                lineBreakInQuotedFieldIsBadData: null,
                memberTypes: null,
                missingFieldFound: null,
                mode: CsvMode.Escape, // escape text, reason this was used is to escape double quotes found in some AgentName field values
                newLine: "\r\n", // "\r\n" NewLine.CRLF (Windows) as opposed to "\n" NewLine.LF (Linux/MacOS)
                prepareHeaderForMatch: null,
                processFieldBufferSize: null,
                quote: null,
                readingExceptionOccurred: null,
                referenceHeaderPrefix: null,
                sanitizeForInjection: true, // https://github.com/JoshClose/CsvHelper/issues/1586
                shouldQuote: null,
                shouldSkipRecord: null,
                shouldUseConstructorParameters: null,
                trimOptions: null,
                useNewObjectForNullReferenceMembers: null,
                whiteSpaceChars: null
            );
            */

            // OPTION B.2
            // C# 9.0 (.NET 5.x)
            /*
            var csvConfig = new CsvConfiguration(cultureInfo)
            {
                BadDataFound = (CsvContext context) => _logger.LogError(context.ToString()),
                BufferSize = bufferSizeBytes,
                Delimiter = ";",
                Encoding = Encoding.GetEncoding(1256), // used for counting bytes only, disabled by default since it's slow
                HasHeaderRecord = true,
                NewLine = "\r\n", // "\r\n" NewLine.CRLF (Windows) as opposed to "\n" NewLine.LF (Linux/MacOS)
                Mode = CsvMode.Escape, // escape text, reason this was used is to escape double quotes found in some AgentName field values
                SanitizeForInjection = true, // https://github.com/JoshClose/CsvHelper/issues/1586
            };
            */

            return csvConfig;
        }

        public string WriteToFile(List<BankCustomer> bankCustomers)
        {
            // Create ouput folder if non-existing
            if (!Directory.Exists(SKBConfiguration.CsvWritingOutputDirectory))
            {
                Directory.CreateDirectory(SKBConfiguration.CsvWritingOutputDirectory);
            }

            // File info
            var fileName = DateTime.Now.Ticks + "_bankcustomers_" + ".csv";
            var filePath = Path.Combine(SKBConfiguration.CsvWritingOutputDirectory, fileName);

            // CSV Writer -- Clone Invariant CultureInfo
            var invariantCulture = System.Globalization.CultureInfo.InvariantCulture.Clone() as CultureInfo;
            invariantCulture.DateTimeFormat.ShortDatePattern = shortDateTimeFormat;
            using (var writer = new StreamWriter(filePath, false, Encoding.GetEncoding(1256)))
            using (var csv = new CsvWriter(writer, csvConfig))
            {
                // specify DateTime format for writing
                csv.Context.TypeConverterOptionsCache.GetOptions<DateTime>().Formats = new string[] { longDateTimeFormat };

                // ExcelHeader https://superuser.com/a/420025
                writer.Write("sep=;");
                
                // advanced to the next line https://github.com/JoshClose/CsvHelper/blob/3b14b70fd1e9ce742375fbb116799b19fd0e7ccd/src/CsvHelper/CsvWriter.cs#L550
                csv.NextRecord();
                
                // write BankCustomers records
                csv.WriteRecords(bankCustomers);
            }

            return filePath;
        }

        public int Parse(List<IFormFile> customersCSVFiles)
        {
            _logger.LogInformation("- - - - - STARTED PROCESSING BANK CUSTOMERS (PARSING FROM ALL CSV FILES + INSERTING/SAVING INTO APP_DB) - - - - -");
            var watch = System.Diagnostics.Stopwatch.StartNew();

            var customersAddedCount = 0;

            // PERFORMANCE: one query for all existing customer keys instead of one query per CSV row
            existingKeys = new HashSet<string>(
                appDb.BankCustomers.AsNoTracking().Select(c => new { c.AgentNumber, c.BasicFileNumber }).AsEnumerable()
                    .Select(c => CustomerKey(c.AgentNumber, c.BasicFileNumber)),
                StringComparer.Ordinal);

            // iterate over csv files
            foreach (var csvFile in customersCSVFiles)
            {
                using var stream = csvFile.OpenReadStream();
                using var streamReader = new StreamReader(stream, Encoding.GetEncoding(1256), false, bufferSizeBytes);
                using var csvReader = new CsvReader(streamReader, csvConfig);

                // iterate over customer records within a csv file
                var customerRecords = csvReader.GetRecords<BankCustomer>();
                foreach (var customer in customerRecords)
                {
                    customer.BankCustomerInsertDate = DateTime.UtcNow;
                    var wasCustomerAdded = AddNewCustomer(customer);
                    if (wasCustomerAdded)
                    {
                        customersAddedCount++;
                    }
                }

                // save to DB
                appDb.SaveChanges();
            }

            watch.Stop();
            var elapsedMs = watch.ElapsedMilliseconds;
            _logger.LogInformation("- - - - - ENDED PROCESSING BANK CUSTOMERS (PARSING FROM ALL CSV FILES + INSERTING/SAVING INTO APP_DB) - - - - -");
            _logger.LogInformation($"- - - - - FINISHED IN {elapsedMs} Milliseconds ({elapsedMs / 1000} Seconds) ({elapsedMs / 1000 / 60} Minutes) - - - - -");

            // Perform FuzzyMatch since we added new bank customers
            if (customersAddedCount > 0)
            {
                var isMatchingTriggerdByDecisions = false;
                Task.Run(async () => await SKBFuzzyMatcher.PerformMatch(_configuration, _logger, isMatchingTriggerdByDecisions));
            }

            return customersAddedCount;
        }

        private HashSet<string> existingKeys;

        private static string CustomerKey(string agentNumber, string basicFileNumber) => (agentNumber ?? "").Trim() + "\u001F" + (basicFileNumber ?? "").Trim();

        private bool AddNewCustomer(BankCustomer customer)
        {
            // Customers Already Exists (also catches duplicates inside the same upload)
            if (!existingKeys.Add(CustomerKey(customer.AgentNumber, customer.BasicFileNumber)))
            {
                return false;
            }

            // Populate BankCustomer stored computed properties
            var discriminiator = new SKBCustomerParserDiscriminiator(customer);
            customer = discriminiator.PreprocessNewCustomer();

            // Insert into DB
            appDb.BankCustomers.Add(customer);
            return true;
        }
    }

    public class SKBCustomerParserDiscriminiator
    {
        private readonly BankCustomer customer;

        // constants
        private const string k_Company = "شركة";
        private const string k_FamilyBook = "دفتر عائلة";
        private const string k_Passport = "جواز سفر";

        public SKBCustomerParserDiscriminiator(BankCustomer customer)
        {
            this.customer = customer;
        }

        public BankCustomer PreprocessNewCustomer()
        {
            CheckCompanyInformation();
            CheckDocumentNumber();
            return customer;
        }

        /// <summary>
        /// Determines if agent is "company" type, and assigns CompanyName accordingly
        /// </summary>
        private BankCustomer CheckCompanyInformation()
        {
            var isCompany = (customer.AgentName ?? "").Contains(k_Company) || (customer.AgentCategory ?? "").Contains(k_Company)
                || (customer.AgentName ?? "").Contains("شركه") || (customer.AgentName ?? "").Contains("مؤسسة") || (customer.AgentCategory ?? "").Contains("مؤسسة");

            if (isCompany)
            {
                customer.CompanyName = customer.AgentName;
            }

            return customer;
        }

        /// <summary>
        /// Acts upon the agent's DocumentNumber and assigns a relevant property if necessary (FamilyNumber, PassportNumber, TemporaryCardNumber)
        /// </summary>
        private BankCustomer CheckDocumentNumber()
        {
            // short circuit -- DocumentNumber
            if (String.IsNullOrWhiteSpace(customer.DocumentNumber)) return customer;

            // FamilyCard holder
            if ((customer.DocumentType ?? "").Contains(k_FamilyBook))
            {
                customer.FamilyNumber = customer.DocumentNumber;
                return customer;
            }

            // Passport holder
            if ((customer.DocumentType ?? "").Contains(k_Passport))
            {
                customer.PassportNumber = customer.DocumentNumber;
                return customer;
            }

            // TemporaryCardNumber holder
            customer.TemporaryCardNumber = customer.DocumentNumber;

            return customer;
        }
    } // class
} // namespace
