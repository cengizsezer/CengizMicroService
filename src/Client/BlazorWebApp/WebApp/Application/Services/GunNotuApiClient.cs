using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WebApp.Shared.Dto.Scheduling;

namespace WebApp.Application.Services
{
    public interface IGunNotuApiClient
    {
        /// <summary>Aralıktaki notlar (iki uç dahil).</summary>
        Task<(List<GunNotuDto>? Liste, string? Hata)> ListeAsync(DateOnly baslangic, DateOnly bitis, CancellationToken ct = default);

        /// <summary>
        /// Varsa güncelle, yoksa ekle. Metin boşsa sunucu o günün notunu siler: <c>Not</c> null, <c>Hata</c> null döner.
        /// </summary>
        Task<(GunNotuDto? Not, string? Hata)> KaydetAsync(DateOnly tarih, GunNotuKaydetDto dto, CancellationToken ct = default);
    }

    /// <summary>Takvim › gün notları (<c>/catalog/gun-notlari</c>); hata gövdesi <c>{ field, message }</c>.</summary>
    public class GunNotuApiClient : IGunNotuApiClient
    {
        private const string Kok = "/catalog/gun-notlari";
        private const string SunucuYok = "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.";

        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly HttpClient _http;

        public GunNotuApiClient(HttpClient http) => _http = http;

        private static string Gun(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public async Task<(List<GunNotuDto>? Liste, string? Hata)> ListeAsync(DateOnly baslangic, DateOnly bitis, CancellationToken ct = default)
        {
            try
            {
                using var resp = await _http.GetAsync($"{Kok}?baslangic={Gun(baslangic)}&bitis={Gun(bitis)}", ct);
                if (!resp.IsSuccessStatusCode) return (null, await HataAsync(resp, "Notlar alınamadı.", ct));
                return (await resp.Content.ReadFromJsonAsync<List<GunNotuDto>>(Json, ct) ?? new(), null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return (null, SunucuYok);
            }
        }

        public async Task<(GunNotuDto? Not, string? Hata)> KaydetAsync(DateOnly tarih, GunNotuKaydetDto dto, CancellationToken ct = default)
        {
            try
            {
                using var resp = await _http.PutAsJsonAsync($"{Kok}/{Gun(tarih)}", dto, Json, ct);
                if (resp.StatusCode == HttpStatusCode.NoContent) return (null, null); // boş metin → silindi
                if (!resp.IsSuccessStatusCode) return (null, await HataAsync(resp, "Not kaydedilemedi.", ct));
                return (await resp.Content.ReadFromJsonAsync<GunNotuDto>(Json, ct), null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return (null, SunucuYok);
            }
        }

        private static async Task<string> HataAsync(HttpResponseMessage resp, string varsayilan, CancellationToken ct)
        {
            if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return "Oturum süresi dolmuş ya da yetkiniz yok.";
            try
            {
                var govde = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
                if (govde.ValueKind == JsonValueKind.Object && govde.TryGetProperty("message", out var m)
                    && m.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(m.GetString()))
                    return m.GetString()!;
            }
            catch { /* gövde JSON değil */ }
            return varsayilan;
        }
    }
}
