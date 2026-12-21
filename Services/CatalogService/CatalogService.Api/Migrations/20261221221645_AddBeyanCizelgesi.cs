using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBeyanCizelgesi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BeyanDurumlari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Ay = table.Column<int>(type: "int", nullable: false),
                    BeyanKodu = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Durum = table.Column<byte>(type: "tinyint", nullable: false),
                    GuncelleyenKullanici = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyanDurumlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BeyanDurumlari_Firmalar_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BeyanFirmaAyarlari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    BeyanKodu = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Var = table.Column<bool>(type: "bit", nullable: false),
                    GuncelleyenKullanici = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyanFirmaAyarlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BeyanFirmaAyarlari_Firmalar_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BeyanFirmaNotlari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Ay = table.Column<int>(type: "int", nullable: false),
                    Metin = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    GuncelleyenKullanici = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyanFirmaNotlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BeyanFirmaNotlari_Firmalar_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BeyanDurumlari_FirmaId_Yil_Ay_BeyanKodu",
                schema: "catalog",
                table: "BeyanDurumlari",
                columns: new[] { "FirmaId", "Yil", "Ay", "BeyanKodu" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BeyanDurumlari_Yil_Ay",
                schema: "catalog",
                table: "BeyanDurumlari",
                columns: new[] { "Yil", "Ay" });

            migrationBuilder.CreateIndex(
                name: "IX_BeyanFirmaAyarlari_FirmaId_BeyanKodu",
                schema: "catalog",
                table: "BeyanFirmaAyarlari",
                columns: new[] { "FirmaId", "BeyanKodu" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BeyanFirmaNotlari_FirmaId_Yil_Ay",
                schema: "catalog",
                table: "BeyanFirmaNotlari",
                columns: new[] { "FirmaId", "Yil", "Ay" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BeyanFirmaNotlari_Yil_Ay",
                schema: "catalog",
                table: "BeyanFirmaNotlari",
                columns: new[] { "Yil", "Ay" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BeyanDurumlari",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "BeyanFirmaAyarlari",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "BeyanFirmaNotlari",
                schema: "catalog");
        }
    }
}
