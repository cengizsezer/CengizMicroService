using CatalogService.Api.Infrastructure.Seeding;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace CatalogService.UnitTests.Ortak
{
    /// <summary>
    /// Yalnız LocalDB'de bir kilit alır/bırakır; tabloya, migration'a dokunmaz. LocalDB yoksa (Linux) atlanır.
    /// </summary>
    public class AcilisKilidiTests
    {
        private const string Yerel =
            @"Server=(localdb)\MSSQLLocalDB;Initial Catalog=olmayan_acilis_testi;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=20";

        private static bool LocalDbVar()
        {
            if (!OperatingSystem.IsWindows()) return false;
            try
            {
                using var b = new SqlConnection(Yerel.Replace("olmayan_acilis_testi", "master"));
                b.Open();
                return true;
            }
            catch (Exception) { return false; }
        }

        [Fact]
        public async Task Ikinci_surec_birincisi_birakana_kadar_bekler_ve_suresi_dolunca_hata_verir()
        {
            if (!LocalDbVar()) return;

            var ilk = await AcilisKilidi.AlAsync(Yerel, NullLogger.Instance);
            await Assert.ThrowsAsync<TimeoutException>(
                () => AcilisKilidi.AlAsync(Yerel, NullLogger.Instance, TimeSpan.FromMilliseconds(300)));

            var ikinci = AcilisKilidi.AlAsync(Yerel, NullLogger.Instance, TimeSpan.FromSeconds(20));
            await Task.Delay(500);
            Assert.False(ikinci.IsCompleted);

            await ilk.DisposeAsync();
            await (await ikinci).DisposeAsync();
        }
    }
}
