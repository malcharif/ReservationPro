using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace ReservationPro.Models
{
    /// <summary>
    /// The bank runs SQL Server 2014 (compatibility level 120). EF Core 10 otherwise assumes a recent SQL Server and
    /// generates OPENJSON (2016+) for list.Contains(...), TRIM / CONCAT_WS (2017+) etc. Every context uses this level.
    /// Override with SKBApp:SqlCompatibilityLevel (e.g. 130 for SQL Server 2016) after a database upgrade.
    /// </summary>
    public static class SqlCompat
    {
        public static int Level { get; private set; } = 120;

        public static void Configure(IConfiguration configuration)
        {
            if (int.TryParse(configuration?["SKBApp:SqlCompatibilityLevel"], out var level) && level >= 100) Level = level;
        }

        public static SqlServerDbContextOptionsBuilder Apply(this SqlServerDbContextOptionsBuilder options)
            => options.UseCompatibilityLevel(Level);
    }
}
