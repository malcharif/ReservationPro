using ReservationPro.Search;
using Xunit;

namespace ReservationPro.Tests
{
    public class ArabicNormalizerTests
    {
        [Theory]
        [InlineData("أحمد", "احمد")]
        [InlineData("إبراهيم", "ابراهيم")]
        [InlineData("آمنة", "امنه")]
        [InlineData("مُحَمَّد", "محمد")]
        [InlineData("مصطفى", "مصطفي")]
        [InlineData("فاطمة", "فاطمه")]
        [InlineData("مؤيد", "مويد")]
        [InlineData("هائل", "هايل")]
        [InlineData("علاء", "علا")]
        [InlineData("محـــمد", "محمد")]
        [InlineData("  أحمد   محمد  ", "احمد محمد")]
        [InlineData("١٢٣/٢٠١٩", "123 2019")]
        [InlineData("۱۲۳", "123")]
        [InlineData("ABC-def", "abc def")]
        public void Normalize_handles_spelling_variants(string input, string expected)
        {
            Assert.Equal(expected, ArabicNormalizer.Normalize(input));
        }

        [Fact]
        public void Compact_removes_spaces()
        {
            Assert.Equal("عبدالله", ArabicNormalizer.Normalize("عبد الله", compact: true));
            Assert.Equal(ArabicNormalizer.Normalize("عبدالله", compact: true), ArabicNormalizer.Normalize("عبد  الله", compact: true));
        }

        [Fact]
        public void Typed_prefix_is_found_in_normalized_name()
        {
            // the user's example: typing "احم" must find "أحمد"
            var stored = ArabicNormalizer.Normalize("أحمد", compact: true);
            var typed = ArabicNormalizer.Normalize("احم", compact: true);
            Assert.Contains(typed, stored);
            // and the reverse spelling too
            Assert.Contains(ArabicNormalizer.Normalize("أحم", compact: true), ArabicNormalizer.Normalize("احمد", compact: true));
        }

        [Fact]
        public void Name_tokens_join_compound_names_and_drop_ibn()
        {
            Assert.Equal(new[] { "عبدالرحمن", "محمد" }, ArabicNormalizer.NameTokens("عبد الرحمن بن محمد"));
            Assert.Equal(new[] { "محمد", "ابوزيد" }, ArabicNormalizer.NameTokens("محمد أبو زيد"));
        }

        [Theory]
        [InlineData("01010248885", "1010248885")]
        [InlineData("٠١٠١٠٢٤٨٨٨٥", "1010248885")]
        [InlineData("010-102 48885", "1010248885")]
        [InlineData("n 12345", "N12345")]
        public void Identifiers_are_normalized(string input, string expected)
        {
            Assert.Equal(expected, ArabicNormalizer.NormalizeIdentifier(input));
        }

        [Theory]
        [InlineData("0", false)]
        [InlineData("لا يوجد", false)]
        [InlineData("111111", false)]
        [InlineData("1010248885", true)]
        public void Placeholder_identifiers_are_not_usable(string input, bool usable)
        {
            Assert.Equal(usable, ReservationPro.Matching.NameMatcher.IsMatchableIdentifier(ArabicNormalizer.NormalizeIdentifier(input), 3));
        }

        [Theory]
        [InlineData("محمد", "محمد", 0)]
        [InlineData("الحلبي", "الحلبى", 0)]
        [InlineData("عثمان", "عتمان", 1)]
        [InlineData("سليمان", "سلمان", 1)]
        [InlineData("ab", "ba", 1)]
        public void Edit_distance(string a, string b, int expected)
        {
            Assert.Equal(expected, ArabicNormalizer.EditDistance(ArabicNormalizer.Normalize(a), ArabicNormalizer.Normalize(b), 3));
        }

        [Fact]
        public void Decision_numbers_key()
        {
            var key = SearchIndexer.BuildDecisionNumbers("406/2019", null, "٤٠٦");
            Assert.Equal("|4062019||406|", key);
        }
    }
}
