using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddKdvBeyaniPdf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "KdvDevredenKaynak",
                table: "AylikBeyanTutarlari",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KdvDonemTipi",
                table: "AylikBeyanTutarlari",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KdvIade",
                table: "AylikBeyanTutarlari",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KdvIndirilecek",
                table: "AylikBeyanTutarlari",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KdvIstisnaTeslim",
                table: "AylikBeyanTutarlari",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "KdvOdenecekKaynak",
                table: "AylikBeyanTutarlari",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "KdvOnayZamani",
                table: "AylikBeyanTutarlari",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KdvOncekiDevreden",
                table: "AylikBeyanTutarlari",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KdvSorumluIndirim",
                table: "AylikBeyanTutarlari",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KdvTecil",
                table: "AylikBeyanTutarlari",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KdvTeslimBedeli",
                table: "AylikBeyanTutarlari",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "KdvToplam",
                table: "AylikBeyanTutarlari",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KdvDevredenKaynak",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvDonemTipi",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvIade",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvIndirilecek",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvIstisnaTeslim",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvOdenecekKaynak",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvOnayZamani",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvOncekiDevreden",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvSorumluIndirim",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvTecil",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvTeslimBedeli",
                table: "AylikBeyanTutarlari");

            migrationBuilder.DropColumn(
                name: "KdvToplam",
                table: "AylikBeyanTutarlari");
        }
    }
}
