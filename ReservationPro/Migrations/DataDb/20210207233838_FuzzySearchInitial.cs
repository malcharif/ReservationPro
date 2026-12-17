using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations.DataDb
{
    public partial class FuzzySearchInitial : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Id",
                table: "EntityMaps",
                newName: "EntityMapId");

            migrationBuilder.AddColumn<int>(
                name: "OriginalVehicleId",
                table: "Vehicles",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalSideTypeId",
                table: "SideTypes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalRequesterDetailId",
                table: "RequesterDetail",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalRequestedSideId",
                table: "RequestedSide",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalRegionId",
                table: "Regions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalRealEstateId",
                table: "RealEstates",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalPersonLegalPersonId",
                table: "PersonLegalPersons",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "FuzzyMatched",
                table: "Person",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "OriginalPersonId",
                table: "Person",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "FuzzyMatched",
                table: "Passports",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "OriginalPassportId",
                table: "Passports",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalNationalityId",
                table: "Nationalities",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalMarkTypeId",
                table: "MarkType",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "FuzzyMatched",
                table: "LegalPeople",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "OriginalLegalPersonId",
                table: "LegalPeople",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalIssuerSideTypeId",
                table: "IssuerSideType",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalIssuerSideId",
                table: "IssuerSides",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OriginalEntityMapId",
                table: "EntityMaps",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalDeterminedMoneyPersonId",
                table: "DeterminedMoneyPerson",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalDeterminedMoneyId",
                table: "DeterminedMoney",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalDesisionSequesterDetailsElementId",
                table: "DesisionSequesterDetailsElements",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalDecisionTypeId",
                table: "DecisionType",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalCurrencyId",
                table: "Currency",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalCompanyTypeId",
                table: "CompanyType",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalCityId",
                table: "Cities",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalCharacterizationId",
                table: "Characterizations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalCautionRequesterDecisionRelatedForCautionRequesterDecisionElementId",
                table: "CautionRequesterDecisionRelatedForCautionRequesterDecisionElement",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalAreaId",
                table: "Area",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalArchiveId",
                table: "Archives",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FullName",
                table: "Person",
                type: "nvarchar(max)",
                nullable: true,
                computedColumnSql: "CONCAT(FirstName, Space(1), FatherName, Space(1), LastName)",
                stored: true);

            migrationBuilder.CreateTable(
                name: "SequesterFileLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StartedParsingDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinishedParsingDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ParsingDurationMilliseconds = table.Column<int>(type: "int", nullable: true),
                    ParsingDurationMinutes = table.Column<int>(type: "int", nullable: true),
                    IsParsingSuccessful = table.Column<bool>(type: "bit", nullable: false),
                    UsedDataDBInstance = table.Column<int>(type: "int", nullable: false),
                    EntitiesParsedCount = table.Column<long>(type: "bigint", nullable: false),
                    EntitiesInsertedCount = table.Column<long>(type: "bigint", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FileHashMD5 = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    FileCreationTimeUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FileLastAccessTimeUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FileLastWriteTimeUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SequesterFileLogs", x => x.Id);
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SequesterFileLogs");

            migrationBuilder.DropColumn(
                name: "OriginalVehicleId",
                table: "Vehicles");

            migrationBuilder.DropColumn(
                name: "OriginalSideTypeId",
                table: "SideTypes");

            migrationBuilder.DropColumn(
                name: "OriginalRequesterDetailId",
                table: "RequesterDetail");

            migrationBuilder.DropColumn(
                name: "OriginalRequestedSideId",
                table: "RequestedSide");

            migrationBuilder.DropColumn(
                name: "OriginalRegionId",
                table: "Regions");

            migrationBuilder.DropColumn(
                name: "OriginalRealEstateId",
                table: "RealEstates");

            migrationBuilder.DropColumn(
                name: "OriginalPersonLegalPersonId",
                table: "PersonLegalPersons");

            migrationBuilder.DropColumn(
                name: "FullName",
                table: "Person");

            migrationBuilder.DropColumn(
                name: "FuzzyMatched",
                table: "Person");

            migrationBuilder.DropColumn(
                name: "OriginalPersonId",
                table: "Person");

            migrationBuilder.DropColumn(
                name: "FuzzyMatched",
                table: "Passports");

            migrationBuilder.DropColumn(
                name: "OriginalPassportId",
                table: "Passports");

            migrationBuilder.DropColumn(
                name: "OriginalNationalityId",
                table: "Nationalities");

            migrationBuilder.DropColumn(
                name: "OriginalMarkTypeId",
                table: "MarkType");

            migrationBuilder.DropColumn(
                name: "FuzzyMatched",
                table: "LegalPeople");

            migrationBuilder.DropColumn(
                name: "OriginalLegalPersonId",
                table: "LegalPeople");

            migrationBuilder.DropColumn(
                name: "OriginalIssuerSideTypeId",
                table: "IssuerSideType");

            migrationBuilder.DropColumn(
                name: "OriginalIssuerSideId",
                table: "IssuerSides");

            migrationBuilder.DropColumn(
                name: "OriginalEntityMapId",
                table: "EntityMaps");

            migrationBuilder.DropColumn(
                name: "OriginalDeterminedMoneyPersonId",
                table: "DeterminedMoneyPerson");

            migrationBuilder.DropColumn(
                name: "OriginalDeterminedMoneyId",
                table: "DeterminedMoney");

            migrationBuilder.DropColumn(
                name: "OriginalDesisionSequesterDetailsElementId",
                table: "DesisionSequesterDetailsElements");

            migrationBuilder.DropColumn(
                name: "OriginalDecisionTypeId",
                table: "DecisionType");

            migrationBuilder.DropColumn(
                name: "OriginalCurrencyId",
                table: "Currency");

            migrationBuilder.DropColumn(
                name: "OriginalCompanyTypeId",
                table: "CompanyType");

            migrationBuilder.DropColumn(
                name: "OriginalCityId",
                table: "Cities");

            migrationBuilder.DropColumn(
                name: "OriginalCharacterizationId",
                table: "Characterizations");

            migrationBuilder.DropColumn(
                name: "OriginalCautionRequesterDecisionRelatedForCautionRequesterDecisionElementId",
                table: "CautionRequesterDecisionRelatedForCautionRequesterDecisionElement");

            migrationBuilder.DropColumn(
                name: "OriginalAreaId",
                table: "Area");

            migrationBuilder.DropColumn(
                name: "OriginalArchiveId",
                table: "Archives");

            migrationBuilder.RenameColumn(
                name: "EntityMapId",
                table: "EntityMaps",
                newName: "Id");
        }
    }
}
