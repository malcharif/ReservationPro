using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations
{
    public partial class AppDB_FuzzyMatchingAndBankCustomerDates : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "MatchingDateTime",
                table: "FuzzyMatchedCustomers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankCustomerInsertDateString",
                table: "BankCustomers",
                type: "nvarchar(max)",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MatchingDateTime",
                table: "FuzzyMatchedCustomers");

            migrationBuilder.DropColumn(
                name: "BankCustomerInsertDateString",
                table: "BankCustomers");
        }
    }
}
