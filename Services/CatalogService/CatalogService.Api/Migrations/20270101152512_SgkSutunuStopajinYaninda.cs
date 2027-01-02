using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogService.Api.Migrations
{
    /// <inheritdoc />
    public partial class SgkSutunuStopajinYaninda : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Yalnız varsayılan hâliyle duran tanımlar değişir: Tanımlar'da adı ya da sırası elle değiştirilmişse dokunulmaz.
            migrationBuilder.Sql(@"
UPDATE catalog.BeyannameTurleri SET Ad = N'SGK' WHERE Deger = N'SGK' AND Ad = N'SGK Primi';
IF EXISTS (SELECT 1 FROM catalog.BeyannameTurleri WHERE Deger = N'0003 STOPAJ MUHTASAR' AND Sira = 30)
   AND EXISTS (SELECT 1 FROM catalog.BeyannameTurleri WHERE Deger = N'0095 UCRET MUHTASAR' AND Sira = 40)
   AND EXISTS (SELECT 1 FROM catalog.BeyannameTurleri WHERE Deger = N'SGK' AND Sira = 50)
    UPDATE catalog.BeyannameTurleri SET Sira = CASE Deger WHEN N'SGK' THEN 40 ELSE 50 END WHERE Deger IN (N'SGK', N'0095 UCRET MUHTASAR');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE catalog.BeyannameTurleri SET Ad = N'SGK Primi' WHERE Deger = N'SGK' AND Ad = N'SGK';
IF EXISTS (SELECT 1 FROM catalog.BeyannameTurleri WHERE Deger = N'SGK' AND Sira = 40)
   AND EXISTS (SELECT 1 FROM catalog.BeyannameTurleri WHERE Deger = N'0095 UCRET MUHTASAR' AND Sira = 50)
    UPDATE catalog.BeyannameTurleri SET Sira = CASE Deger WHEN N'SGK' THEN 50 ELSE 40 END WHERE Deger IN (N'SGK', N'0095 UCRET MUHTASAR');");
        }
    }
}
