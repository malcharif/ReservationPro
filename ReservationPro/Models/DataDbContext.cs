using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ReservationPro.Configuration;
using ReservationPro.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ReservationPro.Models
{
    public class DataDbContext : DbContext
    {
        public DataDbContext(DbContextOptions<DataDbContext> options):base(options)
        {

        }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Stored Computed Columns
            // https://docs.microsoft.com/en-us/ef/core/modeling/generated-properties?tabs=data-annotations#computed-columns
            // https://github.com/dotnet/efcore/issues/6682#issuecomment-609506187

            if (SKBConfiguration.isWindows)
            {
                // SQL Server
                // - CONCAT_WS separates variadic string parameters with the first separator parameter https://docs.microsoft.com/en-us/sql/t-sql/functions/concat-ws-transact-sql
                // - Space(1) is ' ' https://docs.microsoft.com/en-us/sql/t-sql/functions/space-transact-sql?view=sql-server-ver15
                //
                // 1. Person.FullName
                modelBuilder.Entity<Person>()
                .Property(p => p.FullName)
                .HasComputedColumnSql("CONCAT_WS(Space(1), FirstName, FatherName, LastName)", stored: true);

                // 2. Person.FirstLastName
                modelBuilder.Entity<Person>()
                .Property(p => p.FirstLastName)
                .HasComputedColumnSql("CONCAT_WS(Space(1), FirstName, LastName)", stored: true);
            } else
            {
                // PostgreSQL
                // - We cannot use CONCAT https://stackoverflow.com/a/60250441
                //
                // 1. FullName
                modelBuilder.Entity<Person>()
                .Property(p => p.FullName)
                .HasComputedColumnSql("\"FirstName\" || ' ' || \"FatherName\" || ' ' || \"LastName\"", stored: true);

                // 2. FirstLastName
                modelBuilder.Entity<Person>()
                .Property(p => p.FirstLastName)
                .HasComputedColumnSql("\"FirstName\" || ' ' || \"LastName\"", stored: true);
            }
            
            // - - - PERFORMANCE: indexes used by the importer, the matcher and search - - -
            // Importer: "is this decision already in the DB?" (was a full table scan per decision)
            modelBuilder.Entity<ProvisionallySeizedEntity>().HasIndex(e => e.ProvisionallySeizedEntityOriginalId);
            modelBuilder.Entity<DesisionSequesterDetailsElement>().HasIndex(e => e.OriginalDesisionSequesterDetailsElementId);
            modelBuilder.Entity<Person>().HasIndex(p => p.OriginalPersonId);
            // Matcher: only rows that were not matched yet (small filtered indexes)
            modelBuilder.Entity<Person>().HasIndex(p => p.FuzzyMatched).HasFilter("[FuzzyMatched] = 0").HasDatabaseName("IX_Person_NotMatched");
            modelBuilder.Entity<Passport>().HasIndex(p => p.FuzzyMatched).HasFilter("[FuzzyMatched] = 0").HasDatabaseName("IX_Passports_NotMatched");
            modelBuilder.Entity<LegalPerson>().HasIndex(p => p.FuzzyMatched).HasFilter("[FuzzyMatched] = 0").HasDatabaseName("IX_LegalPeople_NotMatched");
            // Search: narrow indexes so LIKE '%x%' scans a small index instead of the whole table
            modelBuilder.Entity<Person>().HasIndex(p => p.SearchFullNameCompact);
            modelBuilder.Entity<Person>().HasIndex(p => p.SearchNationalNumber);
            modelBuilder.Entity<LegalPerson>().HasIndex(p => p.SearchNameCompact);
            modelBuilder.Entity<ProvisionallySeizedEntity>().HasIndex(e => e.SearchNumbers);

        }

        /// <summary>
        /// This table containing logs of JSON/Sequester files should belong to the DataDbContext instance since we can have two DataDbContext instances (1/first and 2/second)
        /// This table does NOT belong to AppDbContext
        /// </summary>
        public DbSet<SequesterFileLog> SequesterFileLogs { get; set; }

        //public DbSet<RequesterDetail> RequesterDetail { get; set; }
        public DbSet<DesisionSequesterDetailsElement> DesisionSequesterDetailsElements { get; set; }
        public DbSet<RequesterDetail> RequesterDetail { get; set; }
        public DbSet<Person> Person { get; set; }
        public DbSet<Area> Area { get; set; }
        public DbSet<Archive> Archives { get; set; }
        public DbSet<Characterization> Characterizations { get; set; }
        public DbSet<ProvisionallySeizedEntity> provisionallySeizedEntities { get; set; }
        public DbSet<City> Cities { get; set; }
        public DbSet<EntityMap> EntityMaps { get; set; }
        public DbSet<Vehicle> Vehicles { get; set; }
        public DbSet<RealEstate> RealEstates { get; set; }
        public DbSet<LegalPerson> LegalPeople { get; set; }
        public DbSet<Region> Regions { get; set; }
        public DbSet<Passport> Passports { get; set; }
        public DbSet<Nationality> Nationalities { get; set; }
        public DbSet<IssuerSide> IssuerSides { get; set; }
        public DbSet<SideType> SideTypes { get; set; }
        public DbSet<PersonLegalPerson> PersonLegalPersons { get; set; }
    }
}
