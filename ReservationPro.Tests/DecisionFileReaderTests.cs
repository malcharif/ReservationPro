using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ReservationPro.Converters;
using ReservationPro.Models;
using ReservationPro.Parser;
using ReservationPro.Search;
using Xunit;

namespace ReservationPro.Tests
{
    public class DecisionFileReaderTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "rp-tests-" + Guid.NewGuid().ToString("N"));

        public DecisionFileReaderTests()
        {
            Directory.CreateDirectory(_dir);
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch { }
        }

        private const string Sample = "[{\"id\":140239,\"number\":\"1669 بدائي تنفيذ دمشق 2019\",\"date\":\"2019-12-22 00:00 AM EST\",\"folderNo\":\"1669\",\"insertDate\":\"2020-01-07 14:53 PM EST\"," +
            "\"desisionSequesterDetails\":[{\"id\":545739,\"sequesterDetail\":{\"id\":345005,\"person\":{\"id\":345005,\"nationalNo\":\"01010248885\",\"firstName\":\"معتز\",\"lastName\":\"نعيم مدني\",\"fatherName\":\"نذير\",\"motherName\":\"عائده\",\"birthDate\":\"1972-05-01 00:00 AM EDT\",\"passports\":[{\"id\":79308,\"passportNumber\":\"\"}]}}}]}," +
            "{\"id\":140507,\"number\":\"406/2019\",\"date\":\"2019-12-04 00:00 AM EST\",\"desisionSequesterDetails\":[]}]";

        private string Write(string name, byte[] bytes)
        {
            var p = Path.Combine(_dir, name);
            File.WriteAllBytes(p, bytes);
            return p;
        }

        private static async Task<List<ProvisionallySeizedEntity>> ReadAll(string path)
        {
            var list = new List<ProvisionallySeizedEntity>();
            await foreach (var e in DecisionFileReader.ReadAsync(path)) list.Add(e);
            return list;
        }

        [Fact]
        public async Task Reads_utf8_file()
        {
            var path = Write("a.txt", Encoding.UTF8.GetBytes(Sample));
            Assert.Equal(DecisionFileContent.Array, DecisionFileReader.Inspect(path, out _));
            var items = await ReadAll(path);
            Assert.Equal(2, items.Count);
            Assert.Equal(140239, items[0].ProvisionallySeizedEntityOriginalId);
            var person = items[0].DesisionRequesterDetails.Single().RequesterDetail.Person;
            Assert.Equal("معتز", person.FirstName);
            Assert.Equal(new DateTimeOffset(2019, 12, 22, 0, 0, 0, TimeSpan.Zero), items[0].Date);
            Assert.Equal(new DateTimeOffset(2020, 1, 7, 14, 53, 0, TimeSpan.Zero), items[0].InsertDate);
            Assert.Equal(new DateTimeOffset(1972, 5, 1, 0, 0, 0, TimeSpan.Zero), person.BirthDate);
        }

        [Fact]
        public async Task Reads_utf8_with_bom_and_invalid_bytes()
        {
            var bytes = new List<byte> { 0xEF, 0xBB, 0xBF };
            var body = Encoding.UTF8.GetBytes(Sample.Replace("دمشق", "دمشق\u0001"));
            bytes.AddRange(body);
            // corrupt one byte inside a string value
            var idx = Array.IndexOf(bytes.ToArray(), (byte)0x01);
            bytes[idx] = 0xFF;
            var path = Write("bom.txt", bytes.ToArray());
            var items = await ReadAll(path);
            Assert.Equal(2, items.Count);
        }

        [Fact]
        public async Task Reads_windows_1256_file()
        {
            var path = Write("ansi.txt", Encoding.GetEncoding(1256).GetBytes(Sample));
            var items = await ReadAll(path);
            Assert.Equal("معتز", items[0].DesisionRequesterDetails.Single().RequesterDetail.Person.FirstName);
        }

        [Theory]
        [InlineData("null")]
        [InlineData("")]
        [InlineData("   \r\n")]
        [InlineData("[]")]
        [InlineData("[ \n ]")]
        public void Empty_responses_are_recognized(string content)
        {
            var path = Write("empty.txt", Encoding.UTF8.GetBytes(content));
            Assert.Equal(DecisionFileContent.Empty, DecisionFileReader.Inspect(path, out _));
        }

        [Theory]
        [InlineData("<html><body>Error 500</body></html>")]
        [InlineData("{\"error\":\"unauthorized\"}")]
        public void Error_pages_are_invalid(string content)
        {
            var path = Write("bad.txt", Encoding.UTF8.GetBytes(content));
            Assert.Equal(DecisionFileContent.Invalid, DecisionFileReader.Inspect(path, out _));
        }

        [Fact]
        public async Task Truncated_file_throws_after_returning_complete_items()
        {
            var path = Write("trunc.txt", Encoding.UTF8.GetBytes(Sample.Substring(0, Sample.Length - 30)));
            var list = new List<ProvisionallySeizedEntity>();
            await Assert.ThrowsAnyAsync<Exception>(async () =>
            {
                await foreach (var e in DecisionFileReader.ReadAsync(path)) list.Add(e);
            });
            Assert.Single(list);
        }

        [Theory]
        [InlineData("2019-12-22 00:00 AM EST", 2019, 12, 22, 0, 0)]
        [InlineData("2020-01-07 14:53 PM EST", 2020, 1, 7, 14, 53)]
        [InlineData("2020-01-07 02:53 PM EET", 2020, 1, 7, 14, 53)]
        [InlineData("2020-01-07 12:10 AM EET", 2020, 1, 7, 0, 10)]
        [InlineData("2020-01-07 09:10 م", 2020, 1, 7, 21, 10)]
        [InlineData("2020-01-07", 2020, 1, 7, 0, 0)]
        public void Server_dates_are_parsed_without_shifting_the_day(string input, int y, int mo, int d, int h, int mi)
        {
            Assert.Equal(new DateTimeOffset(y, mo, d, h, mi, 0, TimeSpan.Zero), SKBTimeZoneConverter.ConvertServerDateTimeStringToUTCDateTime(input));
        }

        [Theory]
        [InlineData("garbage")]
        [InlineData("2020-13-45 00:00 AM EST")]
        public void Bad_dates_become_null_instead_of_now(string input)
        {
            Assert.Null(SKBTimeZoneConverter.ConvertServerDateTimeStringToUTCDateTime(input));
        }

        /// Runs against the real decision files when RP_SAMPLE_DIR points at a folder of them
        /// (they contain personal data and are never committed).
        [Fact]
        public async Task Real_sample_files_parse_completely()
        {
            var dir = Environment.GetEnvironmentVariable("RP_SAMPLE_DIR");
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

            foreach (var file in Directory.GetFiles(dir, "*.txt", SearchOption.AllDirectories))
            {
                var kind = DecisionFileReader.Inspect(file, out _);
                if (kind != DecisionFileContent.Array) continue;
                var count = 0;
                var persons = 0;
                await foreach (var e in DecisionFileReader.ReadAsync(file))
                {
                    count++;
                    Assert.NotNull(e.ProvisionallySeizedEntityOriginalId);
                    SearchIndexer.ApplyDeep(e);
                    persons += SearchIndexer.PersonsOf(e).Count();
                }
                Assert.True(count > 0, file);
                Console.WriteLine($"{Path.GetFileName(file)}: {count} decisions, {persons} persons");
            }
        }
    }
}
