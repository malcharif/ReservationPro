using System.Collections.Generic;
using System.Linq;
using ReservationPro.Models;

namespace ReservationPro.Search
{
    /// <summary>
    /// Search filters on the normalized columns. Each typed word must appear (anywhere) in the field,
    /// spelling-insensitive: "احم" finds "أحمد", "عبدالله" finds "عبد الله", "٤٠٦/٢٠١٩" finds "406/2019".
    /// Rows not re-indexed yet (SearchIndexVersion null) fall back to the raw text, so nothing is missed
    /// while the background indexer is still running.
    /// </summary>
    public static class SearchQueries
    {
        public static bool HasText(string s) => !string.IsNullOrWhiteSpace(s);

        /// Words for a name field: each word compact-normalized (spaces inside a word cannot exist).
        public static List<string> Terms(string input) => ArabicNormalizer.SearchTerms(input);

        public static IQueryable<Person> FilterFullName(IQueryable<Person> q, string text)
        {
            foreach (var term in Terms(text))
            {
                var t = term;
                var digits = t.All(char.IsDigit);
                if (digits && t.Length >= 4)
                {
                    var id = ArabicNormalizer.NormalizeIdentifier(t);
                    q = q.Where(p => p.SearchFullNameCompact.Contains(t)
                        || p.SearchNationalNumber.Contains(id)
                        || p.IdentityNumber.Contains(t)
                        || p.TemporaryCardNumber.Contains(t)
                        || p.FamilyNumber.Contains(t)
                        || (p.SearchIndexVersion == null && p.NationalNumber.Contains(t)));
                }
                else
                {
                    q = q.Where(p => p.SearchFullNameCompact.Contains(t)
                        || (p.SearchIndexVersion == null && (p.FirstName.Contains(t) || p.FatherName.Contains(t) || p.LastName.Contains(t))));
                }
            }
            return q;
        }

        public static IQueryable<Person> FilterFirstName(IQueryable<Person> q, string text)
        {
            var n = ArabicNormalizer.Normalize(text, compact: true);
            var raw = text.Trim();
            return n.Length == 0 ? q : q.Where(p => p.SearchFirstName.Contains(n) || (p.SearchIndexVersion == null && p.FirstName.Contains(raw)));
        }

        public static IQueryable<Person> FilterFatherName(IQueryable<Person> q, string text)
        {
            var n = ArabicNormalizer.Normalize(text, compact: true);
            var raw = text.Trim();
            return n.Length == 0 ? q : q.Where(p => p.SearchFatherName.Contains(n) || (p.SearchIndexVersion == null && p.FatherName.Contains(raw)));
        }

        public static IQueryable<Person> FilterLastName(IQueryable<Person> q, string text)
        {
            var n = ArabicNormalizer.Normalize(text, compact: true);
            var raw = text.Trim();
            return n.Length == 0 ? q : q.Where(p => p.SearchLastName.Contains(n) || (p.SearchIndexVersion == null && p.LastName.Contains(raw)));
        }

        public static IQueryable<Person> FilterMotherName(IQueryable<Person> q, string text)
        {
            var n = ArabicNormalizer.Normalize(text, compact: true);
            var raw = text.Trim();
            return n.Length == 0 ? q : q.Where(p => p.SearchMotherName.Contains(n) || (p.SearchIndexVersion == null && p.MotherName.Contains(raw)));
        }

        public static IQueryable<Person> FilterNationalNumber(IQueryable<Person> q, string text)
        {
            var id = ArabicNormalizer.NormalizeIdentifier(text);
            var raw = text.Trim();
            if (id.Length == 0) return q;
            return q.Where(p => p.SearchNationalNumber.Contains(id) || p.NationalNumber.Contains(raw));
        }

        public static IQueryable<Person> FilterIdentityNumber(IQueryable<Person> q, string text)
        {
            var raw = text.Trim();
            var ascii = ArabicNormalizer.Normalize(raw, compact: true);
            return q.Where(p => p.IdentityNumber.Contains(raw) || p.IdentityNumber.Contains(ascii));
        }

        /// Best matches first: whole name typed exactly, then words starting with what was typed, then the rest.
        public static IQueryable<Person> RankByName(IQueryable<Person> q, string text)
        {
            var spaced = ArabicNormalizer.Normalize(text);
            if (spaced.Length == 0) return q.OrderBy(p => p.PersonId);
            var exact = " " + spaced + " ";
            var prefix = " " + spaced;
            return q
                .OrderByDescending(p => p.SearchFullName == exact ? 5
                    : p.SearchFullName.StartsWith(exact) ? 4
                    : p.SearchFullName.StartsWith(prefix) ? 3   // "احم" → first name "أحمد" before father/family "أحمد"
                    : p.SearchFullName.Contains(exact) ? 2
                    : p.SearchFullName.Contains(prefix) ? 1 : 0)
                .ThenBy(p => p.FirstName).ThenBy(p => p.FatherName).ThenBy(p => p.LastName)
                .ThenBy(p => p.PersonId);
        }

        public static IQueryable<ProvisionallySeizedEntity> FilterDecisionNumber(IQueryable<ProvisionallySeizedEntity> q, string text)
        {
            var raw = text.Trim();
            foreach (var term in Terms(text))
            {
                var t = term;
                q = q.Where(e => e.SearchNumbers.Contains(t) || (e.SearchIndexVersion == null && e.Number.Contains(raw)));
            }
            return q;
        }

        public static IQueryable<ProvisionallySeizedEntity> FilterBasicDecisionNumber(IQueryable<ProvisionallySeizedEntity> q, string text)
        {
            var raw = text.Trim();
            var compact = ArabicNormalizer.Normalize(text, compact: true);
            if (compact.Length == 0) return q;
            return q.Where(e => e.BasicDecisionNumber.Contains(raw) || e.SearchNumbers.Contains(compact));
        }

        /// Exact decision number first ("406/2019" before "1406/2019"), then newest.
        public static IQueryable<ProvisionallySeizedEntity> RankDecisions(IQueryable<ProvisionallySeizedEntity> q, string decisionNumber)
        {
            if (!HasText(decisionNumber))
            {
                return q.OrderByDescending(x => x.InsertDate).ThenByDescending(x => x.ProvisionallySeizedEntityId);
            }
            var exact = "|" + ArabicNormalizer.Normalize(decisionNumber, compact: true) + "|";
            var startsNumber = "|" + ArabicNormalizer.Normalize(decisionNumber, compact: true);
            return q
                .OrderByDescending(e => e.SearchNumbers.StartsWith(exact) ? 3 : e.SearchNumbers.Contains(exact) ? 2 : e.SearchNumbers.StartsWith(startsNumber) ? 1 : 0)
                .ThenByDescending(x => x.InsertDate).ThenByDescending(x => x.ProvisionallySeizedEntityId);
        }

        public static IQueryable<RequesterDetail> FilterCompanyName(IQueryable<RequesterDetail> q, string text)
        {
            var raw = text.Trim();
            foreach (var term in Terms(text))
            {
                var t = term;
                q = q.Where(x => x.PersonLegalPerson.LegalPerson.SearchNameCompact.Contains(t)
                    || (x.PersonLegalPerson.LegalPerson.SearchIndexVersion == null && x.PersonLegalPerson.LegalPerson.Name.Contains(raw)));
            }
            return q;
        }

        public static int PageCount(int total, int pageSize) => pageSize <= 0 ? 1 : (total + pageSize - 1) / pageSize;
    }
}
