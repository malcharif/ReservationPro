using System;
using System.Collections.Generic;
using System.Linq;
using ReservationPro.Search;

namespace ReservationPro.Matching
{
    /// A bank customer as seen by the matcher (only the fields that matter).
    public sealed class CustomerRecord
    {
        public string AgentNumber { get; set; }
        public string BasicFileNumber { get; set; }
        public string AgentName { get; set; }
        public string FatherName { get; set; }
        public string AgentCategory { get; set; }
        public string NationalNumber { get; set; }
        public string DocumentNumber { get; set; }
        public string FamilyNumber { get; set; }
        public string PassportNumber { get; set; }
        public string TemporaryCardNumber { get; set; }
        public string CompanyName { get; set; }
        public string CompanyRecord { get; set; }

        public string Key => (AgentNumber ?? "") + "\u001F" + (BasicFileNumber ?? "");
    }

    /// A person from a decision.
    public sealed class DecisionPersonRecord
    {
        public int? OriginalPersonId { get; set; }
        public string FirstName { get; set; }
        public string FatherName { get; set; }
        public string LastName { get; set; }
        public string MotherName { get; set; }
        public string NationalNumber { get; set; }
        public string IdentityNumber { get; set; }
        public string TemporaryCardNumber { get; set; }
        public string FamilyNumber { get; set; }

        public string DisplayName => string.Join(" ", new[] { FirstName, FatherName, LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    public sealed class DecisionPassportRecord
    {
        public int? OriginalPassportId { get; set; }
        public string PassportNumber { get; set; }
        public string OwnerName { get; set; }
    }

    public sealed class DecisionCompanyRecord
    {
        public int? OriginalLegalPersonId { get; set; }
        public string Name { get; set; }
        public string CompanyRecord { get; set; }
    }

    [Flags]
    public enum MatchKind
    {
        None = 0,
        Name = 1,
        NationalNumber = 2,
        FamilyNumber = 4,
        TemporaryCardNumber = 8,
        PassportNumber = 16,
        CompanyName = 32,
        CompanyRecord = 64,
    }

    public sealed class MatchHit
    {
        public CustomerRecord Customer { get; set; }
        public MatchKind Kind { get; set; }
        public int Score { get; set; }
        public string Reason { get; set; }
        public string DecisionName { get; set; }
        public int? OriginalPersonId { get; set; }
        public int? OriginalPassportId { get; set; }
        public int? OriginalLegalPersonId { get; set; }
    }

    /// <summary>
    /// In-memory matcher between decision people/companies and bank customers.
    ///
    /// Designed for RECALL (don't miss anyone) while staying precise enough to review:
    ///  - identity numbers: exact after normalization (Arabic digits, leading zeros, separators)
    ///  - person names: normalized (hamza/ta marbuta/ya/diacritics), order-independent,
    ///    compound names ("عبد الله" = "عبدالله"), "ال" optional, 1-letter typos on long words.
    ///      Rule A: first name + family name found in the customer name, and the father name
    ///              does not contradict the customer's father name.
    ///      Rule B: every word of the shorter name is found in the longer one (≥ 2 words),
    ///              which covers what the old SQL PartialRatio matched.
    ///  - companies: significant words of the shorter name contained in the longer one.
    ///
    /// The index is built once from the customers; decision rows are streamed through it,
    /// so a full re-scan of all decisions is linear instead of customers × decisions.
    /// </summary>
    public sealed class NameMatcher
    {
        private sealed class IndexedCustomer
        {
            public CustomerRecord Record;
            public List<string> NameTokens;     // AgentName (+ FatherName) tokens
            public HashSet<string> NameTokenSet;
            public List<string> AgentNameTokens; // AgentName only (for rule B)
            public string CompactName;
            public List<string> FatherTokens;    // explicit customer FatherName column
            public bool IsCompany;
            public List<string> CompanyTokens;
        }

        private static readonly HashSet<string> CompanyStopWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "شركه", "شركاه", "شركا", "مؤسسه", "موسسه", "محدوده", "المحدوده", "المسووليه", "المسؤوليه", "مسووليه",
            "ذات", "ذ", "م", "و", "لل", "ال", "مساهمه", "المساهمه", "مغفله", "تضامنيه", "توصيه", "خاصه", "عامه",
            "للتجاره", "التجاريه", "تجاريه", "co", "ltd", "llc", "company", "and",
        };

        private static readonly string[] CompanyKeywords =
        {
            "شركه", "مؤسسه", "موسسه", "معمل", "مصنع", "مكتب", "جمعيه", "مصرف", "بنك", "فندق", "مطعم", "مشفي", "مستشفي", "مجموعه", "مركز",
        };

        private readonly List<IndexedCustomer> _customers = new List<IndexedCustomer>();
        // token key → customers containing the token (incl. "ال"-stripped and 1-deletion variants)
        private readonly Dictionary<string, List<int>> _tokenPostings = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        // key of each customer's RAREST name token → customers (used by rule B)
        private readonly Dictionary<string, List<int>> _signaturePostings = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<int>> _companyPostings = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<int>> _nationalNumbers = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<int>> _familyNumbers = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<int>> _passportNumbers = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<int>> _otherDocuments = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<int>> _companyRecords = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        // exact token → number of customers having it (to pick the most selective word)
        private readonly Dictionary<string, int> _tokenFrequency = new Dictionary<string, int>(StringComparer.Ordinal);

        public int CustomerCount => _customers.Count;

        public NameMatcher(IEnumerable<CustomerRecord> customers)
        {
            var tokenFrequency = _tokenFrequency;
            foreach (var c in customers)
            {
                var agentTokens = ArabicNormalizer.NameTokens(c.AgentName);
                var fatherTokens = ArabicNormalizer.NameTokens(c.FatherName);
                var all = new List<string>(agentTokens);
                foreach (var f in fatherTokens) if (!all.Contains(f)) all.Add(f);

                var normalizedCategory = ArabicNormalizer.Normalize(c.AgentCategory);
                var normalizedName = ArabicNormalizer.Normalize(c.AgentName);
                var isCompany = !string.IsNullOrWhiteSpace(c.CompanyName)
                    || CompanyKeywords.Any(k => normalizedName.Contains(k, StringComparison.Ordinal) || normalizedCategory.Contains(k, StringComparison.Ordinal));

                var ic = new IndexedCustomer
                {
                    Record = c,
                    NameTokens = all,
                    NameTokenSet = new HashSet<string>(all.SelectMany(TokenForms), StringComparer.Ordinal),
                    AgentNameTokens = agentTokens,
                    CompactName = ArabicNormalizer.Normalize(c.AgentName + " " + c.FatherName, compact: true),
                    FatherTokens = fatherTokens,
                    IsCompany = isCompany,
                    CompanyTokens = isCompany ? CompanyTokensOf(string.IsNullOrWhiteSpace(c.CompanyName) ? c.AgentName : c.CompanyName) : CompanyTokensOf(c.AgentName),
                };
                var idx = _customers.Count;
                _customers.Add(ic);

                foreach (var t in all)
                {
                    foreach (var key in IndexKeys(t)) AddPosting(_tokenPostings, key, idx);
                    tokenFrequency[t] = tokenFrequency.TryGetValue(t, out var n) ? n + 1 : 1;
                }
                foreach (var t in ic.CompanyTokens)
                {
                    foreach (var key in IndexKeys(t)) AddPosting(_companyPostings, key, idx);
                }

                AddIdentifier(_nationalNumbers, c.NationalNumber, idx);
                AddIdentifier(_familyNumbers, c.FamilyNumber, idx);
                AddIdentifier(_passportNumbers, c.PassportNumber, idx);
                AddIdentifier(_otherDocuments, c.TemporaryCardNumber, idx);
                AddIdentifier(_otherDocuments, c.DocumentNumber, idx);
                AddIdentifier(_companyRecords, c.CompanyRecord, idx);
            }

            // Rule B signature: each customer is reachable through its rarest AgentName token
            for (var i = 0; i < _customers.Count; i++)
            {
                var tokens = _customers[i].AgentNameTokens;
                if (tokens.Count < 2) continue;
                var rarest = tokens.OrderBy(t => tokenFrequency.TryGetValue(t, out var n) ? n : 0).ThenByDescending(t => t.Length).First();
                foreach (var key in IndexKeys(rarest)) AddPosting(_signaturePostings, key, i);
            }
        }

        // ------------------------------------------------------------------ persons

        public List<MatchHit> MatchPerson(DecisionPersonRecord p)
        {
            var hits = new Dictionary<int, MatchHit>();
            var display = p.DisplayName;

            // 1. identity numbers (exact after normalization)
            ProbeIdentifier(hits, _nationalNumbers, p.NationalNumber, MatchKind.NationalNumber, "الرقم الوطني", display, p.OriginalPersonId);
            ProbeIdentifier(hits, _otherDocuments, p.NationalNumber, MatchKind.NationalNumber, "الرقم الوطني = رقم وثيقة العميل", display, p.OriginalPersonId, minLength: 8);
            ProbeIdentifier(hits, _familyNumbers, p.FamilyNumber, MatchKind.FamilyNumber, "رقم دفتر العائلة", display, p.OriginalPersonId);
            ProbeIdentifier(hits, _otherDocuments, p.TemporaryCardNumber, MatchKind.TemporaryCardNumber, "رقم البطاقة المؤقتة", display, p.OriginalPersonId);
            ProbeIdentifier(hits, _otherDocuments, p.IdentityNumber, MatchKind.TemporaryCardNumber, "رقم الهوية = رقم وثيقة العميل", display, p.OriginalPersonId, minLength: 6);
            ProbeIdentifier(hits, _nationalNumbers, p.IdentityNumber, MatchKind.NationalNumber, "رقم الهوية = الرقم الوطني للعميل", display, p.OriginalPersonId, minLength: 8);

            // 2. names
            var first = ArabicNormalizer.NameTokens(p.FirstName);
            var father = ArabicNormalizer.NameTokens(p.FatherName);
            var last = ArabicNormalizer.NameTokens(p.LastName);
            var all = new List<string>();
            all.AddRange(first); all.AddRange(father); all.AddRange(last);
            if (all.Count == 0) return hits.Values.ToList();

            if (first.Count == 0 || last.Count == 0)
            {
                // incomplete record (e.g. whole name in one field): every word must be present
                if (all.Count >= 2)
                {
                    foreach (var idx in Candidates(_tokenPostings, Rarest(all)))
                    {
                        var c = _customers[idx];
                        if (all.All(t => TokenIn(t, c)))
                        {
                            AddHit(hits, idx, MatchKind.Name, 85, "كل كلمات الاسم موجودة في اسم العميل", display, p.OriginalPersonId);
                        }
                    }
                }
            }
            else
            {
                // Rule A: candidates through the family name (rarer than first names)
                foreach (var idx in Candidates(_tokenPostings, last))
                {
                    var c = _customers[idx];
                    if (!last.Any(t => t.Length >= 2 && TokenIn(t, c))) continue;
                    if (!MultiTokenIn(first, c)) continue;

                    // customer has an explicit, different father name → different person
                    if (FatherConflict(father, c)) continue;
                    var fatherFound = father.Count > 0 && MultiTokenIn(father, c);
                    var exact = first.All(t => c.NameTokenSet.Contains(t)) && last.All(t => c.NameTokenSet.Contains(t));
                    int score;
                    string reason;
                    if (fatherFound)
                    {
                        score = exact ? 95 : 88;
                        reason = "الاسم الأول + اسم الأب + الكنية";
                    }
                    else
                    {
                        score = exact ? 85 : 78;
                        reason = "الاسم الأول + الكنية";
                    }
                    if (!exact) reason += " (مع اختلاف إملائي بسيط)";
                    AddHit(hits, idx, MatchKind.Name, score, reason, display, p.OriginalPersonId);
                }
            }

            // Rule B: the customer's (shorter) name is fully contained in the decision name.
            // Rule B': the decision name (≥ 2 words) is fully contained in the customer's name.
            var personFormSet = new HashSet<string>(all.SelectMany(TokenForms), StringComparer.Ordinal);
            foreach (var idx in Candidates(_signaturePostings, all))
            {
                if (hits.TryGetValue(idx, out var existing) && (existing.Kind & MatchKind.Name) != 0) continue;
                var c = _customers[idx];
                if (FatherConflict(father, c)) continue;
                if (c.AgentNameTokens.Count >= 2 && c.AgentNameTokens.All(t => TokenInSet(t, personFormSet)))
                {
                    AddHit(hits, idx, MatchKind.Name, 75, "اسم العميل موجود بالكامل ضمن الاسم في القرار", display, p.OriginalPersonId);
                }
            }
            if (all.Count >= 2)
            {
                foreach (var idx in Candidates(_tokenPostings, Rarest(all)))
                {
                    if (hits.TryGetValue(idx, out var existing) && (existing.Kind & MatchKind.Name) != 0) continue;
                    var c = _customers[idx];
                    if (FatherConflict(father, c)) continue;
                    if (all.All(t => TokenIn(t, c)))
                    {
                        AddHit(hits, idx, MatchKind.Name, 80, "كل كلمات الاسم في القرار موجودة في اسم العميل", display, p.OriginalPersonId);
                    }
                }
            }

            return hits.Values.ToList();
        }

        public List<MatchHit> MatchPassport(DecisionPassportRecord p)
        {
            var hits = new Dictionary<int, MatchHit>();
            var display = string.IsNullOrWhiteSpace(p.OwnerName) ? p.PassportNumber : p.OwnerName + " (" + p.PassportNumber + ")";
            ProbeIdentifier(hits, _passportNumbers, p.PassportNumber, MatchKind.PassportNumber, "رقم جواز السفر", display, null, originalPassportId: p.OriginalPassportId);
            ProbeIdentifier(hits, _otherDocuments, p.PassportNumber, MatchKind.PassportNumber, "رقم جواز السفر = رقم وثيقة العميل", display, null, minLength: 6, originalPassportId: p.OriginalPassportId);
            return hits.Values.ToList();
        }

        // ------------------------------------------------------------------ companies

        public List<MatchHit> MatchCompany(DecisionCompanyRecord company)
        {
            var hits = new Dictionary<int, MatchHit>();
            var display = company.Name;
            ProbeIdentifier(hits, _companyRecords, company.CompanyRecord, MatchKind.CompanyRecord, "رقم السجل التجاري", display, null, originalLegalPersonId: company.OriginalLegalPersonId);

            var tokens = CompanyTokensOf(company.Name);
            if (tokens.Count == 0) return hits.Values.ToList();

            foreach (var idx in Candidates(_companyPostings, tokens))
            {
                var c = _customers[idx];
                if (c.CompanyTokens.Count == 0) continue;
                var shorter = tokens.Count <= c.CompanyTokens.Count ? tokens : c.CompanyTokens;
                var longer = ReferenceEquals(shorter, tokens) ? c.CompanyTokens : tokens;
                var longerForms = new HashSet<string>(longer.SelectMany(TokenForms), StringComparer.Ordinal);
                if (!shorter.All(t => TokenInSet(t, longerForms))) continue;

                // a single word is only enough when the customer is a company and the word is specific
                if (shorter.Count == 1 && (!c.IsCompany || shorter[0].Length < 4)) continue;
                var score = shorter.Count == longer.Count ? 90 : 75;
                AddHit(hits, idx, MatchKind.CompanyName, score, "اسم الشركة", display, null, originalLegalPersonId: company.OriginalLegalPersonId);
            }
            return hits.Values.ToList();
        }

        // ------------------------------------------------------------------ helpers

        private static List<string> CompanyTokensOf(string name)
        {
            return ArabicNormalizer.NameTokens(name)
                .Select(t => t.StartsWith("وال", StringComparison.Ordinal) && t.Length > 5 ? t.Substring(1) : t)
                .Where(t => !CompanyStopWords.Contains(t) && t.Length >= 2)
                .ToList();
        }

        /// The person word that the fewest customers have (only its postings need to be visited when ALL words are required).
        private IEnumerable<string> Rarest(List<string> tokens)
        {
            var best = tokens
                .OrderBy(t => _tokenFrequency.TryGetValue(t, out var n) ? n : 0)
                .ThenByDescending(t => t.Length)
                .First();
            yield return best;
        }

        /// Forms under which a token is considered equal: itself and without "ال".
        private static IEnumerable<string> TokenForms(string t)
        {
            yield return t;
            var s = ArabicNormalizer.StripDefiniteArticle(t);
            if (!ReferenceEquals(s, t) && s != t) yield return s;
        }

        /// Keys under which a token is indexed / looked up (forms + 1-deletion variants for long words).
        private static IEnumerable<string> IndexKeys(string t)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var f in TokenForms(t))
            {
                if (seen.Add(f)) yield return f;
                if (f.Length >= 5)
                {
                    for (var i = 0; i < f.Length; i++)
                    {
                        var d = "\u0001" + f.Remove(i, 1);
                        if (seen.Add(d)) yield return d;
                    }
                    // the word itself is also a "deletion" key so that an extra letter on the other side matches
                    var self = "\u0001" + f;
                    if (seen.Add(self)) yield return self;
                }
            }
        }

        private static IEnumerable<string> LookupKeys(string t) => IndexKeys(t);

        private static IEnumerable<int> Candidates(Dictionary<string, List<int>> postings, IEnumerable<string> tokens)
        {
            var seen = new HashSet<int>();
            foreach (var t in tokens)
            {
                foreach (var key in LookupKeys(t))
                {
                    if (!postings.TryGetValue(key, out var list)) continue;
                    foreach (var i in list)
                    {
                        if (seen.Add(i)) yield return i;
                    }
                }
            }
        }

        /// The customer has an explicit father name and it is clearly not the decision's father name.
        /// Lenient on purpose (a missed match is worse than an extra one): spelling variants
        /// ("اسحق"/"اسحاق", "ديب"/"ديبو"), prefixes, and a father written inside the customer's full name
        /// (father column and name column disagree) are not conflicts.
        private static bool FatherConflict(List<string> father, IndexedCustomer c)
        {
            if (father.Count == 0 || c.FatherTokens.Count == 0) return false;
            var fatherForms = new HashSet<string>(c.FatherTokens.SelectMany(TokenForms), StringComparer.Ordinal);
            if (father.All(t => TokenInSet(t, fatherForms))) return false;
            if (father.All(t => TokenIn(t, c))) return false;
            var compact = string.Concat(father);
            var customerCompact = string.Concat(c.FatherTokens);
            if (compact.Length >= 4 && (customerCompact.Contains(compact, StringComparison.Ordinal) || compact.Contains(customerCompact, StringComparison.Ordinal))) return false;
            foreach (var t in father)
            {
                foreach (var f in c.FatherTokens)
                {
                    if (SimilarShortWord(t, f)) return false;
                }
            }
            return true;
        }

        private static bool SimilarShortWord(string a, string b)
        {
            if (a.Length < 3 || b.Length < 3) return a == b;
            if (a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal)) return true;
            return Math.Abs(a.Length - b.Length) <= 1 && ArabicNormalizer.EditDistance(a, b, 1) <= 1;
        }

        private static bool TokenIn(string t, IndexedCustomer c) => TokenInSet(t, c.NameTokenSet);

        private static bool TokenInSet(string t, HashSet<string> forms)
        {
            foreach (var f in TokenForms(t))
            {
                if (forms.Contains(f)) return true;
            }
            if (t.Length < 5) return false;
            foreach (var f in TokenForms(t))
            {
                foreach (var other in forms)
                {
                    if (other.Length >= 5 && Math.Abs(other.Length - f.Length) <= 1 && ArabicNormalizer.EditDistance(f, other, 1) <= 1)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// All words present, or the words written attached/detached differently ("محمد خير" vs "محمدخير").
        private static bool MultiTokenIn(List<string> tokens, IndexedCustomer c)
        {
            if (tokens.Count == 0) return true;
            if (tokens.All(t => TokenIn(t, c))) return true;
            var compact = string.Concat(tokens);
            return compact.Length >= 4 && c.CompactName.Contains(compact, StringComparison.Ordinal);
        }

        private static void AddPosting(Dictionary<string, List<int>> postings, string key, int idx)
        {
            if (!postings.TryGetValue(key, out var list))
            {
                list = new List<int>(1);
                postings[key] = list;
            }
            if (list.Count == 0 || list[list.Count - 1] != idx) list.Add(idx);
        }

        private static void AddIdentifier(Dictionary<string, List<int>> dict, string raw, int idx)
        {
            var n = ArabicNormalizer.NormalizeIdentifier(raw);
            if (!IsMatchableIdentifier(n, 3)) return;
            AddPosting(dict, n, idx);
        }

        public static bool IsMatchableIdentifier(string normalized, int minLength)
        {
            if (string.IsNullOrEmpty(normalized) || normalized.Length < minLength) return false;
            if (!normalized.Any(char.IsDigit)) return false; // "لا يوجد", "N/A" ...
            return ArabicNormalizer.IsUsableIdentifier(normalized.Length >= 4 ? normalized : normalized + "#");
        }

        private void ProbeIdentifier(Dictionary<int, MatchHit> hits, Dictionary<string, List<int>> dict, string raw, MatchKind kind, string reason, string display,
            int? originalPersonId, int minLength = 3, int? originalPassportId = null, int? originalLegalPersonId = null)
        {
            var n = ArabicNormalizer.NormalizeIdentifier(raw);
            if (!IsMatchableIdentifier(n, minLength)) return;
            if (!dict.TryGetValue(n, out var list)) return;
            foreach (var idx in list)
            {
                AddHit(hits, idx, kind, 100, reason, display, originalPersonId, originalPassportId, originalLegalPersonId);
            }
        }

        private void AddHit(Dictionary<int, MatchHit> hits, int idx, MatchKind kind, int score, string reason, string display,
            int? originalPersonId, int? originalPassportId = null, int? originalLegalPersonId = null)
        {
            if (hits.TryGetValue(idx, out var h))
            {
                if ((h.Kind & kind) == 0)
                {
                    h.Reason = h.Reason + " + " + reason;
                }
                h.Kind |= kind;
                h.Score = Math.Max(h.Score, score);
                return;
            }
            hits[idx] = new MatchHit
            {
                Customer = _customers[idx].Record,
                Kind = kind,
                Score = score,
                Reason = reason,
                DecisionName = display,
                OriginalPersonId = originalPersonId,
                OriginalPassportId = originalPassportId,
                OriginalLegalPersonId = originalLegalPersonId,
            };
        }
    }
}
