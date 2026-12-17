using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations
{
    public partial class FuzzyMatching_Date_GUID : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BankCustomerInsertDateString",
                table: "BankCustomers");

            migrationBuilder.AddColumn<Guid>(
                name: "MatchingOperationGUID",
                table: "FuzzyMatchedCustomers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BankCustomerInsertDate",
                table: "BankCustomers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FuzzyMatchDate",
                table: "BankCustomers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FuzzyMatchOperationGUID",
                table: "BankCustomers",
                type: "uniqueidentifier",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MatchingOperationGUID",
                table: "FuzzyMatchedCustomers");

            migrationBuilder.DropColumn(
                name: "BankCustomerInsertDate",
                table: "BankCustomers");

            migrationBuilder.DropColumn(
                name: "FuzzyMatchDate",
                table: "BankCustomers");

            migrationBuilder.DropColumn(
                name: "FuzzyMatchOperationGUID",
                table: "BankCustomers");

            migrationBuilder.AddColumn<string>(
                name: "BankCustomerInsertDateString",
                table: "BankCustomers",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}
