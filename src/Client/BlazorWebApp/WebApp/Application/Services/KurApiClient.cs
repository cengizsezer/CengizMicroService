using System.Globalization;
using System.Net;
using System.Text.Json;
using WebApp.Shared.Dto.Kur;

namespace WebApp.Application.Services
{
    /// <summary>
    /// TCMB kur uçları (gateway <c>/catalog/kur/...</c> → CatalogService <c>api/catalog/kur</c>). Her çağrı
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
        private const string Kok = "/catalog/kur";
        public const string SunucuYok = "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.";
        public const string HtmlGeldi = "Beklenmeyen yanıt (HTML) — API yolu yanlış olabilir.";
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

                // API yerine SPA'nın index.html'i (nginx fallback) 200 ile dönebilir:
                // "sunucuya ulaşılamadı" demek yanıltıcı, yol yanlıştır.
                if (HtmlMi(resp, govde))
                {
                    Console.Error.WriteLine($"[Kur] JSON beklenirken HTML geldi ({(int)resp.StatusCode}): {TamUrl(url)}");
                    return (null, HtmlGeldi, resp.StatusCode);
                }

                if (resp.IsSuccessStatusCode)
                {
                    try
                    {
                        return (JsonSerializer.Deserialize<T>(govde, Json), null, resp.StatusCode);
                    }
                    catch (JsonException ex)
                    {
                        Console.Error.WriteLine($"[Kur] Yanıt JSON olarak çözülemedi: {TamUrl(url)} — {ex.Message}");
                        return (null, "Beklenmeyen yanıt — kurlar okunamadı.", resp.StatusCode);
                    }
                }

                var hata = resp.StatusCode == HttpStatusCode.BadGateway
                    ? TcmbYok
                    : HataMesaji(govde) ?? $"Kurlar alınamadı ({(int)resp.StatusCode}).";
                return (null, hata, resp.StatusCode);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                Console.Error.WriteLine($"[Kur] İstek başarısız: {TamUrl(url)} — {ex.Message}");
                return (null, SunucuYok, null);
            }
        }

        private static bool HtmlMi(HttpResponseMessage resp, string govde)
            => resp.Content.Headers.ContentType?.MediaType == "text/html"
               || govde.AsSpan().TrimStart().StartsWith("<");

        private string TamUrl(string url)
            => _http.BaseAddress is null ? url : new Uri(_http.BaseAddress, url).ToString();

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
