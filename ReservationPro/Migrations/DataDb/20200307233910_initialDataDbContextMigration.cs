using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations.DataDb
{
    public partial class initialDataDbContextMigration : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Archives",
                columns: table => new
                {
                    ArchiveId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(nullable: true),
                    Note = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Archives", x => x.ArchiveId);
                });

            migrationBuilder.CreateTable(
                name: "CompanyType",
                columns: table => new
                {
                    CompanyTypeId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyType", x => x.CompanyTypeId);
                });

            migrationBuilder.CreateTable(
                name: "EntityMaps",
                columns: table => new
                {
                    Id = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityMaps", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IssuerSideType",
                columns: table => new
                {
                    IssuerSideTypeId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssuerSideType", x => x.IssuerSideTypeId);
                });

            migrationBuilder.CreateTable(
                name: "MarkType",
                columns: table => new
                {
                    MarkTypeId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarkType", x => x.MarkTypeId);
                });

            migrationBuilder.CreateTable(
                name: "Nationalities",
                columns: table => new
                {
                    NationalityId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Nationalities", x => x.NationalityId);
                });

            migrationBuilder.CreateTable(
                name: "SideTypes",
                columns: table => new
                {
                    SideTypeId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SideTypes", x => x.SideTypeId);
                });

            migrationBuilder.CreateTable(
                name: "Characterizations",
                columns: table => new
                {
                    CharacterizationId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true),
                    EntityMapId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Characterizations", x => x.CharacterizationId);
                    table.ForeignKey(
                        name: "FK_Characterizations_EntityMaps_EntityMapId",
                        column: x => x.EntityMapId,
                        principalTable: "EntityMaps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Cities",
                columns: table => new
                {
                    CityId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true),
                    EntityMapId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cities", x => x.CityId);
                    table.ForeignKey(
                        name: "FK_Cities_EntityMaps_EntityMapId",
                        column: x => x.EntityMapId,
                        principalTable: "EntityMaps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Currency",
                columns: table => new
                {
                    CurrencyId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true),
                    EntityMapId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Currency", x => x.CurrencyId);
                    table.ForeignKey(
                        name: "FK_Currency_EntityMaps_EntityMapId",
                        column: x => x.EntityMapId,
                        principalTable: "EntityMaps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DecisionType",
                columns: table => new
                {
                    DecisionTypeId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true),
                    EntityMapId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionType", x => x.DecisionTypeId);
                    table.ForeignKey(
                        name: "FK_DecisionType_EntityMaps_EntityMapId",
                        column: x => x.EntityMapId,
                        principalTable: "EntityMaps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IssuerSides",
                columns: table => new
                {
                    IssuerSideId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true),
                    IssuerSideTypeId = table.Column<int>(nullable: true),
                    IsOwner = table.Column<bool>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssuerSides", x => x.IssuerSideId);
                    table.ForeignKey(
                        name: "FK_IssuerSides_IssuerSideType_IssuerSideTypeId",
                        column: x => x.IssuerSideTypeId,
                        principalTable: "IssuerSideType",
                        principalColumn: "IssuerSideTypeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RequestedSide",
                columns: table => new
                {
                    RequestedSideId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SideTypeId = table.Column<int>(nullable: true),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestedSide", x => x.RequestedSideId);
                    table.ForeignKey(
                        name: "FK_RequestedSide_SideTypes_SideTypeId",
                        column: x => x.SideTypeId,
                        principalTable: "SideTypes",
                        principalColumn: "SideTypeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Area",
                columns: table => new
                {
                    AreaId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CityId = table.Column<int>(nullable: true),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Area", x => x.AreaId);
                    table.ForeignKey(
                        name: "FK_Area_Cities_CityId",
                        column: x => x.CityId,
                        principalTable: "Cities",
                        principalColumn: "CityId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Regions",
                columns: table => new
                {
                    RegionId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CityId = table.Column<int>(nullable: true),
                    ArabicName = table.Column<string>(nullable: true),
                    EnglishName = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Regions", x => x.RegionId);
                    table.ForeignKey(
                        name: "FK_Regions_Cities_CityId",
                        column: x => x.CityId,
                        principalTable: "Cities",
                        principalColumn: "CityId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Vehicles",
                columns: table => new
                {
                    VehicleId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlateNumber = table.Column<string>(nullable: true),
                    Model = table.Column<string>(nullable: true),
                    Color = table.Column<string>(nullable: true),
                    CityId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicles", x => x.VehicleId);
                    table.ForeignKey(
                        name: "FK_Vehicles_Cities_CityId",
                        column: x => x.CityId,
                        principalTable: "Cities",
                        principalColumn: "CityId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "provisionallySeizedEntities",
                columns: table => new
                {
                    ProvisionallySeizedEntityId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestedSideId = table.Column<int>(nullable: true),
                    ArchiveId = table.Column<int>(nullable: true),
                    DecisionTypeId = table.Column<int>(nullable: true),
                    IssuerSideId = table.Column<int>(nullable: true),
                    MarkTypeId = table.Column<int>(nullable: true),
                    Number = table.Column<string>(nullable: true),
                    Date = table.Column<DateTimeOffset>(nullable: true),
                    CancelDate = table.Column<DateTimeOffset>(nullable: true),
                    IsCompleted = table.Column<bool>(nullable: true),
                    IsDone = table.Column<bool>(nullable: true),
                    FolderNumber = table.Column<string>(nullable: true),
                    IsRelatedDecision = table.Column<bool>(nullable: true),
                    BasicDecisionNumber = table.Column<string>(nullable: true),
                    BasicDecisionDate = table.Column<DateTimeOffset>(nullable: true),
                    InsertDate = table.Column<DateTimeOffset>(nullable: true),
                    ParentId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_provisionallySeizedEntities", x => x.ProvisionallySeizedEntityId);
                    table.ForeignKey(
                        name: "FK_provisionallySeizedEntities_Archives_ArchiveId",
                        column: x => x.ArchiveId,
                        principalTable: "Archives",
                        principalColumn: "ArchiveId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_provisionallySeizedEntities_DecisionType_DecisionTypeId",
                        column: x => x.DecisionTypeId,
                        principalTable: "DecisionType",
                        principalColumn: "DecisionTypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_provisionallySeizedEntities_IssuerSides_IssuerSideId",
                        column: x => x.IssuerSideId,
                        principalTable: "IssuerSides",
                        principalColumn: "IssuerSideId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_provisionallySeizedEntities_MarkType_MarkTypeId",
                        column: x => x.MarkTypeId,
                        principalTable: "MarkType",
                        principalColumn: "MarkTypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_provisionallySeizedEntities_RequestedSide_RequestedSideId",
                        column: x => x.RequestedSideId,
                        principalTable: "RequestedSide",
                        principalColumn: "RequestedSideId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LegalPeople",
                columns: table => new
                {
                    LegalPersonId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AreaId = table.Column<int>(nullable: true),
                    CompanyTypeId = table.Column<int>(nullable: true),
                    Name = table.Column<string>(nullable: true),
                    CompanyRecord = table.Column<string>(nullable: true),
                    CompanyRecordDate = table.Column<DateTimeOffset>(nullable: true),
                    CompanyAddress = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegalPeople", x => x.LegalPersonId);
                    table.ForeignKey(
                        name: "FK_LegalPeople_Area_AreaId",
                        column: x => x.AreaId,
                        principalTable: "Area",
                        principalColumn: "AreaId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LegalPeople_CompanyType_CompanyTypeId",
                        column: x => x.CompanyTypeId,
                        principalTable: "CompanyType",
                        principalColumn: "CompanyTypeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Person",
                columns: table => new
                {
                    PersonId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AreaId = table.Column<int>(nullable: true),
                    NationalityId = table.Column<int>(nullable: true),
                    NationalNumber = table.Column<string>(nullable: true),
                    IdentityNumber = table.Column<string>(nullable: true),
                    TemporaryCardNumber = table.Column<string>(nullable: true),
                    FirstName = table.Column<string>(nullable: true),
                    LastName = table.Column<string>(nullable: true),
                    MotherName = table.Column<string>(nullable: true),
                    FatherName = table.Column<string>(nullable: true),
                    BirthPlace = table.Column<string>(nullable: true),
                    BirthDate = table.Column<DateTimeOffset>(nullable: true),
                    Address = table.Column<string>(nullable: true),
                    Entry = table.Column<string>(nullable: true),
                    Gender = table.Column<bool>(nullable: true),
                    MaritalStatus = table.Column<bool>(nullable: true),
                    Employer = table.Column<string>(nullable: true),
                    Comment = table.Column<string>(nullable: true),
                    IsSyrianOrPalestinianOrOther = table.Column<bool>(nullable: true),
                    FamilyNumber = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Person", x => x.PersonId);
                    table.ForeignKey(
                        name: "FK_Person_Area_AreaId",
                        column: x => x.AreaId,
                        principalTable: "Area",
                        principalColumn: "AreaId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Person_Nationalities_NationalityId",
                        column: x => x.NationalityId,
                        principalTable: "Nationalities",
                        principalColumn: "NationalityId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RealEstates",
                columns: table => new
                {
                    RealEstateId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RegionId = table.Column<int>(nullable: true),
                    RealEstateNumber = table.Column<string>(nullable: true),
                    Equity = table.Column<string>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RealEstates", x => x.RealEstateId);
                    table.ForeignKey(
                        name: "FK_RealEstates_Regions_RegionId",
                        column: x => x.RegionId,
                        principalTable: "Regions",
                        principalColumn: "RegionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CautionRequesterDecisionRelatedForCautionRequesterDecisionElement",
                columns: table => new
                {
                    CautionRequesterDecisionRelatedForCautionRequesterDecisionElementId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProvisionallySeizedEntityId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CautionRequesterDecisionRelatedForCautionRequesterDecisionElement", x => x.CautionRequesterDecisionRelatedForCautionRequesterDecisionElementId);
                    table.ForeignKey(
                        name: "FK_CautionRequesterDecisionRelatedForCautionRequesterDecisionElement_provisionallySeizedEntities_ProvisionallySeizedEntityId",
                        column: x => x.ProvisionallySeizedEntityId,
                        principalTable: "provisionallySeizedEntities",
                        principalColumn: "ProvisionallySeizedEntityId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Passports",
                columns: table => new
                {
                    PassportId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PassportNumber = table.Column<string>(nullable: true),
                    PassportBdate = table.Column<DateTimeOffset>(nullable: true),
                    PassportRdate = table.Column<DateTimeOffset>(nullable: true),
                    PassportEdate = table.Column<DateTimeOffset>(nullable: true),
                    PassportSide = table.Column<string>(nullable: true),
                    PersonId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Passports", x => x.PassportId);
                    table.ForeignKey(
                        name: "FK_Passports_Person_PersonId",
                        column: x => x.PersonId,
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PersonLegalPersons",
                columns: table => new
                {
                    PersonLegalPersonId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PersonId = table.Column<int>(nullable: true),
                    LegalPersonId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonLegalPersons", x => x.PersonLegalPersonId);
                    table.ForeignKey(
                        name: "FK_PersonLegalPersons_LegalPeople_LegalPersonId",
                        column: x => x.LegalPersonId,
                        principalTable: "LegalPeople",
                        principalColumn: "LegalPersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PersonLegalPersons_Person_PersonId",
                        column: x => x.PersonId,
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeterminedMoney",
                columns: table => new
                {
                    DeterminedMoneyId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RealEstateId = table.Column<int>(nullable: true),
                    VehicleId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeterminedMoney", x => x.DeterminedMoneyId);
                    table.ForeignKey(
                        name: "FK_DeterminedMoney_RealEstates_RealEstateId",
                        column: x => x.RealEstateId,
                        principalTable: "RealEstates",
                        principalColumn: "RealEstateId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeterminedMoney_Vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalTable: "Vehicles",
                        principalColumn: "VehicleId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeterminedMoneyPerson",
                columns: table => new
                {
                    DeterminedMoneyPersonId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PersonId = table.Column<int>(nullable: true),
                    DeterminedMoneyId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeterminedMoneyPerson", x => x.DeterminedMoneyPersonId);
                    table.ForeignKey(
                        name: "FK_DeterminedMoneyPerson_DeterminedMoney_DeterminedMoneyId",
                        column: x => x.DeterminedMoneyId,
                        principalTable: "DeterminedMoney",
                        principalColumn: "DeterminedMoneyId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeterminedMoneyPerson_Person_PersonId",
                        column: x => x.PersonId,
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RequesterDetail",
                columns: table => new
                {
                    RequesterDetailId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PersonLegalPersonId = table.Column<int>(nullable: true),
                    DeterminedMoneyPersonId = table.Column<int>(nullable: true),
                    PersonId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequesterDetail", x => x.RequesterDetailId);
                    table.ForeignKey(
                        name: "FK_RequesterDetail_DeterminedMoneyPerson_DeterminedMoneyPersonId",
                        column: x => x.DeterminedMoneyPersonId,
                        principalTable: "DeterminedMoneyPerson",
                        principalColumn: "DeterminedMoneyPersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequesterDetail_Person_PersonId",
                        column: x => x.PersonId,
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequesterDetail_PersonLegalPersons_PersonLegalPersonId",
                        column: x => x.PersonLegalPersonId,
                        principalTable: "PersonLegalPersons",
                        principalColumn: "PersonLegalPersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DesisionSequesterDetailsElements",
                columns: table => new
                {
                    DesisionSequesterDetailsElementId = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CurrencyId = table.Column<int>(nullable: true),
                    RequesterDetailId = table.Column<int>(nullable: true),
                    CharacterizationId = table.Column<int>(nullable: true),
                    Amount = table.Column<double>(nullable: true),
                    Order = table.Column<int>(nullable: true),
                    IsMovablesAndImmovables = table.Column<bool>(nullable: true),
                    ProvisionallySeizedEntityId = table.Column<int>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DesisionSequesterDetailsElements", x => x.DesisionSequesterDetailsElementId);
                    table.ForeignKey(
                        name: "FK_DesisionSequesterDetailsElements_Characterizations_CharacterizationId",
                        column: x => x.CharacterizationId,
                        principalTable: "Characterizations",
                        principalColumn: "CharacterizationId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DesisionSequesterDetailsElements_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currency",
                        principalColumn: "CurrencyId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DesisionSequesterDetailsElements_provisionallySeizedEntities_ProvisionallySeizedEntityId",
                        column: x => x.ProvisionallySeizedEntityId,
                        principalTable: "provisionallySeizedEntities",
                        principalColumn: "ProvisionallySeizedEntityId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DesisionSequesterDetailsElements_RequesterDetail_RequesterDetailId",
                        column: x => x.RequesterDetailId,
                        principalTable: "RequesterDetail",
                        principalColumn: "RequesterDetailId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Area_CityId",
                table: "Area",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_CautionRequesterDecisionRelatedForCautionRequesterDecisionElement_ProvisionallySeizedEntityId",
                table: "CautionRequesterDecisionRelatedForCautionRequesterDecisionElement",
                column: "ProvisionallySeizedEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_Characterizations_EntityMapId",
                table: "Characterizations",
                column: "EntityMapId");

            migrationBuilder.CreateIndex(
                name: "IX_Cities_EntityMapId",
                table: "Cities",
                column: "EntityMapId");

            migrationBuilder.CreateIndex(
                name: "IX_Currency_EntityMapId",
                table: "Currency",
                column: "EntityMapId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionType_EntityMapId",
                table: "DecisionType",
                column: "EntityMapId");

            migrationBuilder.CreateIndex(
                name: "IX_DesisionSequesterDetailsElements_CharacterizationId",
                table: "DesisionSequesterDetailsElements",
                column: "CharacterizationId");

            migrationBuilder.CreateIndex(
                name: "IX_DesisionSequesterDetailsElements_CurrencyId",
                table: "DesisionSequesterDetailsElements",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_DesisionSequesterDetailsElements_ProvisionallySeizedEntityId",
                table: "DesisionSequesterDetailsElements",
                column: "ProvisionallySeizedEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_DesisionSequesterDetailsElements_RequesterDetailId",
                table: "DesisionSequesterDetailsElements",
                column: "RequesterDetailId");

            migrationBuilder.CreateIndex(
                name: "IX_DeterminedMoney_RealEstateId",
                table: "DeterminedMoney",
                column: "RealEstateId");

            migrationBuilder.CreateIndex(
                name: "IX_DeterminedMoney_VehicleId",
                table: "DeterminedMoney",
                column: "VehicleId");

            migrationBuilder.CreateIndex(
                name: "IX_DeterminedMoneyPerson_DeterminedMoneyId",
                table: "DeterminedMoneyPerson",
                column: "DeterminedMoneyId");

            migrationBuilder.CreateIndex(
                name: "IX_DeterminedMoneyPerson_PersonId",
                table: "DeterminedMoneyPerson",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_IssuerSides_IssuerSideTypeId",
                table: "IssuerSides",
                column: "IssuerSideTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_LegalPeople_AreaId",
                table: "LegalPeople",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_LegalPeople_CompanyTypeId",
                table: "LegalPeople",
                column: "CompanyTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Passports_PersonId",
                table: "Passports",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Person_AreaId",
                table: "Person",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_Person_NationalityId",
                table: "Person",
                column: "NationalityId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonLegalPersons_LegalPersonId",
                table: "PersonLegalPersons",
                column: "LegalPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_PersonLegalPersons_PersonId",
                table: "PersonLegalPersons",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_provisionallySeizedEntities_ArchiveId",
                table: "provisionallySeizedEntities",
                column: "ArchiveId");

            migrationBuilder.CreateIndex(
                name: "IX_provisionallySeizedEntities_DecisionTypeId",
                table: "provisionallySeizedEntities",
                column: "DecisionTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_provisionallySeizedEntities_IssuerSideId",
                table: "provisionallySeizedEntities",
                column: "IssuerSideId");

            migrationBuilder.CreateIndex(
                name: "IX_provisionallySeizedEntities_MarkTypeId",
                table: "provisionallySeizedEntities",
                column: "MarkTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_provisionallySeizedEntities_RequestedSideId",
                table: "provisionallySeizedEntities",
                column: "RequestedSideId");

            migrationBuilder.CreateIndex(
                name: "IX_RealEstates_RegionId",
                table: "RealEstates",
                column: "RegionId");

            migrationBuilder.CreateIndex(
                name: "IX_Regions_CityId",
                table: "Regions",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestedSide_SideTypeId",
                table: "RequestedSide",
                column: "SideTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_RequesterDetail_DeterminedMoneyPersonId",
                table: "RequesterDetail",
                column: "DeterminedMoneyPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RequesterDetail_PersonId",
                table: "RequesterDetail",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RequesterDetail_PersonLegalPersonId",
                table: "RequesterDetail",
                column: "PersonLegalPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_CityId",
                table: "Vehicles",
                column: "CityId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CautionRequesterDecisionRelatedForCautionRequesterDecisionElement");

            migrationBuilder.DropTable(
                name: "DesisionSequesterDetailsElements");

            migrationBuilder.DropTable(
                name: "Passports");

            migrationBuilder.DropTable(
                name: "Characterizations");

            migrationBuilder.DropTable(
                name: "Currency");

            migrationBuilder.DropTable(
                name: "provisionallySeizedEntities");

            migrationBuilder.DropTable(
                name: "RequesterDetail");

            migrationBuilder.DropTable(
                name: "Archives");

            migrationBuilder.DropTable(
                name: "DecisionType");

            migrationBuilder.DropTable(
                name: "IssuerSides");

            migrationBuilder.DropTable(
                name: "MarkType");

            migrationBuilder.DropTable(
                name: "RequestedSide");

            migrationBuilder.DropTable(
                name: "DeterminedMoneyPerson");

            migrationBuilder.DropTable(
                name: "PersonLegalPersons");

            migrationBuilder.DropTable(
                name: "IssuerSideType");

            migrationBuilder.DropTable(
                name: "SideTypes");

            migrationBuilder.DropTable(
                name: "DeterminedMoney");

            migrationBuilder.DropTable(
                name: "LegalPeople");

            migrationBuilder.DropTable(
                name: "Person");

            migrationBuilder.DropTable(
                name: "RealEstates");

            migrationBuilder.DropTable(
                name: "Vehicles");

            migrationBuilder.DropTable(
                name: "CompanyType");

            migrationBuilder.DropTable(
                name: "Area");

            migrationBuilder.DropTable(
                name: "Nationalities");

            migrationBuilder.DropTable(
                name: "Regions");

            migrationBuilder.DropTable(
                name: "Cities");

            migrationBuilder.DropTable(
                name: "EntityMaps");
        }
    }
}
