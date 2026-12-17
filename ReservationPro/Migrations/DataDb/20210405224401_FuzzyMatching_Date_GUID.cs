using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations.DataDb
{
    public partial class FuzzyMatching_Date_GUID : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FuzzyMatchDate",
                table: "Person",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FuzzyMatchOperationGUID",
                table: "Person",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FuzzyMatchDate",
                table: "Passports",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FuzzyMatchOperationGUID",
                table: "Passports",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FuzzyMatchDate",
                table: "LegalPeople",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FuzzyMatchOperationGUID",
                table: "LegalPeople",
                type: "uniqueidentifier",
                nullable: true);
            
            // FOLLOWING IS COMMENTED OUT BECAUSE IT PRODUCED FOLLOWING ERROR WHEN UPDATING DB FROM THIS MIGRATION: "'CONCAT_WS' is not a recognized built-in function name."
            //migrationBuilder.AlterColumn<string>(
            //    name: "FullName",
            //    table: "Person",
            //    type: "nvarchar(max)",
            //    nullable: true,
            //    computedColumnSql: "CONCAT_WS(Space(1), FirstName, FatherName, LastName)",
            //    stored: true,
            //    oldClrType: typeof(string),
            //    oldType: "nvarchar(max)",
            //    oldNullable: true,
            //    oldComputedColumnSql: "CONCAT(FirstName, Space(1), FatherName, Space(1), LastName)",
            //    oldStored: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FuzzyMatchDate",
                table: "Person");

            migrationBuilder.DropColumn(
                name: "FuzzyMatchOperationGUID",
                table: "Person");

            migrationBuilder.DropColumn(
                name: "FuzzyMatchDate",
                table: "Passports");

            migrationBuilder.DropColumn(
                name: "FuzzyMatchOperationGUID",
                table: "Passports");

            migrationBuilder.DropColumn(
                name: "FuzzyMatchDate",
                table: "LegalPeople");

            migrationBuilder.DropColumn(
                name: "FuzzyMatchOperationGUID",
                table: "LegalPeople");

            //migrationBuilder.AlterColumn<string>(
            //    name: "FullName",
            //    table: "Person",
            //    type: "nvarchar(max)",
            //    nullable: true,
            //    computedColumnSql: "CONCAT(FirstName, Space(1), FatherName, Space(1), LastName)",
            //    stored: true,
            //    oldClrType: typeof(string),
            //    oldType: "nvarchar(max)",
            //    oldNullable: true,
            //    oldComputedColumnSql: "CONCAT_WS(Space(1), FirstName, FatherName, LastName)",
            //    oldStored: true);
        }
    }
}
