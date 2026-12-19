using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReservationPro.Migrations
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
            migrationBuilder.AddColumnIfMissing("FuzzyMatchedCustomers", "MatchedDecisionName", "nvarchar(400) NULL");
            migrationBuilder.AddColumnIfMissing("FuzzyMatchedCustomers", "MatchedDecisionNumbers", "nvarchar(1000) NULL");
            migrationBuilder.AddColumnIfMissing("FuzzyMatchedCustomers", "MatchReason", "nvarchar(400) NULL");
            migrationBuilder.AddColumnIfMissing("FuzzyMatchedCustomers", "MatchScore", "int NULL");
            migrationBuilder.CreateIndexIfMissing("IX_BankCustomers_NotMatched", "BankCustomers", "[FuzzyMatched]", "[FuzzyMatched] = 0");
            migrationBuilder.CreateIndexIfMissing("IX_ExecutedDecisions_ProvisionallySeizedEntityOriginalId", "ExecutedDecisions", "[ProvisionallySeizedEntityOriginalId]");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndexIfExists("IX_ExecutedDecisions_ProvisionallySeizedEntityOriginalId", "ExecutedDecisions");
            migrationBuilder.DropIndexIfExists("IX_BankCustomers_NotMatched", "BankCustomers");
            migrationBuilder.DropColumnIfExists("FuzzyMatchedCustomers", "MatchedDecisionName");
            migrationBuilder.DropColumnIfExists("FuzzyMatchedCustomers", "MatchedDecisionNumbers");
            migrationBuilder.DropColumnIfExists("FuzzyMatchedCustomers", "MatchReason");
            migrationBuilder.DropColumnIfExists("FuzzyMatchedCustomers", "MatchScore");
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
