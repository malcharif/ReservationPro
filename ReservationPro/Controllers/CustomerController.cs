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
            var started = DateTimeOffset.UtcNow;
            var fileNames = string.Join(", ", customersCSVFiles.Select(f => f.FileName));
            try
            {
                parser.Parse(customersCSVFiles);
            }
            catch (Exception ex)
            {
                ReservationPro.Parser.SyncLogWriter.Write(_configuration, new SyncLog
                {
                    StartedAt = started, FinishedAt = DateTimeOffset.UtcNow, Kind = SyncLogKind.Customers, Source = "upload",
                    Status = SyncLogStatus.Failed, FileName = fileNames, UserName = User?.Identity?.Name, Error = ex.Message,
                }, _logger);
                throw;
            }
            ReservationPro.Parser.SyncLogWriter.Write(_configuration, new SyncLog
            {
                StartedAt = started, FinishedAt = DateTimeOffset.UtcNow, Kind = SyncLogKind.Customers, Source = "upload",
                Status = parser.LastAddedCount + parser.LastUpdatedCount > 0 ? SyncLogStatus.Ok : SyncLogStatus.NothingNew,
                FileName = fileNames, UserName = User?.Identity?.Name,
                CustomersAdded = parser.LastAddedCount, CustomersUpdated = parser.LastUpdatedCount,
                Message = parser.LastRematchCount > 0 ? $"{parser.LastRematchCount} عميل تغيّر اسمه أو أرقامه (إعادة مطابقة)" : null,
            }, _logger);
            TempData["CustomersUploadResult"] = $"تمت إضافة {parser.LastAddedCount} عميل جديد، وتحديث بيانات {parser.LastUpdatedCount} عميل موجود"
                + (parser.LastRematchCount > 0 ? $" (منهم {parser.LastRematchCount} تغيّر اسمه أو أرقامه وستُعاد مطابقته تلقائياً)" : "")
                + ((parser.LastAddedCount + parser.LastRematchCount) > 0 ? ". المطابقة بدأت تلقائياً." : ".");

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

        /// The daily matching file as a real Excel workbook (.xlsx): Arabic shows correctly on any PC,
        /// right-to-left, numbers kept as text (leading zeros), sorted by confidence.
        [HttpGet]
        public IActionResult DownloadSequesteredCustomersExcel()
        {
            var bankCustomers = SKBFuzzyMatcher.FetchMatchResults(appDb, _logger);
            string D(DateTime? d) => d?.ToLocalTime().ToString("yyyy/MM/dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? "";
            string Kinds(BankCustomer c)
            {
                var k = new List<string>();
                if (c.MatchedNationalNumber == true) k.Add("رقم وطني");
                if (c.MatchedFamilyNumber == true) k.Add("رقم عائلي");
                if (c.MatchedTemporaryCardNumber == true) k.Add("وثيقة/بطاقة");
                if (c.MatchedPassportNumber == true) k.Add("جواز سفر");
                if (c.MatchedCompanyRecord == true) k.Add("سجل تجاري");
                if (c.MatchedName == true) k.Add("اسم");
                if (c.MatchedCompanyName == true) k.Add("اسم شركة");
                return string.Join("، ", k);
            }
            var headers = new[]
            {
                "درجة الثقة", "نوع التطابق", "سبب المطابقة", "رقم العميل", "رقم الملف الاساسي", "اسم العميل", "اسم الاب", "اسم الام",
                "الرقم الوطني", "رقم الوثيقة", "نوع الوثيقة", "تصنيف العميل", "رقم السجل التجاري", "الاسم في القرار", "أرقام القرارات (نوعها)",
                "تاريخ المطابقة", "تاريخ إدخال العميل",
            };
            var widths = new double[] { 11, 16, 40, 12, 14, 34, 16, 16, 16, 16, 14, 14, 16, 30, 60, 18, 18 };
            var rows = bankCustomers.Select(c => (IReadOnlyList<string>)new[]
            {
                c.MatchScore?.ToString() ?? "", Kinds(c), c.MatchReason, c.AgentNumber, c.BasicFileNumber, c.AgentName, c.FatherName, c.MotherName,
                c.NationalNumber, c.DocumentNumber, c.DocumentType, c.AgentCategory, c.CompanyRecord, c.MatchedDecisionName, c.MatchedDecisionNumbers,
                D(c.MatchingDateTime), D(c.BankCustomerInsertDate),
            });
            var stream = new MemoryStream();
            ReservationPro.Export.SimpleXlsxWriter.Write(stream, "المطابقة", headers, rows, widths);
            stream.Position = 0;
            var fileName = "SuspectCustomers_" + DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ".xlsx";
            return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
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
