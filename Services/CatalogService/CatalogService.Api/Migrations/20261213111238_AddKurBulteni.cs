using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddKurBulteni : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KurBultenleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BultenTarihi = table.Column<DateOnly>(type: "date", nullable: false),
                    BultenNo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CekilmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KurBultenleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "KurSatirlari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KurBulteniId = table.Column<int>(type: "int", nullable: false),
                    DovizKodu = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    DovizCinsi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Birim = table.Column<int>(type: "int", nullable: false),
                    DovizAlis = table.Column<decimal>(type: "decimal(18,5)", precision: 18, scale: 5, nullable: false),
                    DovizSatis = table.Column<decimal>(type: "decimal(18,5)", precision: 18, scale: 5, nullable: false),
                    EfektifAlis = table.Column<decimal>(type: "decimal(18,5)", precision: 18, scale: 5, nullable: true),
                    EfektifSatis = table.Column<decimal>(type: "decimal(18,5)", precision: 18, scale: 5, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KurSatirlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KurSatirlari_KurBultenleri_KurBulteniId",
                        column: x => x.KurBulteniId,
                        principalSchema: "catalog",
                        principalTable: "KurBultenleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KurBultenleri_BultenTarihi",
                schema: "catalog",
                table: "KurBultenleri",
                column: "BultenTarihi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KurSatirlari_KurBulteniId_DovizKodu",
                schema: "catalog",
                table: "KurSatirlari",
                columns: new[] { "KurBulteniId", "DovizKodu" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KurSatirlari",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "KurBultenleri",
                schema: "catalog");
        }
    }
}
