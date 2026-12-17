using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations
{
    public partial class FuzzyMatchingLog : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FuzzyMatchingLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FuzzyMatchOperationGUID = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsFuzzyMatchingSuccessful = table.Column<bool>(type: "bit", nullable: true),
                    MatchingStartDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MatchingEndDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MatchingDurationMilliseconds = table.Column<int>(type: "int", nullable: true),
                    MatchingDurationMinutes = table.Column<int>(type: "int", nullable: true),
                    MatchingTriggerdByDecisions = table.Column<bool>(type: "bit", nullable: true),
                    MatchingTriggerdByBankCustomers = table.Column<bool>(type: "bit", nullable: true),
                    DatabaseInstanceOfCustomerCheckerData = table.Column<int>(type: "int", nullable: true),
                    FuzzyMatchThreshold = table.Column<int>(type: "int", nullable: true),
                    CustomerRowsNumberToUse = table.Column<int>(type: "int", nullable: true),
                    MatchOnlyNewBankCustomers = table.Column<bool>(type: "bit", nullable: true),
                    MatchOnlyNewDecisions = table.Column<bool>(type: "bit", nullable: true),
                    BilateralCustomerDecisionCheck = table.Column<bool>(type: "bit", nullable: true),
                    ResetCustomersFuzzyMatchedFlag = table.Column<bool>(type: "bit", nullable: true),
                    GenericLogItemKey = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    GenericLogItemValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MatchingStatsTempCustomerCount = table.Column<int>(type: "int", nullable: true),
                    MatchingStatsTempPersonCount = table.Column<int>(type: "int", nullable: true),
                    MatchingStatsTempPersonUniqueCount = table.Column<int>(type: "int", nullable: true),
                    MatchingStatsTempPassportCount = table.Column<int>(type: "int", nullable: true),
                    MatchingStatsTempCompanyCount = table.Column<int>(type: "int", nullable: true),
                    MatchingStatsTempFuzzyMatchedCustomersCount = table.Column<int>(type: "int", nullable: true),
                    UsedDataDBInstance = table.Column<int>(type: "int", nullable: true),
                    EntitiesMatchedCount = table.Column<long>(type: "bigint", nullable: true),
                    EntitiesInsertedCount = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FuzzyMatchingLogs", x => x.Id);
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FuzzyMatchingLogs");
        }
    }
}
