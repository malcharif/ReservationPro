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
            public List<List<string>> PersonSegments; // each person written in AgentName, tokens in order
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
        private readonly Dictionary<string, int> _companyWordFrequency = new Dictionary<string, int>(StringComparer.Ordinal);
        private int CompanyWordFrequency(string t) => _companyWordFrequency.TryGetValue(ArabicNormalizer.StripDefiniteArticle(t), out var n) ? n : 0;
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
                    PersonSegments = PersonSegmentsOf(c.AgentName),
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
                if (isCompany)
                {
                    foreach (var t in ic.CompanyTokens.Select(ArabicNormalizer.StripDefiniteArticle).Distinct())
                    {
                        _companyWordFrequency[t] = _companyWordFrequency.TryGetValue(t, out var cn) ? cn + 1 : 1;
                    }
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

            // 2. names — positional: the bank writes "first [father...] family", the decision has the three fields.
            var first = ArabicNormalizer.NameTokens(p.FirstName);
            var father = ArabicNormalizer.NameTokens(p.FatherName);
            var last = ArabicNormalizer.NameTokens(p.LastName);
            var all = new List<string>();
            all.AddRange(first); all.AddRange(father); all.AddRange(last);
            if (all.Count < 2) return hits.Values.ToList();

            if (first.Count == 0 || last.Count == 0)
            {
                // incomplete record (whole name in one field): same first word and same last word
                foreach (var idx in Candidates(_tokenPostings, new[] { all[all.Count - 1] }))
                {
                    var c = _customers[idx];
                    foreach (var seg in c.PersonSegments)
                    {
                        if (seg.Count >= 2 && Similar(seg[0], all[0]) && Similar(seg[seg.Count - 1], all[all.Count - 1]))
                        {
                            AddHit(hits, idx, MatchKind.Name, 80, "الاسم الأول + الكنية (اسم القرار غير مفصّل)", display, p.OriginalPersonId);
                            break;
                        }
                    }
                }
                return hits.Values.ToList();
            }

            var candidates = Candidates(_tokenPostings, last.Concat(father.Take(1))).ToList();
            foreach (var idx in candidates)
            {
                var c = _customers[idx];
                var bestScore = 0;
                string bestReason = null;
                for (var si = 0; si < c.PersonSegments.Count; si++)
                {
                    var seg = c.PersonSegments[si];
                    var fatherColumn = si == 0 ? c.FatherTokens : new List<string>();
                    var r = MatchSegment(seg, fatherColumn, first, father, last, allowWithoutFamily: si == 0);
                    if (r.score > bestScore) { bestScore = r.score; bestReason = r.reason; }
                }
                if (bestScore > 0)
                {
                    AddHit(hits, idx, MatchKind.Name, bestScore, bestReason, display, p.OriginalPersonId);
                }
            }

            return hits.Values.ToList();
        }

        /// One person of a customer against a decision person.
        ///  A. first name at the start, family name at the end, father (if both sides have one) agrees → 95 / 88 typo
        ///  A'. first + family agree and the customer has no father at all                              → 85 / 78 typo
        ///  B. the customer has only two words = decision first + father (family missing at the bank)    → 75
        private static (int score, string reason) MatchSegment(List<string> seg, List<string> fatherColumn, List<string> first, List<string> father, List<string> last, bool allowWithoutFamily)
        {
            if (seg.Count < 2) return (0, null);

            var firstLen = PrefixMatch(seg, 0, first, out var firstExact);
            if (firstLen > 0)
            {
                var lastLen = SuffixMatch(seg, firstLen, last, out var lastExact);
                if (lastLen > 0)
                {
                    var middle = seg.GetRange(firstLen, seg.Count - firstLen - lastLen);
                    var customerFather = middle.Count > 0 ? middle : fatherColumn;
                    var exact = firstExact && lastExact;
                    if (customerFather.Count == 0 || father.Count == 0)
                    {
                        return (exact ? 85 : 78, "الاسم الأول + الكنية" + (exact ? "" : " (مع اختلاف إملائي بسيط)"));
                    }
                    // the name as written wins over the father column when both exist
                    if (FatherAgrees(father, customerFather))
                    {
                        return (exact ? 95 : 88, "الاسم الأول + اسم الأب + الكنية" + (exact ? "" : " (مع اختلاف إملائي بسيط)"));
                    }
                    return (0, null); // same first and family name, different father: a different person
                }

                // B. bank record without family name: "معتز نذير" = decision "معتز" + father "نذير"
                if (allowWithoutFamily && father.Count > 0 && seg.Count - firstLen <= father.Count + 1 && seg.Count - firstLen >= 1)
                {
                    var rest = seg.GetRange(firstLen, seg.Count - firstLen);
                    if (rest.Count <= father.Count && PrefixMatch(rest, 0, father, out _) == rest.Count)
                    {
                        return (75, "الاسم الأول + اسم الأب (العميل بدون كنية)");
                    }
                }
            }
            return (0, null);
        }

        /// Number of customer words (from <paramref name="start"/>) matching the decision words in order; 0 = no match.
        /// Handles compound names written attached or detached ("محمد خير" = "محمدخير").
        private static int PrefixMatch(List<string> seg, int start, List<string> words, out bool exact)
        {
            exact = true;
            if (words.Count == 0 || start >= seg.Count) return 0;
            if (seg.Count - start >= words.Count)
            {
                var ok = true;
                for (var i = 0; i < words.Count && ok; i++)
                {
                    if (seg[start + i] == words[i] || Forms(seg[start + i]).Overlaps(Forms(words[i]))) continue;
                    if (Similar(seg[start + i], words[i])) { exact = false; continue; }
                    ok = false;
                }
                if (ok) return words.Count;
            }
            exact = true;
            var target = string.Concat(words);
            var acc = "";
            for (var i = start; i < seg.Count && i < start + 3; i++)
            {
                acc += seg[i];
                if (acc == target) return i - start + 1;
                if (acc.Length >= target.Length) break;
            }
            return 0;
        }

        /// Number of customer words at the END of the name matching the decision family name; 0 = no match.
        /// The family name must not overlap the first name. A decision family name of several words
        /// ("قدور الباب") also matches when the bank kept only its first or last word.
        private static int SuffixMatch(List<string> seg, int minStart, List<string> words, out bool exact)
        {
            exact = true;
            var available = seg.Count - minStart;
            if (words.Count == 0 || available <= 0) return 0;
            if (available >= words.Count)
            {
                var start = seg.Count - words.Count;
                var ok = true;
                var ex = true;
                for (var i = 0; i < words.Count && ok; i++)
                {
                    if (seg[start + i] == words[i] || Forms(seg[start + i]).Overlaps(Forms(words[i]))) continue;
                    if (Similar(seg[start + i], words[i])) { ex = false; continue; }
                    ok = false;
                }
                if (ok) { exact = ex; return words.Count; }
            }
            var target = string.Concat(words);
            var acc = "";
            for (var i = seg.Count - 1; i >= minStart && i >= seg.Count - 3; i--)
            {
                acc = seg[i] + acc;
                if (acc == target) return seg.Count - i;
                if (acc.Length >= target.Length) break;
            }
            if (words.Count > 1)
            {
                var lastWord = seg[seg.Count - 1];
                if (Similar(lastWord, words[words.Count - 1]) || Similar(lastWord, words[0]))
                {
                    exact = false;
                    return 1;
                }
            }
            return 0;
        }

        private static bool FatherAgrees(List<string> decisionFather, List<string> customerFather)
        {
            if (PrefixMatch(customerFather, 0, decisionFather, out _) > 0) return true;
            if (PrefixMatch(decisionFather, 0, customerFather, out _) > 0) return true;
            // spelling variants of short names ("اسحق"/"اسحاق", "ديب"/"ديبو")
            return SimilarShortWord(decisionFather[0], customerFather[0]);
        }

        private static HashSet<string> Forms(string t) => new HashSet<string>(TokenForms(t), StringComparer.Ordinal);

        private static bool Similar(string a, string b)
        {
            if (a == b) return true;
            foreach (var x in TokenForms(a))
            {
                foreach (var y in TokenForms(b))
                {
                    if (x == y) return true;
                    if (x.Length >= 5 && y.Length >= 5 && Math.Abs(x.Length - y.Length) <= 1 && ArabicNormalizer.EditDistance(x, y, 1) <= 1) return true;
                }
            }
            return false;
        }

        private static readonly HashSet<string> Titles = new HashSet<string>(StringComparer.Ordinal)
        {
            "د", "دكتور", "الدكتور", "دكتوره", "الدكتوره", "م", "مهندس", "المهندس", "مهندسه", "المهندسه", "السيد", "السيده", "سيد", "سيده", "المحامي", "محامي", "الاستاذ", "استاذ",
        };

        private static readonly string[] SegmentSeparators = { "و/او", "و / او", "و/ او", "و /او", "او/و", "/", "\\", "|", ",", "،", "؛", ";", " - ", "(", ")" };

        // words after which the owner / guardian / partner names start ("مؤسسة النور للتجارة لصاحبها سامر سامر")
        private static readonly string[] OwnerMarkers = { "لصاحبها", "لصاحبيها", "لصاحبه", "لصاحبيه", "لمالكها", "لمالكيها", "لمالكه", "بولايه", "بوصايه", "بوكاله", "وكيله", "وكيلها" };

        /// Splits an AgentName into the persons written in it and drops titles:
        ///  - joint holders: "أ و/أو ب", "أ / ب", "أ و ب", "أ وب" (و attached to the next name),
        ///  - owners inside trade names: "مؤسسة ... لصاحبها أ", "شركة أ و ب / ...",
        ///  - "فادي الحداد بن جورج" = first "فادي", father "جورج", family "الحداد".
        /// Extra segments can only add candidates: each one still needs first name AND family name in place.
        private static List<List<string>> PersonSegmentsOf(string agentName)
        {
            var result = new List<List<string>>();
            if (string.IsNullOrWhiteSpace(agentName)) return result;
            // Normalize() turns punctuation into spaces, so split on the raw text first
            var raw = agentName.Replace("أو", "او");
            foreach (var sep in SegmentSeparators) raw = raw.Replace(sep, "\u0002");
            foreach (var part in raw.Split('\u0002'))
            {
                var words = ArabicNormalizer.Normalize(part).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                // "X Y بن Z" → "X Z Y" (first, father, family)
                var bin = words.FindIndex(w => w == "بن" || w == "ابن" || w == "بنت");
                if (bin >= 2 && bin < words.Count - 1)
                {
                    var reordered = new List<string> { words[0] };
                    reordered.AddRange(words.Skip(bin + 1));
                    reordered.AddRange(words.Skip(1).Take(bin - 1));
                    words = reordered;
                }
                var tokens = ArabicNormalizer.NameTokens(string.Join(" ", words))
                    .Where(t => !Titles.Contains(t) && !t.All(char.IsDigit)).ToList();

                var isCompanyPart = tokens.Any(t => CompanyKeywords.Contains(t));
                // the part as written is always kept (a name may itself start with "و": "وليد", "وسيم")
                if (!isCompanyPart && tokens.Count > 0 && !tokens.Any(t => t == "و" || t == "او" || OwnerMarkers.Contains(t))) result.Add(new List<string>(tokens));
                var current = new List<string>();
                void Flush()
                {
                    if (current.Count > 0) result.Add(current);
                    current = new List<string>();
                }
                foreach (var t in tokens)
                {
                    if (t == "و" || t == "او" || OwnerMarkers.Contains(t)) { Flush(); continue; }
                    if (isCompanyPart && (CompanyKeywords.Contains(t) || CompanyStopWords.Contains(t) || t.StartsWith("لل", StringComparison.Ordinal) || t == "وشركاه" || t == "وشركاهم")) { Flush(); continue; }
                    // "قروشان ومحمد ..." : a word glued to "و" may start the next holder
                    if (current.Count >= (isCompanyPart ? 2 : 3) && t.Length >= 4 && t[0] == 'و' && !t.StartsWith("ولي", StringComparison.Ordinal))
                    {
                        Flush();
                        current.Add(t.Substring(1));
                        continue;
                    }
                    current.Add(t);
                }
                Flush();
            }
            // same person reached twice (whole part + split part): keep one, so the father column stays on the first holder
            var seen = new HashSet<string>(StringComparer.Ordinal);
            result.RemoveAll(seg => seg.Count == 0 || !seen.Add(string.Join(" ", seg)));
            return result;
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
                // generic words ("المتحده", "العربيه", "الوطنيه") appear in many company names: one such word is not enough
                if (shorter.Count == 1 && (!c.IsCompany || shorter[0].Length < 4 || (longer.Count > 1 && CompanyWordFrequency(shorter[0]) > 3))) continue;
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

        /// Spelling variants of the same short first name: "اسحق"/"اسحاق", "ابرهيم"/"ابراهيم", "ديب"/"ديبو".
        /// Distinct names that differ by one letter ("محمد"/"محمود", "حسن"/"حسين") are NOT similar.
        private static bool SimilarShortWord(string a, string b)
        {
            if (a == b) return true;
            static string Skeleton(string w) => w.Length <= 1 ? w : w[0] + w.Substring(1).Replace("ا", "");
            if (Skeleton(a) == Skeleton(b)) return true;
            if (a.Length <= 4 && b.Length <= 4 && (a + "و" == b || b + "و" == a)) return true;
            return false;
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
