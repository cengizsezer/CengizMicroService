using System.Data;
using Microsoft.Data.SqlClient;

namespace CatalogService.Api.Infrastructure.Seeding
{
    /// <summary>
    /// Migration + temizlik + seed'i süreçler arasında sıraya sokar.
    ///
    /// Yayında aynı imaj aynı anda en çok üç kez açılıyor: <c>up -d</c> hem CatalogService'i hem
    /// catalogseeder'ı başlatıyor, Jenkins'in "Seed Database" adımı da bir seeder daha çalıştırıyor. Hepsi
    /// migration uygulayıp aynı tabloları siliyor/dolduruyordu; EF Core 8'de migration kilidi yok, bu yüzden ikinci
    /// gelen "tablo zaten var" ya da deadlock hatası alabiliyordu.
    ///
    /// Kilit SQL Server'ın kendisinde (<c>sp_getapplock</c>, oturuma bağlı): süreç ölürse kendiliğinden
    /// bırakılır. <c>master</c> üzerinden alınır; veritabanı daha yokken de çalışır.
    /// </summary>
    public sealed class AcilisKilidi : IAsyncDisposable
    {
        private readonly SqlConnection _baglanti;
        private AcilisKilidi(SqlConnection baglanti) => _baglanti = baglanti;

        public static async Task<AcilisKilidi> AlAsync(
            string baglantiDizesi, ILogger logger, TimeSpan? bekleme = null, CancellationToken ct = default)
        {
            var sure = bekleme ?? TimeSpan.FromMinutes(10);
            var ayar = new SqlConnectionStringBuilder(baglantiDizesi);
            var kaynak = $"CatalogService.Acilis.{ayar.InitialCatalog}";
            ayar.InitialCatalog = "master";
            ayar.Pooling = false; // kapatınca oturum gerçekten bitsin, kilit havuzda kalmasın

            var baglanti = new SqlConnection(ayar.ConnectionString);
            try
            {
                await AcAsync(baglanti, logger, ct);

                await using var komut = baglanti.CreateCommand();
                komut.CommandText = "sp_getapplock";
                komut.CommandType = CommandType.StoredProcedure;
                komut.CommandTimeout = (int)sure.TotalSeconds + 30;
                komut.Parameters.AddWithValue("@Resource", kaynak);
                komut.Parameters.AddWithValue("@LockMode", "Exclusive");
                komut.Parameters.AddWithValue("@LockOwner", "Session");
                komut.Parameters.AddWithValue("@LockTimeout", (int)sure.TotalMilliseconds);
                var sonuc = komut.Parameters.Add("@Sonuc", SqlDbType.Int);
                sonuc.Direction = ParameterDirection.ReturnValue;

                logger.LogInformation("🔒 Açılış kilidi bekleniyor (migration ve seed aynı anda tek süreçte)...");
                await komut.ExecuteNonQueryAsync(ct);
                if ((int)sonuc.Value < 0)
                    throw new TimeoutException($"Açılış kilidi {sure.TotalMinutes:0.#} dakikada alınamadı (kod {sonuc.Value}).");

                logger.LogInformation("🔒 Açılış kilidi alındı.");
                return new AcilisKilidi(baglanti);
            }
            catch
            {
                await baglanti.DisposeAsync();
                throw;
            }
        }

        /// <summary>Konteynerler birlikte açılırken SQL Server birkaç saniye geç hazır olabiliyor.</summary>
        private static async Task AcAsync(SqlConnection baglanti, ILogger logger, CancellationToken ct)
        {
            const int enCok = 12;
            for (var deneme = 1; ; deneme++)
            {
                try { await baglanti.OpenAsync(ct); return; }
                catch (SqlException ex) when (deneme < enCok)
                {
                    logger.LogWarning("SQL Server henüz hazır değil ({Kod}); 5 sn sonra yeniden. {Deneme}/{EnCok}", ex.Number, deneme, enCok);
                    await Task.Delay(TimeSpan.FromSeconds(5), ct);
                }
            }
        }

        public ValueTask DisposeAsync() => _baglanti.DisposeAsync();
    }
}
