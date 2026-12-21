using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddGunNotlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GunNotlari",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    KullaniciId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Tarih = table.Column<DateOnly>(type: "date", nullable: false),
                    Metin = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Renk = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
                    Saat = table.Column<TimeOnly>(type: "time(0)", nullable: true),
                    Igneli = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GunNotlari", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GunNotlari_TenantNo_KullaniciId_Tarih",
                schema: "catalog",
                table: "GunNotlari",
                columns: new[] { "TenantNo", "KullaniciId", "Tarih" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GunNotlari",
                schema: "catalog");
        }
    }
}
