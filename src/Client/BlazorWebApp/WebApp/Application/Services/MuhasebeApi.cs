using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using WebApp.Application.Services.Interfaces;
using WebApp.Shared.Dto.Muhasebe;

namespace WebApp.Application.Services
{
    /// <summary>
    /// Muhasebe modülü istemcisi. Gateway <c>/catalog/{everything}</c> route'u ile
    /// <c>api/catalog/*</c>'a bağlanır, bu yüzden önek <c>/catalog/muhasebe</c>'dir.
    /// </summary>
    public class MuhasebeApi : IMuhasebeApi
    {
        private const string HesapPlani = "/catalog/muhasebe/hesap-plani";
        private const string BankaKodlari = "/catalog/muhasebe/banka-kodlari";

        private readonly HttpClient _http;

        public MuhasebeApi(HttpClient http) => _http = http;

        // ---- Hesap planı ----

        public async Task<(bool Basarili, int Adet, string? Mesaj)> TekDuzenPlaniYukleAsync(
            CancellationToken ct = default)
        {
            try
            {
                var yanit = await _http.PostAsync($"{HesapPlani}/tek-duzen-yukle", content: null, ct);
                var govde = await yanit.Content.ReadAsStringAsync(ct);
                var mesaj = MesajCikar(govde);

                if (!yanit.IsSuccessStatusCode)
                    return (false, 0, mesaj ?? $"Yükleme başarısız ({(int)yanit.StatusCode}).");

                var adet = 0;
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(govde);
                    if (doc.RootElement.TryGetProperty("adet", out var a)) adet = a.GetInt32();
                }
                catch (System.Text.Json.JsonException) { }

                return (true, adet, mesaj);
            }
            catch (Exception)
            {
                return (false, 0, "Sunucuya ulaşılamadı; hesap planı yüklenemedi.");
            }
        }

        /// <summary>Sunucunun <c>{ message }</c> gövdesini çıkarır; JSON değilse null.</summary>
        private static string? MesajCikar(string govde)
        {
            if (string.IsNullOrWhiteSpace(govde)) return null;

            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(govde);
                return doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() : null;
            }
            catch (System.Text.Json.JsonException)
            {
                return null;
            }
        }

        public async Task<List<HesapPlaniDto>> GetHesapPlaniAsync(CancellationToken ct = default)
            => (await GetHesapPlaniSonucAsync(ct)).Liste;

        /// <summary>
        /// Hata yutulmaz, çağırana bildirilir: "istek başarısız" ile "kayıt yok" farklı
        /// ekranlar gerektiriyor (KARARLAR §83). Liste her iki durumda da boş döner ki
        /// çağıran null kontrolü yapmak zorunda kalmasın.
        /// </summary>
        public async Task<(List<HesapPlaniDto> Liste, bool Basarili)> GetHesapPlaniSonucAsync(
            CancellationToken ct = default)
        {
            try
            {
                var liste = await _http.GetFromJsonAsync<List<HesapPlaniDto>>(HesapPlani, ct);
                return (liste ?? new(), true);
            }
            catch (Exception)
            {
                return (new(), false);
            }
        }

        public Task<HesapPlaniDto?> GetHesapAsync(int id, CancellationToken ct = default)
            => GetOrNull<HesapPlaniDto>($"{HesapPlani}/{id}", ct);

        public Task<(SonrakiKodDto? Veri, string? Hata)> GetSonrakiKodAsync(int ustId, CancellationToken ct = default)
            => GonderAsync<SonrakiKodDto>(() => _http.GetAsync($"{HesapPlani}/{ustId}/sonraki-kod", ct));

        public Task<(List<BosKebirDto>? Veri, string? Hata)> GetBosKebirlerAsync(int grupId, CancellationToken ct = default)
            => GonderAsync<List<BosKebirDto>>(() => _http.GetAsync($"{HesapPlani}/{grupId}/bos-kebirler", ct));

        public async Task<List<BankaKoduDto>> GetBankaKodlariAsync(CancellationToken ct = default)
            => await GetOrNull<List<BankaKoduDto>>(BankaKodlari, ct) ?? new();

        public Task<(HesapPlaniDto? Veri, string? Hata)> CreateHesapAsync(HesapPlaniCreateDto dto, CancellationToken ct = default)
            => GonderAsync<HesapPlaniDto>(() => _http.PostAsJsonAsync(HesapPlani, dto, ct));

        public Task<(HesapPlaniDto? Veri, string? Hata)> UpdateHesapAsync(int id, HesapPlaniUpdateDto dto, CancellationToken ct = default)
            => GonderAsync<HesapPlaniDto>(() => _http.PutAsJsonAsync($"{HesapPlani}/{id}", dto, ct));

        public Task<(HesapPlaniDto? Veri, string? Hata)> PasifeAlAsync(int id, CancellationToken ct = default)
            => GonderAsync<HesapPlaniDto>(() => _http.PatchAsync($"{HesapPlani}/{id}/pasif", content: null, ct));

        public async Task<List<HesapPlaniDto>> GetHareketGorenlerAsync(CancellationToken ct = default)
            => await GetOrNull<List<HesapPlaniDto>>($"{HesapPlani}/hareket-gorenler", ct) ?? new();

        // ---- Yardımcılar ----

        private async Task<T?> GetOrNull<T>(string url, CancellationToken ct)
        {
            try
            {
                using var resp = await _http.GetAsync(url, ct);
                if (!resp.IsSuccessStatusCode) return default;
                return await resp.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
            }
            catch (Exception)
            {
                return default;
            }
        }

        /// <summary>
        /// İsteği gönderir; başarısızsa sunucunun <c>{ field, message }</c> gövdesindeki
        /// Türkçe mesajı çıkarır. Ham exception/JSON ekrana basılmaz.
        /// </summary>
        private static async Task<(T? Veri, string? Hata)> GonderAsync<T>(Func<Task<HttpResponseMessage>> istek)
        {
            try
            {
                using var resp = await istek();

                if (resp.IsSuccessStatusCode)
                {
                    if (resp.StatusCode == HttpStatusCode.NoContent) return (default, null);
                    return (await resp.Content.ReadFromJsonAsync<T>(), null);
                }

                if (resp.StatusCode == HttpStatusCode.NotFound)
                    return (default, "Kayıt bulunamadı. Sayfayı yenileyip tekrar deneyin.");

                var govde = await resp.Content.ReadAsStringAsync();
                return (default, MesajCoz(govde) ?? "İşlem tamamlanamadı. Lütfen tekrar deneyin.");
            }
            catch (Exception)
            {
                return (default, "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.");
            }
        }

        /// <summary>Sunucunun döndüğü <c>{ "field": "...", "message": "..." }</c> gövdesinden mesajı alır.</summary>
        private static string? MesajCoz(string? govde)
        {
            if (string.IsNullOrWhiteSpace(govde)) return null;

            try
            {
                using var doc = JsonDocument.Parse(govde);
                if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;

                foreach (var alan in new[] { "message", "detail", "title" })
                    if (doc.RootElement.TryGetProperty(alan, out var v) && v.ValueKind == JsonValueKind.String)
                        return v.GetString();

                return null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
