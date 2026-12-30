using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBeyannameIndirme : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BeyannameBelgeErisimleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BelgeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    KullaniciId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    KullaniciAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Toplu = table.Column<bool>(type: "bit", nullable: false),
                    Zaman = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyannameBelgeErisimleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BeyannameBelgeleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    Anahtar = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Donem = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Tahakkuk = table.Column<bool>(type: "bit", nullable: false),
                    YuklemeZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Not = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Boyut = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AjanId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    EklenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyannameBelgeleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BeyannameIndirmeIsleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Baslangic = table.Column<DateOnly>(type: "date", nullable: false),
                    Bitis = table.Column<DateOnly>(type: "date", nullable: false),
                    Durum = table.Column<int>(type: "int", nullable: false),
                    Mesaj = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AjanId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Deneme = table.Column<int>(type: "int", nullable: false),
                    OlusturanId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    OlusturanAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IptalEdenAd = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    OlusturmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BaslamaZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BitisZamani = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SonSesZamani = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyannameIndirmeIsleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BeyannameBelgeIcerikleri",
                schema: "catalog",
                columns: table => new
                {
                    BelgeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Pdf = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyannameBelgeIcerikleri", x => x.BelgeId);
                    table.ForeignKey(
                        name: "FK_BeyannameBelgeIcerikleri_BeyannameBelgeleri_BelgeId",
                        column: x => x.BelgeId,
                        principalSchema: "catalog",
                        principalTable: "BeyannameBelgeleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BeyannameIndirmeFirmalari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<int>(type: "int", nullable: false),
                    Not = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Indi = table.Column<int>(type: "int", nullable: false),
                    Atlandi = table.Column<int>(type: "int", nullable: false),
                    Hatali = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyannameIndirmeFirmalari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BeyannameIndirmeFirmalari_BeyannameIndirmeIsleri_IsId",
                        column: x => x.IsId,
                        principalSchema: "catalog",
                        principalTable: "BeyannameIndirmeIsleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BeyannameBelgeErisimleri_BelgeId",
                schema: "catalog",
                table: "BeyannameBelgeErisimleri",
                column: "BelgeId");

            migrationBuilder.CreateIndex(
                name: "IX_BeyannameBelgeleri_FirmaId_Anahtar",
                schema: "catalog",
                table: "BeyannameBelgeleri",
                columns: new[] { "FirmaId", "Anahtar" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BeyannameBelgeleri_YuklemeZamani",
                schema: "catalog",
                table: "BeyannameBelgeleri",
                column: "YuklemeZamani");

            migrationBuilder.CreateIndex(
                name: "IX_BeyannameIndirmeFirmalari_IsId_FirmaId",
                schema: "catalog",
                table: "BeyannameIndirmeFirmalari",
                columns: new[] { "IsId", "FirmaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BeyannameIndirmeIsleri_Durum_OlusturmaZamani",
                schema: "catalog",
                table: "BeyannameIndirmeIsleri",
                columns: new[] { "Durum", "OlusturmaZamani" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BeyannameBelgeErisimleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "BeyannameBelgeIcerikleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "BeyannameIndirmeFirmalari",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "BeyannameBelgeleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "BeyannameIndirmeIsleri",
                schema: "catalog");
        }
    }
}
