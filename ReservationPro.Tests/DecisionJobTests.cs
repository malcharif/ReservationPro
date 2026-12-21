using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReservationPro.Parser;
using Xunit;

namespace ReservationPro.Tests
{
    public class DecisionJobTests
    {
        // Admin pages refresh every 5 s while a long scan adds results: reading must never throw.
        [Fact]
        public void Reading_while_the_job_adds_results_does_not_throw()
        {
            var job = new DecisionJob();
            const int n = 20000;
            var done = 0;
            var writer = Task.Run(() =>
            {
                for (var i = 0; i < n; i++)
                {
                    job.AddResult(new ImportResult { FilePath = "f" + i + ".txt", Status = i % 3 == 0 ? ImportStatus.Imported : ImportStatus.AlreadyImported, Parsed = 2, Inserted = 1, SkippedExisting = 1 });
                }
                Volatile.Write(ref done, 1);
            });
            while (Volatile.Read(ref done) == 0)
            {
                _ = job.Inserted + job.AddedDetails + job.SkippedExisting + job.Parsed;
                _ = job.ResultsForDisplay(300).Count;
                _ = job.Results.Count;
            }
            writer.Wait();
            Assert.Equal(n, job.ResultsCount);
            Assert.Equal(n, job.Inserted);
            Assert.Equal(2L * n, job.Parsed);
            Assert.Equal(300, job.ResultsForDisplay(300).Count);
            Assert.All(job.ResultsForDisplay(300).Take(10), r => Assert.Equal(ImportStatus.Imported, r.Status));
        }

        [Fact]
        public async Task A_file_deleted_before_it_is_read_is_not_a_failure()
        {
            var importer = new DecisionImporter(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
            var r = await importer.ImportFileAsync(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "missing_" + System.Guid.NewGuid() + ".txt"), "scan:test", false, CancellationToken.None);
            Assert.Equal(ImportStatus.Missing, r.Status);
        }
    }
}
