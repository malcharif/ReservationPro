using Microsoft.EntityFrameworkCore.Migrations;

namespace ReservationPro.Migrations.DataDb
{
    public partial class rootEntityOriginalIdAdded : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ProvisionallySeizedEntityOriginalId",
                table: "provisionallySeizedEntities",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProvisionallySeizedEntityOriginalId",
                table: "provisionallySeizedEntities");
        }
    }
}
