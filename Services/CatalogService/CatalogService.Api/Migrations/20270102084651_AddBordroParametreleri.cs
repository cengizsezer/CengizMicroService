using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBordroParametreleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BordroParametreDegerleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    GecerliAy = table.Column<int>(type: "int", nullable: false),
                    Anahtar = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Deger = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Dayanak = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Giren = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    GirisZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Dogrulayan = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DogrulamaZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Surum = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BordroParametreDegerleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BordroParametreGecmisi",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    GecerliAy = table.Column<int>(type: "int", nullable: false),
                    Anahtar = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Islem = table.Column<int>(type: "int", nullable: false),
                    Eski = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Yeni = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    Dayanak = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Kisi = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BordroParametreGecmisi", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BordroParametreDegerleri_Yil_GecerliAy_Anahtar",
                schema: "catalog",
                table: "BordroParametreDegerleri",
                columns: new[] { "Yil", "GecerliAy", "Anahtar" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BordroParametreGecmisi_Yil_Id",
                schema: "catalog",
                table: "BordroParametreGecmisi",
                columns: new[] { "Yil", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BordroParametreDegerleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "BordroParametreGecmisi",
                schema: "catalog");
        }
    }
}
