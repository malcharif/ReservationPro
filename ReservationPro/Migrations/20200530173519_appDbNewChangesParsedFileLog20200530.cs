using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations
{
    public partial class appDbNewChangesParsedFileLog20200530 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SequesterFileLogs",
                columns: table => new
                {
                    Id = table.Column<int>(nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StartedParsingDate = table.Column<DateTimeOffset>(nullable: true),
                    FinishedParsingDate = table.Column<DateTimeOffset>(nullable: true),
                    IsParsingSuccessful = table.Column<bool>(nullable: false),
                    UsedDataDBInstance = table.Column<int>(nullable: false),
                    EntitiesParsedCount = table.Column<long>(nullable: false),
                    FileHashMD5 = table.Column<string>(nullable: true),
                    FileSizeBytes = table.Column<long>(nullable: false),
                    FileCreationTimeUtc = table.Column<DateTimeOffset>(nullable: true),
                    FileLastAccessTimeUtc = table.Column<DateTimeOffset>(nullable: true),
                    FileLastWriteTimeUtc = table.Column<DateTimeOffset>(nullable: true)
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
        }
    }
}
