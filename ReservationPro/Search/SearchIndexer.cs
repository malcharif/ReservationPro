using System.Collections.Generic;
using System.Linq;
using ReservationPro.Models;

namespace ReservationPro.Search
{
    /// <summary>
    /// Fills the normalized "Search*" columns that power fast, accent/hamza-insensitive search.
    /// Called for every newly parsed decision before insert, and by the background
    /// re-indexer for rows inserted before these columns existed.
    /// </summary>
    public static class SearchIndexer
    {
        public static void Apply(Person p)
        {
            if (p == null) return;
            var full = string.Join(" ", new[] { p.FirstName, p.FatherName, p.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
            var spaced = ArabicNormalizer.Normalize(full);
            p.SearchFullName = ArabicNormalizer.ForStorage(" " + spaced + " ");
            p.SearchFullNameCompact = ArabicNormalizer.ForStorage(ArabicNormalizer.Normalize(full, compact: true));
            p.SearchFirstName = Short(ArabicNormalizer.Normalize(p.FirstName, compact: true));
            p.SearchFatherName = Short(ArabicNormalizer.Normalize(p.FatherName, compact: true));
            p.SearchLastName = Short(ArabicNormalizer.Normalize(p.LastName, compact: true));
            p.SearchMotherName = Short(ArabicNormalizer.Normalize(p.MotherName, compact: true));
            p.SearchNationalNumber = Short(ArabicNormalizer.NormalizeIdentifier(p.NationalNumber));
            p.SearchIndexVersion = ArabicNormalizer.Version;
        }

        public static void Apply(LegalPerson lp)
        {
            if (lp == null) return;
            lp.SearchName = ArabicNormalizer.ForStorage(" " + ArabicNormalizer.Normalize(lp.Name) + " ");
            lp.SearchNameCompact = ArabicNormalizer.ForStorage(ArabicNormalizer.Normalize(lp.Name, compact: true));
            lp.SearchIndexVersion = ArabicNormalizer.Version;
        }

        public static void Apply(ProvisionallySeizedEntity e)
        {
            if (e == null) return;
            e.SearchNumbers = BuildDecisionNumbers(e.Number, e.BasicDecisionNumber, e.FolderNumber);
            e.SearchIndexVersion = ArabicNormalizer.Version;
        }

        /// "|406 2019|basic|folder|" style key, compact per field, so a typed number can't match across fields.
        public static string BuildDecisionNumbers(string number, string basicNumber, string folderNumber)
        {
            return ArabicNormalizer.ForStorage(
                "|" + ArabicNormalizer.Normalize(number, compact: true) +
                "|" + ArabicNormalizer.Normalize(basicNumber, compact: true) +
                "|" + ArabicNormalizer.Normalize(folderNumber, compact: true) + "|");
        }

        /// Walk a freshly parsed decision graph and index every person / company in it.
        public static void ApplyDeep(ProvisionallySeizedEntity e)
        {
            if (e == null) return;
            Apply(e);
            if (e.DesisionRequesterDetails == null) return;
            foreach (var element in e.DesisionRequesterDetails)
            {
                ApplyDeep(element?.RequesterDetail);
            }
        }

        public static void ApplyDeep(RequesterDetail rd)
        {
            if (rd == null) return;
            Apply(rd.Person);
            Apply(rd.PersonLegalPerson?.Person);
            Apply(rd.PersonLegalPerson?.LegalPerson);
            Apply(rd.DeterminedMoneyPerson?.Person);
        }

        /// All persons of a parsed decision (used by tests / diagnostics).
        public static IEnumerable<Person> PersonsOf(ProvisionallySeizedEntity e)
        {
            if (e?.DesisionRequesterDetails == null) yield break;
            foreach (var element in e.DesisionRequesterDetails)
            {
                var rd = element?.RequesterDetail;
                if (rd == null) continue;
                if (rd.Person != null) yield return rd.Person;
                if (rd.PersonLegalPerson?.Person != null) yield return rd.PersonLegalPerson.Person;
                if (rd.DeterminedMoneyPerson?.Person != null) yield return rd.DeterminedMoneyPerson.Person;
            }
        }

        private static string Short(string s)
        {
            if (s == null) return null;
            return s.Length <= 200 ? s : s.Substring(0, 200);
        }
    }
}
