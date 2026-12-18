using System.Collections.Generic;
using System.Linq;
using ReservationPro.Matching;
using Xunit;

namespace ReservationPro.Tests
{
    public class NameMatcherTests
    {
        private static CustomerRecord C(string number, string name, string father = null, string national = null, string doc = null, string company = null, string category = null)
            => new CustomerRecord { AgentNumber = number, BasicFileNumber = "B" + number, AgentName = name, FatherName = father, NationalNumber = national, DocumentNumber = doc, TemporaryCardNumber = doc, CompanyName = company, AgentCategory = category };

        private static DecisionPersonRecord P(string first, string father, string last, string national = null)
            => new DecisionPersonRecord { OriginalPersonId = 1, FirstName = first, FatherName = father, LastName = last, NationalNumber = national };

        private static List<string> Match(NameMatcher m, DecisionPersonRecord p) => m.MatchPerson(p).Select(h => h.Customer.AgentNumber).OrderBy(x => x).ToList();

        [Fact]
        public void Hamza_and_ta_marbuta_variants_match()
        {
            var m = new NameMatcher(new[] { C("1", "احمد اسامه الحلبى") });
            Assert.Equal(new[] { "1" }, Match(m, P("أحمد", "أسامة", "الحلبي")));
        }

        [Fact]
        public void Extra_grandfather_name_does_not_prevent_match()
        {
            var m = new NameMatcher(new[] { C("1", "احمد محمد خالد الحلبي") });
            Assert.Equal(new[] { "1" }, Match(m, P("احمد", "محمد", "الحلبي")));
        }

        [Fact]
        public void Rotated_names_of_different_people_do_not_match()
        {
            // customer "سالم" son of "احمد" vs decision "احمد" son of "علي" from family "سالم"
            var m = new NameMatcher(new[] { C("1", "سالم احمد علي", father: "احمد") });
            Assert.Empty(Match(m, P("احمد", "علي", "سالم")));
        }

        [Fact]
        public void One_letter_different_father_names_are_different_people()
        {
            var m = new NameMatcher(new[] { C("1", "محمد ايمن محمد يحيى", father: "محمد") });
            Assert.Empty(Match(m, P("محمد", "محمود", "يحيى")));
        }

        [Fact]
        public void One_generic_company_word_is_not_enough()
        {
            var m = new NameMatcher(new[]
            {
                C("1", "الشركة الوطنية المتحدة للصناعة", category: "شركات"), C("2", "شركة المتحدة للنقل", category: "شركات"),
                C("3", "شركة المتحدة للسياحة", category: "شركات"), C("4", "المتحدة للاستيراد", category: "شركات"), C("5", "شركة المتحدة للغذائيات", category: "شركات"),
            });
            Assert.Empty(m.MatchCompany(new DecisionCompanyRecord { Name = "شركة المتحدة للتجارة" }));
        }

        [Fact]
        public void Compound_names_written_attached_or_detached_match()
        {
            var m = new NameMatcher(new[] { C("1", "عبدالله محمد ابوزيد") });
            Assert.Equal(new[] { "1" }, Match(m, P("عبد الله", "محمد", "أبو زيد")));
        }

        [Fact]
        public void Definite_article_is_optional_in_family_name()
        {
            var m = new NameMatcher(new[] { C("1", "سامر خالد حلبي") });
            Assert.Equal(new[] { "1" }, Match(m, P("سامر", "خالد", "الحلبي")));
        }

        [Fact]
        public void One_letter_typo_on_long_words_matches()
        {
            var m = new NameMatcher(new[] { C("1", "عتمان خالد الشيخاني") });
            Assert.Equal(new[] { "1" }, Match(m, P("عثمان", "خالد", "الشيخاني")));
        }

        [Fact]
        public void Different_explicit_father_name_is_not_a_name_match()
        {
            var m = new NameMatcher(new[] { C("1", "محمد الحلبي", father: "خالد") });
            Assert.Empty(Match(m, P("محمد", "احمد", "الحلبي")));
        }

        [Theory]
        [InlineData("سلمى اسحق الكاتب", "اسحق", "سلمى", "اسحاق", "الكاتب")]
        [InlineData("نبيل ديب السالم", "ديب", "نبيل", "ديبو", "السالم")]
        [InlineData("ريم عبد القادر الناصر", "نادر", "ريم", "عبد القادر", "الناصر")]
        public void Father_spelling_variants_are_not_conflicts(string name, string father, string first, string decisionFather, string last)
        {
            var m = new NameMatcher(new[] { C("1", name, father: father) });
            Assert.Equal(new[] { "1" }, Match(m, P(first, decisionFather, last)));
        }

        [Theory]
        [InlineData("عمر احمد الكاتب", "عمر", "محمد", "عمر")]          // words present but in the wrong places
        [InlineData("علي حسين السالم", "حسين", "علي", "العلي")]      // first/father swapped, other family
        [InlineData("سالم حسن سالم", "عبد الكريم", "سالم حسن", "الحاج ناصر")]
        [InlineData("شركة النور للتجارة المحدودة المسؤولية", "محمد", "احمد", "النور")]
        public void Same_words_in_other_positions_are_not_a_match(string name, string first, string father, string last)
        {
            var m = new NameMatcher(new[] { C("1", name) });
            Assert.Empty(Match(m, P(first, father, last)));
        }

        [Theory]
        [InlineData("سامي يعقوب النجار و/أو فادي جورج الحداد", "فادي", "جورج", "الحداد")]
        [InlineData("سامي يعقوب النجار و فادي جورج الحداد", "سامي", "يعقوب", "النجار")]
        [InlineData("د . محمد احمد السالم", "محمد", "احمد", "السالم")]
        [InlineData("محمد يحيى الناصر / مؤسسة النور للاستيراد", "محمد", "يحيى", "الناصر")]
        public void Joint_holders_titles_and_trade_names_still_match(string name, string first, string father, string last)
        {
            var m = new NameMatcher(new[] { C("1", name) });
            Assert.Equal(new[] { "1" }, Match(m, P(first, father, last)));
        }

        [Theory]
        [InlineData("سامي يعقوب النجار وفادي جورج الحداد", "فادي", "جورج", "الحداد")]
        [InlineData("مؤسسة النور للتجارة لصاحبها كريم كريم", "كريم", "سالم", "كريم")]
        [InlineData("شركة نبيل الكاتب وسامر الحداد / النور للتجارة", "سامر", "جورج", "الحداد")]
        [InlineData("فادي الحداد بن جورج", "فادي", "جورج", "الحداد")]
        [InlineData("احمد محمد وسيم الحسن", "احمد", "محمد وسيم", "الحسن")]
        public void Owners_partners_and_bin_forms_match(string name, string first, string father, string last)
        {
            var m = new NameMatcher(new[] { C("1", name) });
            Assert.Equal(new[] { "1" }, Match(m, P(first, father, last)));
        }

        [Fact]
        public void Family_name_starting_with_waw_is_not_split()
        {
            var m = new NameMatcher(new[] { C("1", "علي محمود وطفه", father: "محمود") });
            Assert.Empty(Match(m, P("علي", "محمود", "العلي")));
            Assert.Equal(new[] { "1" }, Match(m, P("علي", "محمود", "وطفة")));
        }

        [Fact]
        public void Missing_father_on_customer_side_still_matches()
        {
            var m = new NameMatcher(new[] { C("1", "محمد الحلبي") });
            Assert.Equal(new[] { "1" }, Match(m, P("محمد", "احمد", "الحلبي")));
        }

        [Fact]
        public void Customer_name_contained_in_decision_name_matches_like_old_partial_ratio()
        {
            // old SQL PartialRatio matched "معتز نذير" inside "معتز نذير نعيم مدني"
            var m = new NameMatcher(new[] { C("1", "معتز نذير") });
            Assert.Equal(new[] { "1" }, Match(m, P("معتز", "نذير", "نعيم مدني")));
        }

        [Fact]
        public void Different_people_do_not_match()
        {
            var m = new NameMatcher(new[] { C("1", "خالد سمير العلي"), C("2", "احمد سمير العلي") });
            Assert.Empty(Match(m, P("محمد", "سمير", "الحلبي")));
        }

        [Fact]
        public void National_number_matches_even_with_leading_zero_lost_and_arabic_digits()
        {
            var m = new NameMatcher(new[] { C("1", "اسم مختلف تماما", national: "1010248885") });
            var hits = m.MatchPerson(P("معتز", "نذير", "نعيم مدني", national: "٠١٠١٠٢٤٨٨٨٥"));
            var hit = Assert.Single(hits);
            Assert.True(hit.Kind.HasFlag(MatchKind.NationalNumber));
            Assert.Equal(100, hit.Score);
        }

        [Fact]
        public void Placeholder_numbers_never_match()
        {
            var m = new NameMatcher(new[] { C("1", "اسم", national: "0"), C("2", "اسم", national: "لا يوجد") });
            Assert.Empty(m.MatchPerson(P("س", "ص", "ع", national: "0")));
            Assert.Empty(m.MatchPerson(P("س", "ص", "ع", national: "لا يوجد")));
        }

        [Fact]
        public void Companies_match_ignoring_legal_form_words()
        {
            var m = new NameMatcher(new[] { C("1", "شركة النور للتجارة والصناعة المحدودة المسؤولية", company: "شركة النور للتجارة والصناعة المحدودة المسؤولية") });
            var hits = m.MatchCompany(new DecisionCompanyRecord { OriginalLegalPersonId = 5, Name = "شركه النور والصناعه" });
            Assert.Single(hits);
        }

        [Fact]
        public void Single_generic_company_word_does_not_match_individuals()
        {
            var m = new NameMatcher(new[] { C("1", "محمد النور") });
            Assert.Empty(m.MatchCompany(new DecisionCompanyRecord { Name = "شركة النور" }));
        }

        [Fact]
        public void Scales_to_many_customers()
        {
            var customers = new List<CustomerRecord>();
            string[] first = { "محمد", "احمد", "خالد", "سامر", "علي", "حسن", "عمر", "يوسف", "ابراهيم", "مصطفى" };
            string[] last = { "الحلبي", "الشامي", "العلي", "الحسن", "المصري", "الخطيب", "النجار", "الحداد", "السيد", "العمر" };
            var n = 0;
            for (var a = 0; a < 10; a++)
                for (var b = 0; b < 10; b++)
                    for (var c = 0; c < 10; c++)
                        for (var k = 0; k < 20; k++)
                            customers.Add(C((n++).ToString(), $"{first[a]} {first[b]} {last[c]} {k}"));
            var m = new NameMatcher(customers);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var total = 0;
            for (var i = 0; i < 2000; i++)
            {
                total += m.MatchPerson(P(first[i % 10], first[(i / 10) % 10], last[(i / 100) % 10])).Count;
            }
            sw.Stop();
            Assert.True(total > 0);
            Assert.True(sw.ElapsedMilliseconds < 20000, $"too slow: {sw.ElapsedMilliseconds} ms");
        }
    }
}
