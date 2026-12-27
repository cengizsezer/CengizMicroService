using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLucaMuavini : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LucaMuavinleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    DosyaAdi = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Unvan = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SonFisTarihi = table.Column<DateTime>(type: "date", nullable: false),
                    YuklenmeTarihi = table.Column<DateTime>(type: "datetime2", nullable: false),
                    HesapSayisi = table.Column<int>(type: "int", nullable: false),
                    SatirSayisi = table.Column<int>(type: "int", nullable: false),
                    ToplamTutar = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LucaMuavinleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LucaMuavinleri_Firmalar_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LucaMuavinSatirlari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MuavinId = table.Column<int>(type: "int", nullable: false),
                    HesapKodu = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    HesapAdi = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Tarih = table.Column<DateTime>(type: "date", nullable: false),
                    FisNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Borc = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Alacak = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LucaMuavinSatirlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LucaMuavinSatirlari_LucaMuavinleri_MuavinId",
                        column: x => x.MuavinId,
                        principalTable: "LucaMuavinleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LucaMuavinleri_FirmaId_Yil",
                table: "LucaMuavinleri",
                columns: new[] { "FirmaId", "Yil" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LucaMuavinSatirlari_MuavinId_HesapKodu_Tarih",
                table: "LucaMuavinSatirlari",
                columns: new[] { "MuavinId", "HesapKodu", "Tarih" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LucaMuavinSatirlari");

            migrationBuilder.DropTable(
                name: "LucaMuavinleri");
        }
    }
}
