using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ReservationPro.Search
{
    /// <summary>
    /// Single source of truth for how Arabic names, decision numbers and ID numbers
    /// are normalized for SEARCH and for MATCHING against bank customers.
    ///
    /// Rules (favoring recall: never miss a person because of spelling variants):
    ///  - أ إ آ ٱ ٲ ٳ → ا ،  ة → ه ،  ى ی → ي ،  ؤ → و ،  ئ → ي ،  ک → ك ،  ء removed
    ///  - diacritics (tashkeel), tatweel ـ and zero-width marks removed
    ///  - Arabic-Indic / Persian digits → 0-9
    ///  - Latin letters lower-cased
    ///  - punctuation (. , ، / \ - _ ( ) " ' …) → space, spaces collapsed
    ///
    /// IMPORTANT: if these rules change, bump <see cref="Version"/>. Rows indexed
    /// with an older version are re-indexed automatically in the background.
    /// </summary>
    public static class ArabicNormalizer
    {
        /// Bump when normalization rules change so stored search columns get rebuilt.
        public const byte Version = 1;

        /// Max length of stored search columns (keeps them indexable in SQL Server).
        public const int MaxStoredLength = 400;

        // Prefix words that are written both attached and detached: "عبد الله" / "عبدالله", "ابو زيد" / "ابوزيد"
        private static readonly HashSet<string> CompoundPrefixes = new HashSet<string>(StringComparer.Ordinal)
        {
            "عبد", "ابو", "ابي", "ابا",
        };

        // Words that carry no identity: "بن" / "ابن" / "بنت" (son/daughter of)
        private static readonly HashSet<string> NameStopWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "بن", "ابن", "بنت",
        };

        /// Normalize a single character. Returns '\0' to drop it, ' ' for separators.
        public static char NormalizeChar(char c)
        {
            switch (c)
            {
                // Alef variants
                case '\u0623': // أ
                case '\u0625': // إ
                case '\u0622': // آ
                case '\u0671': // ٱ
                case '\u0672': // ٲ
                case '\u0673': // ٳ
                    return '\u0627'; // ا
                case '\u0629': return '\u0647'; // ة → ه
                case '\u0649': // ى
                case '\u06CC': // ی (Farsi yeh)
                case '\u0626': // ئ
                    return '\u064A'; // ي
                case '\u0624': return '\u0648'; // ؤ → و
                case '\u06A9': return '\u0643'; // ک → ك
                case '\u0621': return '\0';     // ء dropped
                case '\u0640': return '\0';     // ـ tatweel
                case '\u200B': case '\u200C': case '\u200D': case '\u200E': case '\u200F': case '\uFEFF':
                    return '\0';
            }

            // Tashkeel (fathatan .. sukun), superscript alef, Quranic marks
            if ((c >= '\u064B' && c <= '\u065F') || c == '\u0670' || (c >= '\u06D6' && c <= '\u06ED'))
            {
                return '\0';
            }

            // Arabic-Indic digits ٠..٩ and extended (Persian) digits ۰..۹
            if (c >= '\u0660' && c <= '\u0669') return (char)('0' + (c - '\u0660'));
            if (c >= '\u06F0' && c <= '\u06F9') return (char)('0' + (c - '\u06F0'));

            if (c >= 'A' && c <= 'Z') return (char)(c + 32);

            if (char.IsLetterOrDigit(c)) return c;

            // everything else (punctuation, whitespace, symbols, Arabic comma ، ...) separates words
            return ' ';
        }

        /// Normalize text. compact=false keeps single spaces between words, compact=true removes all spaces.
        public static string Normalize(string input, bool compact = false)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            var sb = new StringBuilder(input.Length);
            var lastWasSpace = true; // trims leading spaces
            foreach (var raw in input)
            {
                var c = NormalizeChar(raw);
                if (c == '\0') continue;
                if (c == ' ')
                {
                    if (compact || lastWasSpace) continue;
                    sb.Append(' ');
                    lastWasSpace = true;
                    continue;
                }
                sb.Append(c);
                lastWasSpace = false;
            }
            // trim trailing space
            if (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--;
            return sb.ToString();
        }

        /// Normalized words of a name, with compound prefixes joined ("عبد الله" → "عبدالله") and "بن/ابن/بنت" dropped.
        public static List<string> NameTokens(string input)
        {
            var result = new List<string>();
            var normalized = Normalize(input);
            if (normalized.Length == 0) return result;

            var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < words.Length; i++)
            {
                var w = words[i];
                if (NameStopWords.Contains(w)) continue;
                if (CompoundPrefixes.Contains(w) && i + 1 < words.Length)
                {
                    result.Add(w + words[i + 1]);
                    i++;
                    continue;
                }
                result.Add(w);
            }
            return result;
        }

        /// "الحلبي" → "حلبي" (only when something meaningful is left), used to compare family names.
        public static string StripDefiniteArticle(string token)
        {
            if (token != null && token.Length > 4 && token.StartsWith("ال", StringComparison.Ordinal))
            {
                return token.Substring(2);
            }
            return token;
        }

        /// Normalize an identity number (national number, passport, family book, company record...):
        /// digits → ASCII, letters upper-cased, everything else removed, leading zeros removed.
        public static string NormalizeIdentifier(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var sb = new StringBuilder(input.Length);
            foreach (var raw in input)
            {
                var c = NormalizeChar(raw);
                if (c == '\0' || c == ' ') continue;
                if (c >= 'a' && c <= 'z') c = (char)(c - 32);
                sb.Append(c);
            }
            var s = sb.ToString().TrimStart('0');
            return s;
        }

        /// True when an identifier is long and specific enough to be used for matching
        /// (avoids matching placeholders like "0", "لا يوجد", "-", "1").
        public static bool IsUsableIdentifier(string normalizedIdentifier)
        {
            if (string.IsNullOrEmpty(normalizedIdentifier) || normalizedIdentifier.Length < 4) return false;
            // reject placeholders made of a single repeated character (e.g. 1111111, 0000)
            var first = normalizedIdentifier[0];
            foreach (var c in normalizedIdentifier)
            {
                if (c != first) return true;
            }
            return false;
        }

        /// Search terms typed by the user → normalized tokens (spaces separate terms).
        public static List<string> SearchTerms(string input)
        {
            var normalized = Normalize(input);
            var terms = new List<string>();
            if (normalized.Length == 0) return terms;
            foreach (var t in normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                terms.Add(t);
            }
            return terms;
        }

        /// Truncate to the stored column size.
        public static string ForStorage(string value)
        {
            if (value == null) return null;
            return value.Length <= MaxStoredLength ? value : value.Substring(0, MaxStoredLength);
        }

        /// Damerau-Levenshtein distance capped at maxDistance+1 (fast early exit).
        public static int EditDistance(string a, string b, int maxDistance)
        {
            if (a == b) return 0;
            if (a == null || b == null) return maxDistance + 1;
            if (Math.Abs(a.Length - b.Length) > maxDistance) return maxDistance + 1;

            var n = a.Length;
            var m = b.Length;
            var prevPrev = new int[m + 1];
            var prev = new int[m + 1];
            var cur = new int[m + 1];
            for (var j = 0; j <= m; j++) prev[j] = j;

            for (var i = 1; i <= n; i++)
            {
                cur[0] = i;
                var rowMin = cur[0];
                for (var j = 1; j <= m; j++)
                {
                    var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    var v = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    {
                        v = Math.Min(v, prevPrev[j - 2] + 1);
                    }
                    cur[j] = v;
                    if (v < rowMin) rowMin = v;
                }
                if (rowMin > maxDistance) return maxDistance + 1;
                var tmp = prevPrev; prevPrev = prev; prev = cur; cur = tmp;
            }
            return prev[m];
        }
    }
}
