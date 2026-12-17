using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using ReservationPro.Models;
using System.Text.Json.Serialization;
using ReservationPro.Parser;
using ReservationPro.Converters;
using Microsoft.AspNetCore.Identity;
using X.PagedList;
using ReservationPro.ViewModels;
using Microsoft.AspNetCore.Authorization;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using ReservationPro.Parser.Customer;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace ReservationPro.Controllers
{
    [Authorize(Roles = "admin,customer_manager")]
    public class CustomerController : Controller
    {
        private readonly ILogger<CustomerController> _logger;
        private readonly IConfiguration _configuration;
        private readonly AppDbContext appDb;
        private readonly DataDbContext dataDb;
        private readonly RoleManager<ApplicationRole> roleManager;
        private readonly UserManager<ApplicationUser> userManager;
        public CustomerController(ILogger<CustomerController> logger, AppDbContext appDb, DataDbContext dataDb, IConfiguration configuration, RoleManager<ApplicationRole> roleManager, UserManager<ApplicationUser> userManager)
        {
            _logger = logger;
            _configuration = configuration;
            this.appDb = appDb;
            this.dataDb = dataDb;
            this.userManager = userManager;
            this.roleManager = roleManager;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return RedirectToAction(nameof(AddNewCustomers));
        }

        [HttpGet]
        public IActionResult AddNewCustomers()
        {
            // Get View MetaData
            var bankCustomersTotalCount = appDb.BankCustomers.Count();
            ViewData["bankCustomersTotalCount"] = bankCustomersTotalCount;
            var lastlyEnteredBankCustomer = appDb.BankCustomers.OrderByDescending(c => c.BankCustomerId).FirstOrDefault();
            ViewData["lastEntryBankCustomerInsertDateTime"] = lastlyEnteredBankCustomer?.BankCustomerInsertDate?.ToLocalTime().ToString(SKBCustomerParser.longDateTimeFormat) ?? "N/A";
            ViewData["lastEntryBankCustomerAgentNumber"] = lastlyEnteredBankCustomer?.AgentNumber ?? "N/A";
            ViewData["lastEntryBankCustomerBasicFileNumber"] = lastlyEnteredBankCustomer?.BasicFileNumber ?? "N/A";

            return View();
        }

        [HttpPost]
        [RequestSizeLimit(512L * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 512L * 1024 * 1024)]
        public IActionResult AddNewCustomers(List<IFormFile> customersCSVFiles)
        {
            customersCSVFiles = (customersCSVFiles ?? new List<IFormFile>())
                .Where(f => f != null && f.Length > 0 && (System.IO.Path.GetExtension(f.FileName ?? "").Equals(".csv", StringComparison.OrdinalIgnoreCase) || System.IO.Path.GetExtension(f.FileName ?? "").Equals(".txt", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (customersCSVFiles.Count == 0)
            {
                return RedirectToAction(nameof(AddNewCustomers));
            }
            // Parser
            var parser = new SKBCustomerParser(_logger, appDb, dataDb, _configuration);
            var customersAddedCount = parser.Parse(customersCSVFiles);
            // TODO customersAddedCount to view and show green/red result status

            // redirect to get request
            return RedirectToAction(nameof(AddNewCustomers));
        }

        [HttpGet]
        public IActionResult PreviewSequesteredCustomers()
        {
            // FuzzyMatchedCustomer
            var fuzzyMatchedCustomersCount = appDb.FuzzyMatchedCustomers.GroupBy(fmc => new { fmc.OriginalBankCustomerAgentNumber, fmc.OriginalBankCustomerBasicFileNumber }).Count();
            ViewData["fuzzyMatchedCustomersCount"] = fuzzyMatchedCustomersCount;
            var lastlyEnteredFuzzyMatchedCustomer = appDb.FuzzyMatchedCustomers.OrderByDescending(c => c.MatchingDateTime).ThenByDescending(c => c.Id).FirstOrDefault();
            ViewData["lastEntryFuzzyMatchedCustomerMatchingDateTime"] = lastlyEnteredFuzzyMatchedCustomer?.MatchingDateTime?.ToLocalTime().ToString(SKBCustomerParser.longDateTimeFormat) ?? "N/A";
            var lastFuzzyMatchingOperationDateTime = appDb.FuzzyMatchingLogs.Where(e => e.MatchingEndDate != null).OrderByDescending(e => e.MatchingEndDate).FirstOrDefault();
            ViewData["lastFuzzyMatchingOperationDateTime"] = lastFuzzyMatchingOperationDateTime?.MatchingEndDate?.ToLocalTime().ToString(SKBCustomerParser.longDateTimeFormat) ?? "N/A";

            // BankCustomer
            var bankCustomersTotalCount = appDb.BankCustomers.Count();
            ViewData["bankCustomersTotalCount"] = bankCustomersTotalCount;
            var lastlyEnteredBankCustomer = appDb.BankCustomers.OrderByDescending(c => c.BankCustomerId).FirstOrDefault();
            ViewData["lastEntryBankCustomerInsertDateTime"] = lastlyEnteredBankCustomer?.BankCustomerInsertDate?.ToLocalTime().ToString(SKBCustomerParser.longDateTimeFormat) ?? "N/A";

            // Decision/ProvisionallySeizedEntity
            var decisionsTotalCount = dataDb.provisionallySeizedEntities.Count();
            ViewData["decisionsTotalCount"] = decisionsTotalCount;
            var lastlyEnteredDecision = dataDb.SequesterFileLogs.Where(e => e.FinishedParsingDate != null).OrderByDescending(e => e.FinishedParsingDate).FirstOrDefault();
            ViewData["lastEntryDecisionInsertDateTime"] = lastlyEnteredDecision?.FinishedParsingDate?.ToLocalTime().ToString(SKBCustomerParser.longDateTimeFormat) ?? "N/A";

            return View();
        }

        [HttpGet]
        public IActionResult DownloadSequesteredCustomers()
        {
            // prepare file
            var parser = new SKBCustomerParser(_logger, appDb, dataDb, _configuration);
            var bankCustomers = SKBFuzzyMatcher.FetchMatchResults(appDb, _logger);//appDb.BankCustomers.Take(5).ToList();
            var csvFilePath = parser.WriteToFile(bankCustomers);

            // DISK: the export is regenerated on every request; delete it once streamed
            Stream stream = new FileStream(csvFilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, FileOptions.DeleteOnClose);

            if (stream == null)
            {
                return NotFound(); // returns a NotFoundResult with Status404NotFound response.
            }

            var fileType = "text/csv";
            var fileName = "SuspectCustomers.csv";
            return File(stream, fileType, fileName); // returns a FileStreamResult
        }
    }
}
