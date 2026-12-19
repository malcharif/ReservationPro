using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using ReservationPro.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {

        }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // - - - PERFORMANCE indexes - - -
            modelBuilder.Entity<BankCustomer>().HasIndex(c => c.FuzzyMatched).HasFilter("[FuzzyMatched] = 0").HasDatabaseName("IX_BankCustomers_NotMatched");
            modelBuilder.Entity<SyncLog>().HasIndex(l => l.StartedAt).HasDatabaseName("IX_SyncLogs_StartedAt");
            modelBuilder.Entity<SyncLog>().HasIndex(l => new { l.Status, l.Resolved }).HasDatabaseName("IX_SyncLogs_Status");
            modelBuilder.Entity<ExecutedDecision>().HasIndex(d => d.ProvisionallySeizedEntityOriginalId);

            // seed city data
            modelBuilder.Entity<CityTbl>().HasData(
                new CityTbl
                {
                    CityID = 1,
                    CityName = "Damascus"
                },
                new CityTbl
                {
                    CityID = 2,
                    CityName = "Aleppo"
                },
                new CityTbl
                {
                    CityID = 3,
                    CityName = "Homs"
                },
                new CityTbl
                {
                    CityID = 4,
                    CityName = "Hama"
                },
                new CityTbl
                {
                    CityID = 5,
                    CityName = "Tartous"
                },
                new CityTbl
                {
                    CityID = 6,
                    CityName = "Lattakia"
                }
            );

            // seed branch data
            modelBuilder.Entity<BranchesTbl>().HasData(
                new BranchesTbl
                {
                    BranchID = 1,
                    BranchName = "Abu Romaneh Branch",
                    CityID = 1
                },
                new BranchesTbl
                {
                    BranchID = 2,
                    BranchName = "Bagdad Branch",
                    CityID = 1
                },
                new BranchesTbl
                {
                    BranchID = 3,
                    BranchName = "Abbassien Branch",
                    CityID = 1
                },
                new BranchesTbl
                {
                    BranchID = 4,
                    BranchName = "Jaramana Branch",
                    CityID = 1
                },
                new BranchesTbl
                {
                    BranchID = 5,
                    BranchName = "Faisal Branch",
                    CityID = 2
                },
                new BranchesTbl
                {
                    BranchID = 6,
                    BranchName = "Aziezeh Branch",
                    CityID = 2
                },
                new BranchesTbl
                {
                    BranchID = 7,
                    BranchName = "Baroun Branch",
                    CityID = 2
                },
                new BranchesTbl
                {
                    BranchID = 8,
                    BranchName = "Homs Branch",
                    CityID = 3
                },
                new BranchesTbl
                {
                    BranchID = 9,
                    BranchName = "HQ Branch",
                    CityID = 1
                }
            );
        }

        // TODO remove `SequesterFileLogs` after publishing to production. This is kept for older version of production.
        public DbSet<SequesterFileLog> SequesterFileLogs { get; set; }
        public DbSet<ExecutedDecision> ExecutedDecisions { get; set; }
        public DbSet<BranchesTbl> BranchesTbls { get; set; }
        public DbSet<CityTbl> CityTbls { get; set; }
        public DbSet<BankCustomer> BankCustomers { get; set; }
        public DbSet<FuzzyMatchedCustomer> FuzzyMatchedCustomers { get; set; }
        public DbSet<FuzzyMatchingLog> FuzzyMatchingLogs { get; set; }
        public DbSet<SyncLog> SyncLogs { get; set; }
    }
}
