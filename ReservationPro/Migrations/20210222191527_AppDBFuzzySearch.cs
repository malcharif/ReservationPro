using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations
{
    public partial class AppDBFuzzySearch : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BankCustomers",
                columns: table => new
                {
                    BankCustomerId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AgentNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BasicFileNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AgentName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AgentCategory = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompanyRecord = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DWH = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FatherName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    MotherName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BirthDate = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BirthPlace = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompanyRecordDate = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Nationality = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NationalNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DocumentType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AgentOccupation = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AgentAddress = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompanyName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FamilyNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PassportNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TemporaryCardNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FuzzyMatched = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankCustomers", x => x.BankCustomerId);
                });

            migrationBuilder.CreateTable(
                name: "FuzzyMatchedCustomers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OriginalBankCustomerAgentNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OriginalBankCustomerBasicFileNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OriginalLegalPersonId = table.Column<int>(type: "int", nullable: true),
                    OriginalPassportId = table.Column<int>(type: "int", nullable: true),
                    OriginalPersonId = table.Column<int>(type: "int", nullable: true),
                    MatchingThresholdUsed = table.Column<int>(type: "int", nullable: true),
                    MatchedName = table.Column<bool>(type: "bit", nullable: true),
                    MatchedNationalNumber = table.Column<bool>(type: "bit", nullable: true),
                    MatchedFamilyNumber = table.Column<bool>(type: "bit", nullable: true),
                    MatchedTemporaryCardNumber = table.Column<bool>(type: "bit", nullable: true),
                    MatchedPassportNumber = table.Column<bool>(type: "bit", nullable: true),
                    MatchedCompanyName = table.Column<bool>(type: "bit", nullable: true),
                    MatchedCompanyRecord = table.Column<bool>(type: "bit", nullable: true),
                    MatchedBirthDate = table.Column<bool>(type: "bit", nullable: true),
                    MatchedBirthPlace = table.Column<bool>(type: "bit", nullable: true),
                    MatchedFatherName = table.Column<bool>(type: "bit", nullable: true),
                    MatchedMotherName = table.Column<bool>(type: "bit", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FuzzyMatchedCustomers", x => x.Id);
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BankCustomers");

            migrationBuilder.DropTable(
                name: "FuzzyMatchedCustomers");
        }
    }
}
