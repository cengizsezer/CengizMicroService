using System.Net.Http.Json;
using System.Text.Json;
using WebApp.Shared.Dto.Musavir;

namespace WebApp.Application.Services
{
    /// <summary>Müşavir sayfası. Yazma metotları hatada kullanıcıya gösterilecek mesajı, başarıda <c>null</c> döner.</summary>
    public interface IMusavirApiClient
    {
        Task<MusavirDto?> HepsiAsync(CancellationToken ct = default);
        Task<List<MusavirGecmisDto>?> GecmisAsync(int? kalemId, int? kartId, CancellationToken ct = default);
        Task<string?> DegerKaydetAsync(int kalemId, int yil, MusavirDegerKaydetDto dto, CancellationToken ct = default);
        Task<string?> IcerikKaydetAsync(int kartId, int yil, string metin, CancellationToken ct = default);
        Task<string?> YilEkleAsync(int yil, decimal? yenidenDegerleme, CancellationToken ct = default);
        Task<string?> BelgeKaydetAsync(int? id, MusavirBelgeKaydetDto dto, CancellationToken ct = default);
        Task<string?> DosyaBaglaAsync(int belgeId, int dosyaId, CancellationToken ct = default);
    }

    /// <inheritdoc cref="IMusavirApiClient"/>
    public class MusavirApiClient(HttpClient http) : IMusavirApiClient
    {
        private const string Kok = "/catalog/musavir";

        public Task<MusavirDto?> HepsiAsync(CancellationToken ct = default) => OkuAsync<MusavirDto>(Kok, ct);

        public Task<List<MusavirGecmisDto>?> GecmisAsync(int? kalemId, int? kartId, CancellationToken ct = default)
            => OkuAsync<List<MusavirGecmisDto>>($"{Kok}/gecmis?" + (kalemId is { } k ? $"kalemId={k}" : $"kartId={kartId}"), ct);

        public Task<string?> DegerKaydetAsync(int kalemId, int yil, MusavirDegerKaydetDto dto, CancellationToken ct = default)
            => YazAsync(() => http.PutAsJsonAsync($"{Kok}/kalem/{kalemId}/{yil}", dto, ct), ct);

        public Task<string?> IcerikKaydetAsync(int kartId, int yil, string metin, CancellationToken ct = default)
            => YazAsync(() => http.PutAsJsonAsync($"{Kok}/kart/{kartId}/{yil}", new { metin }, ct), ct);

        public Task<string?> YilEkleAsync(int yil, decimal? yenidenDegerleme, CancellationToken ct = default)
            => YazAsync(() => http.PostAsJsonAsync($"{Kok}/yil", new { yil, yenidenDegerleme }, ct), ct);

        public Task<string?> BelgeKaydetAsync(int? id, MusavirBelgeKaydetDto dto, CancellationToken ct = default)
            => YazAsync(() => id is null ? http.PostAsJsonAsync($"{Kok}/belge", dto, ct) : http.PutAsJsonAsync($"{Kok}/belge/{id}", dto, ct), ct);

        public Task<string?> DosyaBaglaAsync(int belgeId, int dosyaId, CancellationToken ct = default)
            => YazAsync(() => http.PutAsJsonAsync($"{Kok}/belge/{belgeId}/dosya", new { dosyaId }, ct), ct);

        private async Task<T?> OkuAsync<T>(string yol, CancellationToken ct) where T : class
        {
            try { return await http.GetFromJsonAsync<T>(yol, ct); }
            catch (Exception) { return null; }
        }

        private static async Task<string?> YazAsync(Func<Task<HttpResponseMessage>> istek, CancellationToken ct)
        {
            try
            {
                using var y = await istek();
                return y.IsSuccessStatusCode ? null : await HataMesaji.OkuAsync(y, ct);
            }
            catch (Exception) { return HataMesaji.SunucuYok; }
        }
    }

    /// <summary>Servislerin <c>{ message }</c> hata gövdesini kullanıcı mesajına çevirir.</summary>
    internal static class HataMesaji
    {
        public const string SunucuYok = "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.";

        public static async Task<string> OkuAsync(HttpResponseMessage y, CancellationToken ct)
        {
            if (y.StatusCode == System.Net.HttpStatusCode.Forbidden) return "Bu işlem için yetkiniz yok.";
            if (y.StatusCode == System.Net.HttpStatusCode.RequestEntityTooLarge) return "Dosya izin verilen boyuttan büyük.";
            try
            {
                using var b = JsonDocument.Parse(await y.Content.ReadAsStringAsync(ct));
                if (b.RootElement.ValueKind == JsonValueKind.Object && b.RootElement.TryGetProperty("message", out var m) && m.GetString() is { Length: > 0 } s) return s;
            }
            catch (JsonException) { }
            return $"İşlem yapılamadı (yanıt {(int)y.StatusCode}).";
        }
    }
}
