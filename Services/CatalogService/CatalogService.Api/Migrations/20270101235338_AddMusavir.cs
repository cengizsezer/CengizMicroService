using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMusavir : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MusavirBolumleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    YenidenDegerleme = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MusavirBolumleri", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MusavirYillari",
                schema: "catalog",
                columns: table => new
                {
                    Yil = table.Column<int>(type: "int", nullable: false),
                    YenidenDegerleme = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MusavirYillari", x => x.Yil);
                });

            migrationBuilder.CreateTable(
                name: "MusavirBelgeleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    BolumId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    ResmiGazete = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Yururluk = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Adres = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    OncekiKarsilik = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DosyaId = table.Column<int>(type: "int", nullable: true),
                    DosyaUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DosyaEkleyen = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MusavirBelgeleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MusavirBelgeleri_MusavirBolumleri_BolumId",
                        column: x => x.BolumId,
                        principalSchema: "catalog",
                        principalTable: "MusavirBolumleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MusavirKartlari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    BolumId = table.Column<int>(type: "int", nullable: true),
                    Baslik = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    Genis = table.Column<bool>(type: "bit", nullable: false),
                    IlkYil = table.Column<int>(type: "int", nullable: true),
                    Tur = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MusavirKartlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MusavirKartlari_MusavirBolumleri_BolumId",
                        column: x => x.BolumId,
                        principalSchema: "catalog",
                        principalTable: "MusavirBolumleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MusavirIcerikleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KartId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Metin = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MusavirIcerikleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MusavirIcerikleri_MusavirKartlari_KartId",
                        column: x => x.KartId,
                        principalSchema: "catalog",
                        principalTable: "MusavirKartlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MusavirKalemleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    KartId = table.Column<int>(type: "int", nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Madde = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    AnaAd = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    AnaSira = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MusavirKalemleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MusavirKalemleri_MusavirKartlari_KartId",
                        column: x => x.KartId,
                        principalSchema: "catalog",
                        principalTable: "MusavirKartlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MusavirDegerleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KalemId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Sayi = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Metin = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Durum = table.Column<int>(type: "int", nullable: true),
                    BelgeId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MusavirDegerleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MusavirDegerleri_MusavirBelgeleri_BelgeId",
                        column: x => x.BelgeId,
                        principalSchema: "catalog",
                        principalTable: "MusavirBelgeleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MusavirDegerleri_MusavirKalemleri_KalemId",
                        column: x => x.KalemId,
                        principalSchema: "catalog",
                        principalTable: "MusavirKalemleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MusavirGecmisi",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KalemId = table.Column<int>(type: "int", nullable: true),
                    KartId = table.Column<int>(type: "int", nullable: true),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Eski = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Yeni = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EskiDurum = table.Column<int>(type: "int", nullable: true),
                    YeniDurum = table.Column<int>(type: "int", nullable: true),
                    Kullanici = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ZamanUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MusavirGecmisi", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MusavirGecmisi_MusavirKalemleri_KalemId",
                        column: x => x.KalemId,
                        principalSchema: "catalog",
                        principalTable: "MusavirKalemleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MusavirGecmisi_MusavirKartlari_KartId",
                        column: x => x.KartId,
                        principalSchema: "catalog",
                        principalTable: "MusavirKartlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MusavirBelgeleri_BolumId",
                schema: "catalog",
                table: "MusavirBelgeleri",
                column: "BolumId");

            migrationBuilder.CreateIndex(
                name: "IX_MusavirBelgeleri_Kod",
                schema: "catalog",
                table: "MusavirBelgeleri",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MusavirBolumleri_Kod",
                schema: "catalog",
                table: "MusavirBolumleri",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MusavirDegerleri_BelgeId",
                schema: "catalog",
                table: "MusavirDegerleri",
                column: "BelgeId");

            migrationBuilder.CreateIndex(
                name: "IX_MusavirDegerleri_KalemId_Yil",
                schema: "catalog",
                table: "MusavirDegerleri",
                columns: new[] { "KalemId", "Yil" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MusavirGecmisi_KalemId",
                schema: "catalog",
                table: "MusavirGecmisi",
                column: "KalemId");

            migrationBuilder.CreateIndex(
                name: "IX_MusavirGecmisi_KartId",
                schema: "catalog",
                table: "MusavirGecmisi",
                column: "KartId");

            migrationBuilder.CreateIndex(
                name: "IX_MusavirIcerikleri_KartId_Yil",
                schema: "catalog",
                table: "MusavirIcerikleri",
                columns: new[] { "KartId", "Yil" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MusavirKalemleri_KartId",
                schema: "catalog",
                table: "MusavirKalemleri",
                column: "KartId");

            migrationBuilder.CreateIndex(
                name: "IX_MusavirKalemleri_Kod",
                schema: "catalog",
                table: "MusavirKalemleri",
                column: "Kod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MusavirKartlari_BolumId",
                schema: "catalog",
                table: "MusavirKartlari",
                column: "BolumId");

            migrationBuilder.CreateIndex(
                name: "IX_MusavirKartlari_Kod",
                schema: "catalog",
                table: "MusavirKartlari",
                column: "Kod",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MusavirDegerleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "MusavirGecmisi",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "MusavirIcerikleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "MusavirYillari",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "MusavirBelgeleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "MusavirKalemleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "MusavirKartlari",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "MusavirBolumleri",
                schema: "catalog");
        }
    }
}
