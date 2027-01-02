using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBordroParametreDurumu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Durum",
                schema: "catalog",
                table: "BordroParametreGecmisi",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Durum",
                schema: "catalog",
                table: "BordroParametreDegerleri",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Durum",
                schema: "catalog",
                table: "BordroParametreGecmisi");

            migrationBuilder.DropColumn(
                name: "Durum",
                schema: "catalog",
                table: "BordroParametreDegerleri");
        }
    }
}
