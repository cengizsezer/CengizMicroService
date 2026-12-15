using System.Globalization;
using System.Net;
using System.Text.Json;
using WebApp.Shared.Dto.Kur;

namespace WebApp.Application.Services
{
    /// <summary>
    /// TCMB kur uçları (gateway <c>/kur/...</c> → CatalogService <c>api/kur</c>). Her çağrı
    /// (sonuç, hata) döner. 502 = sunucu TCMB'ye ulaşamadı; ayrı ve anlaşılır bir mesajla döner.
    /// </summary>
    public interface IKurApiClient
    {
        /// <summary>DB'deki en yeni bülten. Hiç bülten yoksa (null, null).</summary>
        Task<(KurBulteniDto? Bulten, string? Hata)> SonBultenAsync(CancellationToken ct = default);

        Task<(BultenSonucDto? Sonuc, string? Hata)> BultenAsync(DateOnly tarih, CancellationToken ct = default);

        Task<(List<AySonuDto>? Aylar, string? Hata)> AySonuAsync(int yil, CancellationToken ct = default);
    }

    public class KurApiClient : IKurApiClient
    {
        private const string Kok = "/kur";
        public const string SunucuYok = "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.";
        public const string TcmbYok = "TCMB'ye şu an ulaşılamıyor; kurlar alınamadı. Biraz sonra tekrar deneyin.";
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly HttpClient _http;

        public KurApiClient(HttpClient http) => _http = http;

        public async Task<(KurBulteniDto? Bulten, string? Hata)> SonBultenAsync(CancellationToken ct = default)
        {
            var (bulten, hata, durum) = await GetirAsync<KurBulteniDto>($"{Kok}/son-bulten", ct);
            return durum == HttpStatusCode.NotFound ? (null, null) : (bulten, hata);
        }

        public async Task<(BultenSonucDto? Sonuc, string? Hata)> BultenAsync(DateOnly tarih, CancellationToken ct = default)
        {
            var gun = tarih.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var (sonuc, hata, _) = await GetirAsync<BultenSonucDto>($"{Kok}/bulten?tarih={gun}", ct);
            return (sonuc, hata);
        }

        public async Task<(List<AySonuDto>? Aylar, string? Hata)> AySonuAsync(int yil, CancellationToken ct = default)
        {
            var (aylar, hata, _) = await GetirAsync<List<AySonuDto>>($"{Kok}/ay-sonu?yil={yil}", ct);
            return (aylar, hata);
        }

        private async Task<(T? Sonuc, string? Hata, HttpStatusCode? Durum)> GetirAsync<T>(string url, CancellationToken ct)
            where T : class
        {
            try
            {
                using var resp = await _http.GetAsync(url, ct);
                var govde = await resp.Content.ReadAsStringAsync(ct);
                if (resp.IsSuccessStatusCode) return (JsonSerializer.Deserialize<T>(govde, Json), null, resp.StatusCode);

                var hata = resp.StatusCode == HttpStatusCode.BadGateway
                    ? TcmbYok
                    : HataMesaji(govde) ?? $"Kurlar alınamadı ({(int)resp.StatusCode}).";
                return (null, hata, resp.StatusCode);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                return (null, SunucuYok, null);
            }
        }

        private static string? HataMesaji(string govde)
        {
            try
            {
                using var belge = JsonDocument.Parse(govde);
                return belge.RootElement.ValueKind == JsonValueKind.Object
                       && belge.RootElement.TryGetProperty("message", out var m)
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
