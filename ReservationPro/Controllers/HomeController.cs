using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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

namespace ReservationPro.Controllers
{
    // Search pages are open to branch staff without a login (see the
    // PublicSearch policy in Startup); changing data still needs a login.
    [Authorize(Policy = "PublicSearch")]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly AppDbContext appDb;
        private readonly DataDbContext dataDb;
        //private readonly RoleManager<ApplicationRole> roleManager;*
        //private readonly UserManager<ApplicationUser> userManager;*
        public HomeController(ILogger<HomeController> logger, AppDbContext appDb, DataDbContext dataDb
            /*,RoleManager<ApplicationRole> roleManager, UserManager<ApplicationUser> userManager*/)
        {
            _logger = logger;
            this.appDb = appDb;
            this.dataDb = dataDb;
            //this.userManager = userManager;*
            //this.roleManager = roleManager;*
        }
        [HttpGet]
        public IActionResult Index()
        {
            return RedirectToAction(nameof(GeneralPage));
        }

        [HttpGet]
        public IActionResult GeneralPage()
        {
            return View();
        }

        [HttpPost]
        public IActionResult GeneralPage1(int MoneyTypeID)
        {
            switch (MoneyTypeID)
            {
                // SearchDecision
                case 1:
                    return RedirectToAction(nameof(SearchDecision));
                // SearchPerson
                case 2:
                    //return RedirectToAction(nameof(SearchPerson),"Home",);
                    return RedirectToAction(nameof(SearchPerson), new
                    {
                        FirstName = "",
                        FatherName = "",
                        LastName = "",
                        MotherName = "",
                        nationalNo = "",
                        identityNo = ""
                    });
                // SearchLegalPerson
                case 3:
                    return RedirectToAction(nameof(SearchLegalPerson), new
                    {
                        name = "",
                        companyRecord = "",
                        CompanyTypeAR = "",
                        CompanyTypeEN = "",
                        CompanyOwnerFN = "",
                        CompanyOwnerLN = ""
                    });
                // SearchMoney
                case 4:
                    return RedirectToAction(nameof(SearchMoney));
                default:
                    break;
            }

            return View();
        }

        [AllowAnonymous]
        public IActionResult Privacy()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
        [HttpGet]
        public IActionResult SearchPerson(string FirstName, string FatherName, string LastName, string MotherName, string nationalNo,
            string identityNo, string q, string NationalNumber, string IdentityNumber, int page = 1, int Count = 200)
        {
            // Dec 2026: spelling-insensitive search on normalized columns ("احم" finds "أحمد"),
            // a single "full name" box (q), working national/identity number fields
            // (the form posted NationalNumber/IdentityNumber but the action read nationalNo/identityNo),
            // relevance ordering and correct page count.
            nationalNo = Search.SearchQueries.HasText(nationalNo) ? nationalNo : NationalNumber;
            identityNo = Search.SearchQueries.HasText(identityNo) ? identityNo : IdentityNumber;
            page = Math.Max(1, page);
            Count = Math.Clamp(Count, 10, 500);

            var doSearchFilterExist = false;
            var SearchedPerson = dataDb.Person.AsNoTracking().AsQueryable();
            if (Search.SearchQueries.HasText(q))
            {
                doSearchFilterExist = true;
                SearchedPerson = Search.SearchQueries.FilterFullName(SearchedPerson, q);
            }
            if (Search.SearchQueries.HasText(FirstName))
            {
                doSearchFilterExist = true;
                SearchedPerson = Search.SearchQueries.FilterFirstName(SearchedPerson, FirstName);
            }
            if (Search.SearchQueries.HasText(FatherName))
            {
                doSearchFilterExist = true;
                SearchedPerson = Search.SearchQueries.FilterFatherName(SearchedPerson, FatherName);
            }
            if (Search.SearchQueries.HasText(LastName))
            {
                doSearchFilterExist = true;
                SearchedPerson = Search.SearchQueries.FilterLastName(SearchedPerson, LastName);
            }
            if (Search.SearchQueries.HasText(MotherName))
            {
                doSearchFilterExist = true;
                SearchedPerson = Search.SearchQueries.FilterMotherName(SearchedPerson, MotherName);
            }
            if (Search.SearchQueries.HasText(nationalNo))
            {
                doSearchFilterExist = true;
                SearchedPerson = Search.SearchQueries.FilterNationalNumber(SearchedPerson, nationalNo);
            }
            if (Search.SearchQueries.HasText(identityNo))
            {
                doSearchFilterExist = true;
                SearchedPerson = Search.SearchQueries.FilterIdentityNumber(SearchedPerson, identityNo);
            }

            var rankText = Search.SearchQueries.HasText(q) ? q : string.Join(" ", new[] { FirstName, FatherName, LastName }.Where(Search.SearchQueries.HasText));
            // one row per person: the national system repeats the same person (same original id) in every decision
            var representativeIds = SearchedPerson.GroupBy(p => p.OriginalPersonId ?? -p.PersonId).Select(g => g.Min(x => x.PersonId));
            var distinctPersons = dataDb.Person.AsNoTracking().Where(p => representativeIds.Contains(p.PersonId));
            var total = doSearchFilterExist ? distinctPersons.Count() : 0;

            ViewData["Count"] = Count;
            ViewData["MaxPages"] = Search.SearchQueries.PageCount(total, Count);
            ViewData["TotalCount"] = total;
            ViewData["CurrentPage"] = page;
            ViewData["q"] = q ?? "";
            ViewData["FirstName"] = FirstName ?? "";
            ViewData["FatherName"] = FatherName ?? "";
            ViewData["LastName"] = LastName ?? "";
            ViewData["MotherName"] = MotherName ?? "";
            ViewData["nationalNo"] = nationalNo ?? "";
            ViewData["identityNo"] = identityNo ?? "";

            if (!doSearchFilterExist)
            {
                return View(new List<Person>());
            }
            var result = Search.SearchQueries.RankByName(distinctPersons, rankText)
                .Skip((page - 1) * Count).Take(Count)
                .Include(p => p.Nationality)
                .ToList();
            var originalIds = result.Where(p => p.OriginalPersonId.HasValue).Select(p => p.OriginalPersonId.Value).Distinct().ToList();
            var decisionCounts = dataDb.Person.AsNoTracking()
                .Where(p => p.OriginalPersonId != null && originalIds.Contains(p.OriginalPersonId.Value))
                .GroupBy(p => p.OriginalPersonId.Value).Select(g => new { g.Key, N = g.Count() })
                .ToDictionary(x => x.Key, x => x.N);
            ViewData["DecisionCounts"] = result.ToDictionary(p => p.PersonId ?? 0,
                p => p.OriginalPersonId.HasValue && decisionCounts.TryGetValue(p.OriginalPersonId.Value, out var n) ? n : 1);
            return View(result);
        }


        [HttpGet]
        public IActionResult PersonDetails(int ID)
        {
            PersonDetailsViewModel model = new PersonDetailsViewModel();

            var p = dataDb.Person.SingleOrDefault(x => x.PersonId == ID);
            if (p == null)
            {
                return NotFound();
            }
            model.Person = p;
            model.PersonDetailsDecisionElements = new List<PersonDetailsDecisionElement>();

            // TODO refactor this by storing FOREIGN KEYS of all fields in the models when parsing them (wihtout necessarily using them wiht EF Core for relations)
            // all decisions of this person: same person id from the national system, same national number
            // (compared normalized: "01030090963" = "1030090963"), or, without a national number, same full name + mother
            var originalId = p.OriginalPersonId;
            var nationalKey = Search.ArabicNormalizer.NormalizeIdentifier(p.NationalNumber);
            var hasNational = ReservationPro.Matching.NameMatcher.IsMatchableIdentifier(nationalKey, 5);
            var rawNational = p.NationalNumber;
            IQueryable<DesisionSequesterDetailsElement> allSequesterDetailsQueryable;
            if (hasNational)
            {
                allSequesterDetailsQueryable = dataDb.DesisionSequesterDetailsElements.Where(x =>
                    (originalId != null && x.RequesterDetail.Person.OriginalPersonId == originalId)
                    || x.RequesterDetail.Person.SearchNationalNumber == nationalKey
                    || x.RequesterDetail.Person.NationalNumber == rawNational);
            }
            else
            {
                allSequesterDetailsQueryable = dataDb.DesisionSequesterDetailsElements.Where(x =>
                    (originalId != null && x.RequesterDetail.Person.OriginalPersonId == originalId)
                    || (x.RequesterDetail.Person.FirstName == p.FirstName && x.RequesterDetail.Person.LastName == p.LastName
                        && x.RequesterDetail.Person.FatherName == p.FatherName && x.RequesterDetail.Person.MotherName == p.MotherName));
            }

            var allSequesterDetails = allSequesterDetailsQueryable.ToList();
            var allProvisionallySeizedEntitiesIDs = allSequesterDetails.Select(x => x.ProvisionallySeizedEntityId);
            List<ProvisionallySeizedEntity> allProvisionallySeizedEntities = dataDb.provisionallySeizedEntities.Where(x => allProvisionallySeizedEntitiesIDs.Contains(x.ProvisionallySeizedEntityId)).ToList();
            var executedOriginalIds = allProvisionallySeizedEntities.Select(e => e.ProvisionallySeizedEntityOriginalId).Distinct().ToList();
            var executedDecisionsLookup = appDb.ExecutedDecisions.Where(d => executedOriginalIds.Contains(d.ProvisionallySeizedEntityOriginalId)).ToList()
                .GroupBy(d => d.ProvisionallySeizedEntityOriginalId).ToDictionary(g => g.Key ?? -1, g => g.First());
            foreach (var sequesterDetail in allSequesterDetails)
            {
                var provisionallySeizedEntity = allProvisionallySeizedEntities.Find(x => x.ProvisionallySeizedEntityId == sequesterDetail.ProvisionallySeizedEntityId);
               
                if (provisionallySeizedEntity == null) continue;
                executedDecisionsLookup.TryGetValue(provisionallySeizedEntity.ProvisionallySeizedEntityOriginalId ?? -1, out var executedDecision);
                var decisionViewModel = new DecisionViewModel()
                {
                    ProvisionallySeizedEntity = provisionallySeizedEntity,
                    ExecutedDecision = executedDecision,
                };
                var personDetailsDecisionElement = new PersonDetailsDecisionElement
                {
                    DesisionSequesterDetailsElement = sequesterDetail,
                    DecisionViewModel = decisionViewModel,
                };
                model.PersonDetailsDecisionElements.Add(personDetailsDecisionElement);
            }

            // Order decisions from newest to oldest
            model.PersonDetailsDecisionElements = model.PersonDetailsDecisionElements.OrderByDescending(x => x.DecisionViewModel.ProvisionallySeizedEntity.InsertDate).ToList();
            
            return View("PersonDetails", model);
        }

        [HttpGet]
        public IActionResult SearchLegalPerson(string name, string companyRecord, string CompanyTypeAR, string CompanyTypeEN,
            DateTime? StartDate, DateTime? EndDate, string CompanyOwnerFN, string CompanyOwnerLN,
          int page = 1, int Count = 200)

        {
            page = Math.Max(1, page);
            Count = Math.Clamp(Count, 10, 500);
            //    var SearchedLegalPerson = db.RequesterDetail.AsQueryable();//?
            //    if (name != string.Empty)
            //        SearchedLegalPerson = db.RequesterDetail.Where(x => x.PersonLegalPerson.LegalPerson.Name.Contains(name));
            //    if (companyRecord != string.Empty)
            //        SearchedLegalPerson = db.RequesterDetail.Where(x => x.PersonLegalPerson.LegalPerson.CompanyRecord == companyRecord);
            //    if (CompanyTypeAR != string.Empty)
            //        SearchedLegalPerson = db.RequesterDetail.Where(x => x.PersonLegalPerson.LegalPerson.CompanyType.ArabicName.Contains(CompanyTypeAR));
            //    if (CompanyTypeEN != string.Empty)
            //        SearchedLegalPerson = db.RequesterDetail.Where(x => x.PersonLegalPerson.LegalPerson.CompanyType.EnglishName.Contains(CompanyTypeEN));
            //    if (CompanyOwnerFN != string.Empty)
            //        SearchedLegalPerson = db.RequesterDetail.Where(x => x.PersonLegalPerson.Person.FirstName.Contains(CompanyOwnerFN));//?
            //    if (CompanyOwnerLN != string.Empty)
            //        SearchedLegalPerson = db.RequesterDetail.Where(x => x.PersonLegalPerson.Person.LastName.Contains(CompanyOwnerLN));//?

            var doSearchFilterExist = false;

            var SearchedLegalPerson = dataDb.RequesterDetail.AsQueryable();
            if (!String.IsNullOrWhiteSpace(name))
            {
                doSearchFilterExist = true;
                SearchedLegalPerson = Search.SearchQueries.FilterCompanyName(SearchedLegalPerson, name);
            }

            if (!String.IsNullOrWhiteSpace(companyRecord))
            {
                doSearchFilterExist = true;
                SearchedLegalPerson = SearchedLegalPerson.Where(x => x.PersonLegalPerson.LegalPerson.CompanyRecord == companyRecord);
            }
            if (!String.IsNullOrWhiteSpace(CompanyTypeAR))
            {
                doSearchFilterExist = true;
                SearchedLegalPerson = SearchedLegalPerson.Where(x => x.PersonLegalPerson.LegalPerson.CompanyType.ArabicName.Contains(CompanyTypeAR));
            }
            if (!String.IsNullOrWhiteSpace(CompanyTypeEN))
            {
                doSearchFilterExist = true;
                SearchedLegalPerson = SearchedLegalPerson.Where(x => x.PersonLegalPerson.LegalPerson.CompanyType.EnglishName.Contains(CompanyTypeEN));
            }
            if (!String.IsNullOrWhiteSpace(CompanyOwnerFN))
            {
                doSearchFilterExist = true;
                SearchedLegalPerson = SearchedLegalPerson.Where(x => x.PersonLegalPerson.Person.FirstName.Contains(CompanyOwnerFN));
            }
            if (!String.IsNullOrWhiteSpace(CompanyOwnerLN))
            {
                doSearchFilterExist = true;
                SearchedLegalPerson = SearchedLegalPerson.Where(x => x.PersonLegalPerson.Person.LastName.Contains(CompanyOwnerLN));
            }
            ViewData["Count"] = Count;
            ViewData["MaxPages"] = Search.SearchQueries.PageCount(doSearchFilterExist ? SearchedLegalPerson.Count() : 0, Count);
            ViewData["CurrentPage"] = page;
            ViewData["name"] = name ?? "";
            ViewData["companyRecord"] = companyRecord ?? "";
            ViewData["CompanyTypeAR"] = CompanyTypeAR ?? "";
            ViewData["CompanyTypeEN"] = CompanyTypeEN ?? "";
            ViewData["CompanyOwnerFN"] = CompanyOwnerFN ?? "";
            ViewData["CompanyOwnerLN"] = CompanyOwnerLN ?? "";

            var pagedList = SearchedLegalPerson.ToPagedList(page, Count);
            var result = pagedList.ToList();

            return View(doSearchFilterExist ? result : new List<RequesterDetail>());
        }

        [HttpGet]
        public IActionResult LegalPersonDetails(int personLegalPersonId)
        {
            PersonLegalPersonDetailsViewModel model = new PersonLegalPersonDetailsViewModel();

            var plp = dataDb.PersonLegalPersons.SingleOrDefault(x => x.PersonLegalPersonId == personLegalPersonId);
            if (plp == null)
            {
                return NotFound();
            }
            model.PersonLegalPerson = plp;
            model.PersonLegalPersonDetailsDecisionElements = new List<PersonLegalPersonDetailsDecisionElement>();

            // TODO refactor this by storing FOREIGN KEYS of all fields in the models when parsing them (wihtout necessarily using them wiht EF Core for relations)
            IQueryable<DesisionSequesterDetailsElement> allSequesterDetailsQueryable = null;
            if (String.IsNullOrWhiteSpace(plp?.LegalPerson?.CompanyRecord) || plp?.LegalPerson?.CompanyRecord == "0" || plp?.LegalPerson?.CompanyRecord == "لا يوجد")
            {
                // does NOT have CompanyRecord -- use for comparison: ONLY Company Name
                allSequesterDetailsQueryable = dataDb.DesisionSequesterDetailsElements.Where(x => x.RequesterDetail.PersonLegalPerson.LegalPerson.Name == plp.LegalPerson.Name);
            }
            else
            {
                // has CompanyRecord
                // use for comparison: COMPANY RECORD + COMPANY NAME
                allSequesterDetailsQueryable = dataDb.DesisionSequesterDetailsElements.Where(x => (x.RequesterDetail.PersonLegalPerson.LegalPerson.CompanyRecord == plp.LegalPerson.CompanyRecord) || (x.RequesterDetail.PersonLegalPerson.LegalPerson.Name == plp.LegalPerson.Name));
            }

            // Populate decisions
            var allSequesterDetails = allSequesterDetailsQueryable.ToList();
            var allProvisionallySeizedEntitiesIDs = allSequesterDetails.Select(x => x.ProvisionallySeizedEntityId);
            List<ProvisionallySeizedEntity> allProvisionallySeizedEntities = dataDb.provisionallySeizedEntities.Where(x => allProvisionallySeizedEntitiesIDs.Contains(x.ProvisionallySeizedEntityId)).ToList();
            var executedOriginalIds = allProvisionallySeizedEntities.Select(e => e.ProvisionallySeizedEntityOriginalId).Distinct().ToList();
            var executedDecisionsLookup = appDb.ExecutedDecisions.Where(d => executedOriginalIds.Contains(d.ProvisionallySeizedEntityOriginalId)).ToList()
                .GroupBy(d => d.ProvisionallySeizedEntityOriginalId).ToDictionary(g => g.Key ?? -1, g => g.First());
            foreach (var sequesterDetail in allSequesterDetails)
            {
                var provisionallySeizedEntity = allProvisionallySeizedEntities.Find(x => x.ProvisionallySeizedEntityId == sequesterDetail.ProvisionallySeizedEntityId);
                if (provisionallySeizedEntity == null) continue;
                executedDecisionsLookup.TryGetValue(provisionallySeizedEntity.ProvisionallySeizedEntityOriginalId ?? -1, out var executedDecision);
                var decisionViewModel = new DecisionViewModel()
                {
                    ProvisionallySeizedEntity = provisionallySeizedEntity,
                    ExecutedDecision = executedDecision,
                };
                var personLegalPersonDetailsDecisionElement = new PersonLegalPersonDetailsDecisionElement
                {
                    DesisionSequesterDetailsElement = sequesterDetail,
                    DecisionViewModel = decisionViewModel,
                };
                model.PersonLegalPersonDetailsDecisionElements.Add(personLegalPersonDetailsDecisionElement);
            }

            // Order decisions from newest to oldest
            model.PersonLegalPersonDetailsDecisionElements = model.PersonLegalPersonDetailsDecisionElements.OrderByDescending(x => x.DecisionViewModel.ProvisionallySeizedEntity.InsertDate).ToList();

            return View("LegalPersonDetails", model);
            //var plp = dataDb.PersonLegalPersons.SingleOrDefault(x => x.LegalPerson.LegalPersonId == ID);
            //return View("LegalPersonDetails", plp);
        }

        [HttpGet]
        public IActionResult SearchDec(int ID)
        {
            dataDb.Person.Where(x => x.PersonId == ID);
            var RD = dataDb.RequesterDetail.Where(x => x.Person.PersonId == ID);
            var DecList = new List<DesisionSequesterDetailsElement>();
            foreach (var rd in RD)
            {
                DecList.Add(dataDb.DesisionSequesterDetailsElements.SingleOrDefault(y => y.RequesterDetail.RequesterDetailId == rd.RequesterDetailId));
            }

            return View(DecList);

        }
        [HttpGet]
        public IActionResult SearchDec2(int ID)
        {

            var plp = dataDb.RequesterDetail.SingleOrDefault(x => x.PersonLegalPerson.LegalPerson.LegalPersonId == ID);


            return View("LegalPersonDetails", plp);

        }
        [HttpGet]
        public IActionResult SearchMoney()
        {
            //var SearchedDeterMoney = db.RequesterDetail.AsQueryable();
            //if (MoneyTypeID == 1)

            //    db.RequesterDetail.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.RealEstate.RealEstateId != 0 && x.DeterminedMoneyPerson.DeterminedMoney.Vehicle.VehicleId == 0);
            //else
            //{
            //    db.RequesterDetail.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.Vehicle.VehicleId != 0 && x.DeterminedMoneyPerson.DeterminedMoney.RealEstate.RealEstateId != 0);
            //}
            return View();
        }

        [HttpPost]
        public IActionResult SearchMoney(int MoneyTypeID)
        {
            if (MoneyTypeID == 1)
            {
                return RedirectToAction(nameof(SearchRealEstate));
            }
            else
            {
                return RedirectToAction(nameof(SearchVehicle));

            }

        }
        [HttpGet]
        public IActionResult SearchVehicle(string PlateNumber, string Color, string Model, string CityArabicName, string CityEnglishName, int page = 1, int Count = 200)

        {
            page = Math.Max(1, page);
            Count = Math.Clamp(Count, 10, 500);
            var doSearchFilterExist = false;
            var SearchedMoney = dataDb.RequesterDetail.AsQueryable();//?


            if (!String.IsNullOrWhiteSpace(PlateNumber))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(detail => detail.DeterminedMoneyPerson.DeterminedMoney.Vehicle.PlateNumber == PlateNumber);
            }
            if (!String.IsNullOrWhiteSpace(Color))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.Vehicle.Color.Contains(Color));
            }
            if (!String.IsNullOrWhiteSpace(Model))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.Vehicle.Model.Contains(Model));
            }

            if (!String.IsNullOrWhiteSpace(CityArabicName))
            {
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.Vehicle.City.ArabicName.Contains(CityArabicName));
            }
            if (!String.IsNullOrWhiteSpace(CityEnglishName))
            {
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.Vehicle.City.EnglishName.Contains(CityEnglishName));
            }

            ViewData["Count"] = Count;
            ViewData["CurrentPage"] = page;
            ViewData["PlateNumber"] = PlateNumber ?? "";
            ViewData["Color"] = Color ?? "";
            ViewData["Model"] = Model ?? "";
            ViewData["CityArabicName"] = CityArabicName ?? "";
            ViewData["CityEnglishName"] = CityEnglishName ?? "";

            ViewData["MaxPages"] = Search.SearchQueries.PageCount(doSearchFilterExist ? SearchedMoney.Count() : 0, Count);
            ViewData["CurrentPage"] = page;
            var pagedList = SearchedMoney.ToPagedList(page, Count);
            var result = pagedList.ToList();

            return View(doSearchFilterExist ? result : new List<RequesterDetail>());
        }


        [HttpGet]
        public IActionResult SearchRealEstate(string RealEstateNumber, string Equity, string RegionArabicName, string RegionEnglishName, string CityArabicName, string CityEnglishName
            , int page = 1, int Count = 200)

        {
            page = Math.Max(1, page);
            Count = Math.Clamp(Count, 10, 500);
            var doSearchFilterExist = false;
            var SearchedMoney = dataDb.RequesterDetail.AsQueryable();
            if (!String.IsNullOrWhiteSpace(RealEstateNumber))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(detail => detail.DeterminedMoneyPerson.DeterminedMoney.RealEstate.RealEstateNumber == RealEstateNumber);
            }
            if (!String.IsNullOrWhiteSpace(Equity))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.RealEstate.Equity == Equity);
            }
            if (!String.IsNullOrWhiteSpace(RegionArabicName))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.RealEstate.Region.ArabicName.Contains(RegionArabicName));
            }
            if (!String.IsNullOrWhiteSpace(RegionEnglishName))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.RealEstate.Region.EnglishName.Contains(RegionEnglishName));
            }
            if (!String.IsNullOrWhiteSpace(CityArabicName))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.RealEstate.Region.City.ArabicName.Contains(CityArabicName));

            }
            if (!String.IsNullOrWhiteSpace(CityEnglishName))
            {
                doSearchFilterExist = true;
                SearchedMoney = SearchedMoney.Where(x => x.DeterminedMoneyPerson.DeterminedMoney.RealEstate.Region.City.EnglishName.Contains(CityEnglishName));
            }

            ViewData["Count"] = Count;
            ViewData["CurrentPage"] = page;
            ViewData["RealEstateNumber"] = RealEstateNumber ?? "";
            ViewData["Equity"] = Equity ?? "";
            ViewData["RegionArabicName"] = RegionArabicName ?? "";
            ViewData["RegionEnglishName"] = RegionEnglishName ?? "";
            ViewData["CityArabicName"] = CityArabicName ?? "";
            ViewData["CityEnglishName"] = CityEnglishName ?? "";

            ViewData["MaxPages"] = Search.SearchQueries.PageCount(doSearchFilterExist ? SearchedMoney.Count() : 0, Count);
            ViewData["CurrentPage"] = page;
            var pagedList = SearchedMoney.ToPagedList(page, Count);
            var result = pagedList.ToList();

            return View(doSearchFilterExist ? result : new List<RequesterDetail>());


        }

        [HttpGet]
        public IActionResult SearchDecision(string DecisionNumber, string BasicDecisionNumber, string IssuerSideArabicName, string RequestedSideArabicName
            , string StartDate, string EndDate, string StartInsertDate, string EndInsertDate, int page = 1, int Count = 200)

        {
            var hasAppliedFilter = false;
            var SearchedDecision = dataDb.provisionallySeizedEntities.AsQueryable();

            // DecisionNumber رقم القرار
            if (!String.IsNullOrWhiteSpace(DecisionNumber))
            {
                hasAppliedFilter = true;
                ViewData["DecisionNumber"] = DecisionNumber;
                SearchedDecision = Search.SearchQueries.FilterDecisionNumber(SearchedDecision, DecisionNumber);
            }

            // BasicDecisionNumber رقم القرار الأساسي
            if (!String.IsNullOrWhiteSpace(BasicDecisionNumber))
            {
                hasAppliedFilter = true;
                ViewData["BasicDecisionNumber"] = BasicDecisionNumber;
                SearchedDecision = Search.SearchQueries.FilterBasicDecisionNumber(SearchedDecision, BasicDecisionNumber);
            }

            // IssuerSide الجهة المصدرة
            if (!String.IsNullOrWhiteSpace(IssuerSideArabicName))
            {
                hasAppliedFilter = true;
                ViewData["IssuerSideArabicName"] = IssuerSideArabicName;
                SearchedDecision = SearchedDecision.Where(x => x.IssuerSide.ArabicName.Contains(IssuerSideArabicName));
            }

            // RequestedSide الجهة الطالبة
            if (!String.IsNullOrWhiteSpace(RequestedSideArabicName))
            {
                hasAppliedFilter = true;
                ViewData["RequestedSideArabicName"] = RequestedSideArabicName;
                SearchedDecision = SearchedDecision.Where(x => x.RequestedSide.ArabicName.Contains(RequestedSideArabicName));
            }

            // StartDate من تاريخ
            // EndDate الى تاريخ
            if (!String.IsNullOrWhiteSpace(StartDate) && !String.IsNullOrWhiteSpace(EndDate))
            {
                var parsedDateSuccessfully = true;
                parsedDateSuccessfully &= DateTimeOffset.TryParseExact(StartDate, "dd/MM/yyyy", CultureInfo.CurrentCulture, DateTimeStyles.None, out var startDateTimeOffset);
                parsedDateSuccessfully &= DateTimeOffset.TryParseExact(EndDate, "dd/MM/yyyy", CultureInfo.CurrentCulture, DateTimeStyles.None, out var endDateTimeOffset);
                if (parsedDateSuccessfully)
                {
                    hasAppliedFilter = true;
                    ViewData["StartDate"] = StartDate;
                    ViewData["EndDate"] = EndDate;
                    startDateTimeOffset = startDateTimeOffset.Date; // Reset time to the start of the day (useful for `fromDate`)
                    endDateTimeOffset = endDateTimeOffset.Date.AddHours(23).AddMinutes(59).AddSeconds(59); // Reset time to the end of the day (useful for `toDate`)
                    SearchedDecision = SearchedDecision.Where(x => x.Date >= startDateTimeOffset && x.Date <= endDateTimeOffset);
                }
            }

            // StartInsertDate من تاريخ
            // EndInsertDate الى تاريخ
            if (!String.IsNullOrWhiteSpace(StartInsertDate) && !String.IsNullOrWhiteSpace(EndInsertDate))
            {
                var parsedInsertDateSuccessfully = true;
                parsedInsertDateSuccessfully &= DateTimeOffset.TryParseExact(StartInsertDate, "dd/MM/yyyy", CultureInfo.CurrentCulture, DateTimeStyles.None, out var startInsertDateTimeOffset);
                parsedInsertDateSuccessfully &= DateTimeOffset.TryParseExact(EndInsertDate, "dd/MM/yyyy", CultureInfo.CurrentCulture, DateTimeStyles.None, out var endInsertDateTimeOffset);
                if (parsedInsertDateSuccessfully)
                {
                    hasAppliedFilter = true;
                    ViewData["StartInsertDate"] = StartInsertDate;
                    ViewData["EndInsertDate"] = EndInsertDate;
                    startInsertDateTimeOffset = startInsertDateTimeOffset.Date; // Reset time to the start of the day (useful for `fromDate`)
                    endInsertDateTimeOffset = endInsertDateTimeOffset.Date.AddHours(23).AddMinutes(59).AddSeconds(59); // Reset time to the end of the day (useful for `toDate`)
                    SearchedDecision = SearchedDecision.Where(x => x.InsertDate >= startInsertDateTimeOffset && x.InsertDate <= endInsertDateTimeOffset);
                }
            }
            // ORDER BY exact decision number first, then InsertDate Descending
            SearchedDecision = Search.SearchQueries.RankDecisions(SearchedDecision, DecisionNumber);
            page = Math.Max(1, page);
            Count = Math.Clamp(Count, 10, 500);

            ViewData["Count"] = Count;
            // if no filter was applied, we return nothing since we don't want to return ALL decisions!
            var totalDecisions = hasAppliedFilter ? SearchedDecision.Count() : 0;
            ViewData["MaxPages"] = Search.SearchQueries.PageCount(totalDecisions, Count);
            ViewData["TotalCount"] = totalDecisions;
            ViewData["CurrentPage"] = page;

            // ProvisionallySeizedEntity page
            var pagedList = hasAppliedFilter
                ? SearchedDecision.Skip((page - 1) * Count).Take(Count).ToList()
                : new List<ProvisionallySeizedEntity>();

            // ProvisionallySeizedEntity OriginalIds
            var entitiesOriginalIds = pagedList.Select(e => e.ProvisionallySeizedEntityOriginalId).ToList();

            // Executed Decisions correspdoning to OriginalIds
            var executedDecisions = appDb.ExecutedDecisions.Where(d => entitiesOriginalIds.Contains(d.ProvisionallySeizedEntityOriginalId)).ToList();

            // Final DecisionViewModel result
            var result = new List<DecisionViewModel>();
            foreach (var entity in pagedList)
            {
                var executedDecision = executedDecisions.Where(d => d.ProvisionallySeizedEntityOriginalId == entity.ProvisionallySeizedEntityOriginalId).FirstOrDefault();
                var decisionViewModel = new DecisionViewModel()
                {
                    ProvisionallySeizedEntity = entity,
                    ExecutedDecision = executedDecision,
                };
                result.Add(decisionViewModel);
            }

            return View(result);
        }

        [HttpGet]
        public IActionResult DecisionDetails(string decisionNumber, int? decisionId)
        {
            ProvisionallySeizedEntity decision = null;
            if (decisionId.HasValue)
            {
                // id (PK) lookup
                decision = dataDb.provisionallySeizedEntities.Where(entity => entity.ProvisionallySeizedEntityId == decisionId.Value).FirstOrDefault();
            }
            else if (!String.IsNullOrWhiteSpace(decisionNumber))
            {
                var str = new List<string>();
                str.Add(decisionNumber);
                var x = decisionNumber;
                decision = dataDb.provisionallySeizedEntities.Where(x => str.Contains(x.Number)).FirstOrDefault();
                    
                //// decision number lookup
                // decision = dataDb.provisionallySeizedEntities.Where(entity => entity.Number.Contains(decisionNumber)).FirstOrDefault();
            }

            if (decision == null)
            {
                return NotFound();
            }
            var executedDecision = appDb.ExecutedDecisions.Where(d => d.ProvisionallySeizedEntityOriginalId == decision.ProvisionallySeizedEntityOriginalId).FirstOrDefault();
            var decisionViewModel = new DecisionViewModel
            {
                ProvisionallySeizedEntity = decision,
                ExecutedDecision = executedDecision,
            };


            return View(decisionViewModel);
        }

        /// Mark Decision As Executed By Bank Employee (seen, executed, dealt with, etc...)
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public EmptyResult MarkDecisionAsExecuted(string decisionOriginalId, bool isDecisionExecuted)
        {
            var isExecuted = true; //isDecisionExecuted;

            // parse ProvisionallySeizedEntityOriginalId
            if (!int.TryParse(decisionOriginalId, out var ProvisionallySeizedEntityOriginalId))
            {
                _logger.LogWarning("MarkDecisionAsExecuted -> Cannot mark decision as executed: invalid integer id");
                return new EmptyResult();
            }

            // validate ProvisionallySeizedEntityOriginalId
            var provisionallySeizedEntity = dataDb.provisionallySeizedEntities.Where(x => x.ProvisionallySeizedEntityOriginalId == ProvisionallySeizedEntityOriginalId).FirstOrDefault();
            if (provisionallySeizedEntity == null)
            {
                _logger.LogWarning("MarkDecisionAsExecuted -> Cannot mark decision as executed: null entity");
                return new EmptyResult();
            }

            // get ExecutedDecision
            var executedDecision = appDb.ExecutedDecisions.Where(d => d.ProvisionallySeizedEntityOriginalId == ProvisionallySeizedEntityOriginalId).FirstOrDefault();

            if (executedDecision == null)
            {
                // insert
                executedDecision = new ExecutedDecision
                {
                    ProvisionallySeizedEntityOriginalId = ProvisionallySeizedEntityOriginalId,
                    IsExecuted = isExecuted,
                    UpdatedDate = DateTimeOffset.UtcNow,
                };
                appDb.ExecutedDecisions.Add(executedDecision);
            }
            else
            {
                // update only if not executed
                var shouldUpdate = !executedDecision.IsExecuted.GetValueOrDefault();
                if (shouldUpdate)
                {
                    executedDecision.IsExecuted = isExecuted;
                    executedDecision.UpdatedDate = DateTimeOffset.UtcNow;
                    appDb.ExecutedDecisions.Update(executedDecision);
                }
            }

            // save changes
            appDb.SaveChanges();
            return new EmptyResult();
        }

        public IEnumerable<List<T>> SplitList<T>(List<T> locations, int nSize = 30)
        {
            for (int i = 0; i < locations.Count; i += nSize)
            {
                yield return locations.GetRange(i, Math.Min(nSize, locations.Count - i));
            }
        }

    }
}
