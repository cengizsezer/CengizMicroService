using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddKapanisKontrol : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KontrolKalemleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    HesapKodu = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    KisaAd = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                    Grup = table.Column<byte>(type: "tinyint", nullable: false),
                    AyMaskesi = table.Column<int>(type: "int", nullable: false),
                    FirmaId = table.Column<int>(type: "int", nullable: true),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    Aktif = table.Column<bool>(type: "bit", nullable: false),
                    OlusturmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KontrolKalemleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KontrolKalemleri_Firmalar_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AylikKapanisKontrolleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Ay = table.Column<int>(type: "int", nullable: false),
                    KontrolKalemiId = table.Column<int>(type: "int", nullable: false),
                    Durum = table.Column<byte>(type: "tinyint", nullable: false),
                    Not = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    GuncelleyenKullanici = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    GuncellemeTarihi = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AylikKapanisKontrolleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AylikKapanisKontrolleri_Firmalar_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AylikKapanisKontrolleri_KontrolKalemleri_KontrolKalemiId",
                        column: x => x.KontrolKalemiId,
                        principalSchema: "catalog",
                        principalTable: "KontrolKalemleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FirmaKontrolKalemleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    KontrolKalemiId = table.Column<int>(type: "int", nullable: false),
                    AtanmaZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FirmaKontrolKalemleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FirmaKontrolKalemleri_Firmalar_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FirmaKontrolKalemleri_KontrolKalemleri_KontrolKalemiId",
                        column: x => x.KontrolKalemiId,
                        principalSchema: "catalog",
                        principalTable: "KontrolKalemleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AylikKapanisKontrolleri_FirmaId_Yil_Ay_KontrolKalemiId",
                schema: "catalog",
                table: "AylikKapanisKontrolleri",
                columns: new[] { "FirmaId", "Yil", "Ay", "KontrolKalemiId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AylikKapanisKontrolleri_KontrolKalemiId",
                schema: "catalog",
                table: "AylikKapanisKontrolleri",
                column: "KontrolKalemiId");

            migrationBuilder.CreateIndex(
                name: "IX_AylikKapanisKontrolleri_Yil_Ay",
                schema: "catalog",
                table: "AylikKapanisKontrolleri",
                columns: new[] { "Yil", "Ay" });

            migrationBuilder.CreateIndex(
                name: "IX_FirmaKontrolKalemleri_FirmaId_KontrolKalemiId",
                schema: "catalog",
                table: "FirmaKontrolKalemleri",
                columns: new[] { "FirmaId", "KontrolKalemiId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FirmaKontrolKalemleri_KontrolKalemiId",
                schema: "catalog",
                table: "FirmaKontrolKalemleri",
                column: "KontrolKalemiId");

            migrationBuilder.CreateIndex(
                name: "IX_KontrolKalemleri_FirmaId",
                schema: "catalog",
                table: "KontrolKalemleri",
                column: "FirmaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AylikKapanisKontrolleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "FirmaKontrolKalemleri",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "KontrolKalemleri",
                schema: "catalog");
        }
    }
}
