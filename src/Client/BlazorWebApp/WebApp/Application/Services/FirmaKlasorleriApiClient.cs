using System.Net.Http.Json;
using System.Text.Json;
using WebApp.Shared.Dto.FirmaKlasorleri;

namespace WebApp.Application.Services
{
    /// <summary>
    /// Firma Panosu → Dönem Klasörleri uçları (<c>/catalog/firma-klasorleri</c>). Her çağrı (sonuç, hata) döner;
    /// hata sunucunun <c>{ field, message }</c> gövdesindeki mesajdır.
    /// </summary>
    public interface IFirmaKlasorleriApiClient
    {
        Task<(KlasorAyarlariDto? Ayar, string? Hata)> AyarlarAsync(CancellationToken ct = default);
        Task<(FirmaKlasorOzetiDto? Ozet, string? Hata)> OzetAsync(int yil, KlasorTuru tur, int? donem, CancellationToken ct = default);
        Task<(FirmaKlasorSatiriDto? Satir, string? Hata)> TaramaKaydetAsync(KlasorTaramaKaydetDto dto, CancellationToken ct = default);
        Task<(KlasorAdiGuncelleDto? Sonuc, string? Hata)> KlasorAdiAsync(int firmaId, string? klasorAdi, CancellationToken ct = default);
    }

    public class FirmaKlasorleriApiClient : IFirmaKlasorleriApiClient
    {
        private const string Kok = "/catalog/firma-klasorleri";
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly HttpClient _http;

        public FirmaKlasorleriApiClient(HttpClient http) => _http = http;

        public Task<(KlasorAyarlariDto? Ayar, string? Hata)> AyarlarAsync(CancellationToken ct = default)
            => GonderAsync<KlasorAyarlariDto>(() => _http.GetAsync($"{Kok}/ayarlar", ct), ct);

        public Task<(FirmaKlasorOzetiDto? Ozet, string? Hata)> OzetAsync(int yil, KlasorTuru tur, int? donem, CancellationToken ct = default)
            => GonderAsync<FirmaKlasorOzetiDto>(
                () => _http.GetAsync($"{Kok}?yil={yil}&tur={(byte)tur}" + (donem is null ? "" : $"&donem={donem}"), ct), ct);

        public Task<(FirmaKlasorSatiriDto? Satir, string? Hata)> TaramaKaydetAsync(KlasorTaramaKaydetDto dto, CancellationToken ct = default)
            => GonderAsync<FirmaKlasorSatiriDto>(() => _http.PostAsJsonAsync($"{Kok}/taramalar", dto, ct), ct);

        public Task<(KlasorAdiGuncelleDto? Sonuc, string? Hata)> KlasorAdiAsync(int firmaId, string? klasorAdi, CancellationToken ct = default)
            => GonderAsync<KlasorAdiGuncelleDto>(
                () => _http.PutAsJsonAsync($"{Kok}/firmalar/{firmaId}/klasor-adi", new KlasorAdiGuncelleDto { KlasorAdi = klasorAdi }, ct), ct);

        private static async Task<(T? Sonuc, string? Hata)> GonderAsync<T>(Func<Task<HttpResponseMessage>> istek, CancellationToken ct)
            where T : class
        {
            try
            {
                using var resp = await istek();
                var govde = await resp.Content.ReadAsStringAsync(ct);
                if (resp.IsSuccessStatusCode) return (JsonSerializer.Deserialize<T>(govde, Json), null);

                return (null, Mesaj(govde) ?? $"İşlem yapılamadı ({(int)resp.StatusCode}).");
            }
            catch (Exception)
            {
                return (null, "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.");
            }
        }

        private static string? Mesaj(string govde)
        {
            try
            {
                using var belge = JsonDocument.Parse(govde);
                return belge.RootElement.ValueKind == JsonValueKind.Object && belge.RootElement.TryGetProperty("message", out var m)
                    ? m.GetString()
                    : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
