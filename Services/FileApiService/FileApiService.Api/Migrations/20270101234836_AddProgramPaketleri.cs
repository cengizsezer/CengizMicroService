using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FileApiService.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProgramPaketleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramPaketleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Surum = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DosyaAdi = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Boyut = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    YuklemeUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Yukleyen = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramPaketleri", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramPaketleri_Kod_Surum",
                table: "ProgramPaketleri",
                columns: new[] { "Kod", "Surum" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramPaketleri");
        }
    }
}
