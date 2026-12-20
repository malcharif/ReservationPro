using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReservationPro.Migrations.DataDb
{
    /// <inheritdoc />
    public partial class Dec2026SearchImportMatching : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumnIfMissing("SequesterFileLogs", "Source", "nvarchar(50) NULL");
            migrationBuilder.AddColumnIfMissing("SequesterFileLogs", "FilePath", "nvarchar(1000) NULL");
            migrationBuilder.AddColumnIfMissing("SequesterFileLogs", "ImportAttempts", "int NOT NULL CONSTRAINT [DF_SequesterFileLogs_ImportAttempts] DEFAULT 0");
            migrationBuilder.AddColumnIfMissing("SequesterFileLogs", "SkippedExistingCount", "bigint NOT NULL CONSTRAINT [DF_SequesterFileLogs_SkippedExistingCount] DEFAULT 0");
            migrationBuilder.AddColumnIfMissing("SequesterFileLogs", "AddedDetailsCount", "bigint NOT NULL CONSTRAINT [DF_SequesterFileLogs_AddedDetailsCount] DEFAULT 0");
            migrationBuilder.AddColumnIfMissing("SequesterFileLogs", "LastError", "nvarchar(2000) NULL");
            migrationBuilder.AddColumnIfMissing("Person", "SearchFullName", "nvarchar(400) NULL");
            migrationBuilder.AddColumnIfMissing("Person", "SearchFullNameCompact", "nvarchar(400) NULL");
            migrationBuilder.AddColumnIfMissing("Person", "SearchFirstName", "nvarchar(200) NULL");
            migrationBuilder.AddColumnIfMissing("Person", "SearchFatherName", "nvarchar(200) NULL");
            migrationBuilder.AddColumnIfMissing("Person", "SearchLastName", "nvarchar(200) NULL");
            migrationBuilder.AddColumnIfMissing("Person", "SearchMotherName", "nvarchar(200) NULL");
            migrationBuilder.AddColumnIfMissing("Person", "SearchNationalNumber", "nvarchar(200) NULL");
            migrationBuilder.AddColumnIfMissing("Person", "SearchIndexVersion", "tinyint NULL");
            migrationBuilder.AddColumnIfMissing("LegalPeople", "SearchName", "nvarchar(400) NULL");
            migrationBuilder.AddColumnIfMissing("LegalPeople", "SearchNameCompact", "nvarchar(400) NULL");
            migrationBuilder.AddColumnIfMissing("LegalPeople", "SearchIndexVersion", "tinyint NULL");
            migrationBuilder.AddColumnIfMissing("provisionallySeizedEntities", "SearchNumbers", "nvarchar(400) NULL");
            migrationBuilder.AddColumnIfMissing("provisionallySeizedEntities", "SearchIndexVersion", "tinyint NULL");
            // exists in production (added by hand in 2021) but was never in a DataDb migration
            migrationBuilder.AddColumnIfMissing("Person", "FirstLastName", "AS LTRIM(RTRIM(CONCAT(FirstName, Space(1), LastName))) PERSISTED" /* CONCAT_WS needs SQL Server 2017; the bank runs 2014 */);

            // importer: "is this decision / detail already in the DB?" (was a table scan per decision)
            migrationBuilder.CreateIndexIfMissing("IX_provisionallySeizedEntities_ProvisionallySeizedEntityOriginalId", "provisionallySeizedEntities", "[ProvisionallySeizedEntityOriginalId]");
            migrationBuilder.CreateIndexIfMissing("IX_DesisionSequesterDetailsElements_OriginalDesisionSequesterDetailsElementId", "DesisionSequesterDetailsElements", "[OriginalDesisionSequesterDetailsElementId]");
            migrationBuilder.CreateIndexIfMissing("IX_Person_OriginalPersonId", "Person", "[OriginalPersonId]");
            // matcher: rows not matched yet
            migrationBuilder.CreateIndexIfMissing("IX_Person_NotMatched", "Person", "[FuzzyMatched]", "[FuzzyMatched] = 0");
            migrationBuilder.CreateIndexIfMissing("IX_Passports_NotMatched", "Passports", "[FuzzyMatched]", "[FuzzyMatched] = 0");
            migrationBuilder.CreateIndexIfMissing("IX_LegalPeople_NotMatched", "LegalPeople", "[FuzzyMatched]", "[FuzzyMatched] = 0");
            // search
            migrationBuilder.CreateIndexIfMissing("IX_Person_SearchFullNameCompact", "Person", "[SearchFullNameCompact]");
            migrationBuilder.CreateIndexIfMissing("IX_Person_SearchNationalNumber", "Person", "[SearchNationalNumber]");
            migrationBuilder.CreateIndexIfMissing("IX_LegalPeople_SearchNameCompact", "LegalPeople", "[SearchNameCompact]");
            migrationBuilder.CreateIndexIfMissing("IX_provisionallySeizedEntities_SearchNumbers", "provisionallySeizedEntities", "[SearchNumbers]");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndexIfExists("IX_provisionallySeizedEntities_SearchNumbers", "provisionallySeizedEntities");
            migrationBuilder.DropIndexIfExists("IX_LegalPeople_SearchNameCompact", "LegalPeople");
            migrationBuilder.DropIndexIfExists("IX_Person_SearchNationalNumber", "Person");
            migrationBuilder.DropIndexIfExists("IX_Person_SearchFullNameCompact", "Person");
            migrationBuilder.DropIndexIfExists("IX_LegalPeople_NotMatched", "LegalPeople");
            migrationBuilder.DropIndexIfExists("IX_Passports_NotMatched", "Passports");
            migrationBuilder.DropIndexIfExists("IX_Person_NotMatched", "Person");
            migrationBuilder.DropIndexIfExists("IX_Person_OriginalPersonId", "Person");
            migrationBuilder.DropIndexIfExists("IX_DesisionSequesterDetailsElements_OriginalDesisionSequesterDetailsElementId", "DesisionSequesterDetailsElements");
            migrationBuilder.DropIndexIfExists("IX_provisionallySeizedEntities_ProvisionallySeizedEntityOriginalId", "provisionallySeizedEntities");
            migrationBuilder.DropColumnIfExists("provisionallySeizedEntities", "SearchNumbers");
            migrationBuilder.DropColumnIfExists("provisionallySeizedEntities", "SearchIndexVersion");
            migrationBuilder.DropColumnIfExists("LegalPeople", "SearchName");
            migrationBuilder.DropColumnIfExists("LegalPeople", "SearchNameCompact");
            migrationBuilder.DropColumnIfExists("LegalPeople", "SearchIndexVersion");
            migrationBuilder.DropColumnIfExists("Person", "SearchFullName");
            migrationBuilder.DropColumnIfExists("Person", "SearchFullNameCompact");
            migrationBuilder.DropColumnIfExists("Person", "SearchFirstName");
            migrationBuilder.DropColumnIfExists("Person", "SearchFatherName");
            migrationBuilder.DropColumnIfExists("Person", "SearchLastName");
            migrationBuilder.DropColumnIfExists("Person", "SearchMotherName");
            migrationBuilder.DropColumnIfExists("Person", "SearchNationalNumber");
            migrationBuilder.DropColumnIfExists("Person", "SearchIndexVersion");
            // SequesterFileLogs columns have DEFAULT constraints
            migrationBuilder.Sql("IF OBJECT_ID(N'[DF_SequesterFileLogs_ImportAttempts]') IS NOT NULL ALTER TABLE [dbo].[SequesterFileLogs] DROP CONSTRAINT [DF_SequesterFileLogs_ImportAttempts];");
            migrationBuilder.Sql("IF OBJECT_ID(N'[DF_SequesterFileLogs_SkippedExistingCount]') IS NOT NULL ALTER TABLE [dbo].[SequesterFileLogs] DROP CONSTRAINT [DF_SequesterFileLogs_SkippedExistingCount];");
            migrationBuilder.Sql("IF OBJECT_ID(N'[DF_SequesterFileLogs_AddedDetailsCount]') IS NOT NULL ALTER TABLE [dbo].[SequesterFileLogs] DROP CONSTRAINT [DF_SequesterFileLogs_AddedDetailsCount];");
            migrationBuilder.DropColumnIfExists("SequesterFileLogs", "Source");
            migrationBuilder.DropColumnIfExists("SequesterFileLogs", "FilePath");
            migrationBuilder.DropColumnIfExists("SequesterFileLogs", "ImportAttempts");
            migrationBuilder.DropColumnIfExists("SequesterFileLogs", "SkippedExistingCount");
            migrationBuilder.DropColumnIfExists("SequesterFileLogs", "AddedDetailsCount");
            migrationBuilder.DropColumnIfExists("SequesterFileLogs", "LastError");
        }
    }
}
