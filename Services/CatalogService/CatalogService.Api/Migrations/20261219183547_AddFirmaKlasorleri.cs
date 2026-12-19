using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddFirmaKlasorleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KlasorAdi",
                table: "Firmalar",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FirmaKlasorTaramalari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirmaId = table.Column<int>(type: "int", nullable: false),
                    Yil = table.Column<int>(type: "int", nullable: false),
                    Tur = table.Column<byte>(type: "tinyint", nullable: false),
                    Donem = table.Column<int>(type: "int", nullable: true),
                    KlasorAdi = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TaramaZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FirmaKlasorTaramalari", x => x.Id);
                    table.CheckConstraint("CK_FirmaKlasorTaramalari_Donem", "([Tur] = 1 AND [Donem] IS NOT NULL AND [Donem] BETWEEN 1 AND 4) OR ([Tur] = 2 AND [Donem] IS NULL)");
                    table.ForeignKey(
                        name: "FK_FirmaKlasorTaramalari_Firmalar_FirmaId",
                        column: x => x.FirmaId,
                        principalTable: "Firmalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FirmaKlasorDurumlari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FirmaKlasorTaramaId = table.Column<int>(type: "int", nullable: false),
                    Sira = table.Column<int>(type: "int", nullable: false),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Var = table.Column<bool>(type: "bit", nullable: false),
                    DosyaSayisi = table.Column<int>(type: "int", nullable: false),
                    EnYeniDosyaTarihi = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FirmaKlasorDurumlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FirmaKlasorDurumlari_FirmaKlasorTaramalari_FirmaKlasorTaramaId",
                        column: x => x.FirmaKlasorTaramaId,
                        principalSchema: "catalog",
                        principalTable: "FirmaKlasorTaramalari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FirmaKlasorDurumlari_FirmaKlasorTaramaId_Sira",
                schema: "catalog",
                table: "FirmaKlasorDurumlari",
                columns: new[] { "FirmaKlasorTaramaId", "Sira" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FirmaKlasorTaramalari_FirmaId",
                schema: "catalog",
                table: "FirmaKlasorTaramalari",
                column: "FirmaId");

            migrationBuilder.CreateIndex(
                name: "IX_FirmaKlasorTaramalari_Yil_Tur_Donem_FirmaId",
                schema: "catalog",
                table: "FirmaKlasorTaramalari",
                columns: new[] { "Yil", "Tur", "Donem", "FirmaId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FirmaKlasorDurumlari",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "FirmaKlasorTaramalari",
                schema: "catalog");

            migrationBuilder.DropColumn(
                name: "KlasorAdi",
                table: "Firmalar");
        }
    }
}
