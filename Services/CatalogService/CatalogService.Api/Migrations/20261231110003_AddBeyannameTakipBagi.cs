using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBeyannameTakipBagi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "TutarKaynagi",
                schema: "catalog",
                table: "Declarations",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<byte>(
                name: "VadeKaynagi",
                schema: "catalog",
                table: "Declarations",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.CreateTable(
                name: "BeyannameTakipBelgeleri",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DeclarationId = table.Column<int>(type: "int", nullable: false),
                    BelgeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tutar = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    Vade = table.Column<DateOnly>(type: "date", nullable: true),
                    Aciklama = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    EklenmeZamani = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeyannameTakipBelgeleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BeyannameTakipBelgeleri_BeyannameBelgeleri_BelgeId",
                        column: x => x.BelgeId,
                        principalSchema: "catalog",
                        principalTable: "BeyannameBelgeleri",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BeyannameTakipBelgeleri_Declarations_DeclarationId",
                        column: x => x.DeclarationId,
                        principalSchema: "catalog",
                        principalTable: "Declarations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BeyannameTakipBelgeleri_BelgeId",
                schema: "catalog",
                table: "BeyannameTakipBelgeleri",
                column: "BelgeId");

            migrationBuilder.CreateIndex(
                name: "IX_BeyannameTakipBelgeleri_DeclarationId_BelgeId",
                schema: "catalog",
                table: "BeyannameTakipBelgeleri",
                columns: new[] { "DeclarationId", "BelgeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BeyannameTakipBelgeleri",
                schema: "catalog");

            migrationBuilder.DropColumn(
                name: "TutarKaynagi",
                schema: "catalog",
                table: "Declarations");

            migrationBuilder.DropColumn(
                name: "VadeKaynagi",
                schema: "catalog",
                table: "Declarations");
        }
    }
}
