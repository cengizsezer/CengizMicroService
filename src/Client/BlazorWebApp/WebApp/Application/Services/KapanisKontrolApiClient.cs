using System.Net.Http.Json;
using System.Text.Json;
using WebApp.Shared.Dto.KapanisKontrol;

namespace WebApp.Application.Services
{
    /// <summary>
    /// Firma Panosu → Kapanış Kontrolü uçları (<c>/catalog/kapanis-kontrol</c>). Her çağrı
    /// (sonuç, hata) döner; hata sunucunun <c>{ field, message }</c> gövdesindeki mesajdır.
    /// </summary>
    public interface IKapanisKontrolApiClient
    {
        Task<(List<FirmaSecenekDto>? Liste, string? Hata)> FirmalarAsync(CancellationToken ct = default);
        Task<(MatrisDto? Matris, string? Hata)> MatrisAsync(int yil, int ay, KontrolGrubu? grup, CancellationToken ct = default);
        Task<(FirmaGorunumDto? Gorunum, string? Hata)> FirmaGorunumAsync(int firmaId, int yil, int ay, CancellationToken ct = default);
        Task<(DurumSonucDto? Sonuc, string? Hata)> DurumKaydetAsync(DurumKaydetDto dto, CancellationToken ct = default);

        Task<(List<KalemDto>? Liste, string? Hata)> KalemlerAsync(CancellationToken ct = default);

        /// <returns>Hata varsa <c>Alan</c> sunucunun işaret ettiği form alanıdır (ad, kisaAd…).</returns>
        Task<(KalemDto? Kalem, string? Hata, string? Alan)> KalemOlusturAsync(KalemOlusturDto dto, CancellationToken ct = default);
        Task<(KalemDto? Kalem, string? Hata)> KalemAktiflikAsync(int kalemId, bool aktif, CancellationToken ct = default);

        Task<(AtamaMatrisiDto? Matris, string? Hata)> AtamalarAsync(KontrolGrubu? grup, CancellationToken ct = default);
        Task<(AtamaSonucDto? Sonuc, string? Hata)> AtamaAsync(int firmaId, int kalemId, bool atanmis, CancellationToken ct = default);
        Task<(AtamaSonucDto? Sonuc, string? Hata)> KalemTopluAtamaAsync(int kalemId, bool atanmis, CancellationToken ct = default);
        Task<(AtamaSonucDto? Sonuc, string? Hata)> FirmayaTumGenelleriAtaAsync(int firmaId, CancellationToken ct = default);
    }

    public class KapanisKontrolApiClient : IKapanisKontrolApiClient
    {
        private const string Kok = "/catalog/kapanis-kontrol";
        private const string SunucuYok = "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.";
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly HttpClient _http;

        public KapanisKontrolApiClient(HttpClient http) => _http = http;

        public Task<(List<FirmaSecenekDto>? Liste, string? Hata)> FirmalarAsync(CancellationToken ct = default)
            => GonderAsync<List<FirmaSecenekDto>>(() => _http.GetAsync($"{Kok}/firmalar", ct), ct);

        public Task<(MatrisDto? Matris, string? Hata)> MatrisAsync(int yil, int ay, KontrolGrubu? grup, CancellationToken ct = default)
            => GonderAsync<MatrisDto>(() => _http.GetAsync($"{Kok}/matris?yil={yil}&ay={ay}" + (grup is null ? "" : $"&grup={(byte)grup}"), ct), ct);

        public Task<(FirmaGorunumDto? Gorunum, string? Hata)> FirmaGorunumAsync(int firmaId, int yil, int ay, CancellationToken ct = default)
            => GonderAsync<FirmaGorunumDto>(() => _http.GetAsync($"{Kok}/firmalar/{firmaId}?yil={yil}&ay={ay}", ct), ct);

        public Task<(DurumSonucDto? Sonuc, string? Hata)> DurumKaydetAsync(DurumKaydetDto dto, CancellationToken ct = default)
            => GonderAsync<DurumSonucDto>(() => _http.PutAsJsonAsync($"{Kok}/durum", dto, ct), ct);

        public Task<(List<KalemDto>? Liste, string? Hata)> KalemlerAsync(CancellationToken ct = default)
            => GonderAsync<List<KalemDto>>(() => _http.GetAsync($"{Kok}/kalemler", ct), ct);

        public async Task<(KalemDto? Kalem, string? Hata, string? Alan)> KalemOlusturAsync(KalemOlusturDto dto, CancellationToken ct = default)
        {
            try
            {
                using var resp = await _http.PostAsJsonAsync($"{Kok}/kalemler", dto, ct);
                var govde = await resp.Content.ReadAsStringAsync(ct);
                if (resp.IsSuccessStatusCode) return (JsonSerializer.Deserialize<KalemDto>(govde, Json), null, null);

                var (mesaj, alan) = HataCoz(govde);
                return (null, mesaj ?? "Kayıt yapılamadı.", alan);
            }
            catch (Exception)
            {
                return (null, SunucuYok, null);
            }
        }

        public Task<(KalemDto? Kalem, string? Hata)> KalemAktiflikAsync(int kalemId, bool aktif, CancellationToken ct = default)
            => GonderAsync<KalemDto>(() => _http.PutAsJsonAsync($"{Kok}/kalemler/{kalemId}/aktif", new { aktif }, ct), ct);

        public Task<(AtamaMatrisiDto? Matris, string? Hata)> AtamalarAsync(KontrolGrubu? grup, CancellationToken ct = default)
            => GonderAsync<AtamaMatrisiDto>(() => _http.GetAsync($"{Kok}/atamalar" + (grup is null ? "" : $"?grup={(byte)grup}"), ct), ct);

        public Task<(AtamaSonucDto? Sonuc, string? Hata)> AtamaAsync(int firmaId, int kalemId, bool atanmis, CancellationToken ct = default)
            => GonderAsync<AtamaSonucDto>(() => _http.PutAsJsonAsync($"{Kok}/atamalar", new { firmaId, kalemId, atanmis }, ct), ct);

        public Task<(AtamaSonucDto? Sonuc, string? Hata)> KalemTopluAtamaAsync(int kalemId, bool atanmis, CancellationToken ct = default)
            => GonderAsync<AtamaSonucDto>(() => _http.PutAsJsonAsync($"{Kok}/atamalar/kalem/{kalemId}", new { atanmis }, ct), ct);

        public Task<(AtamaSonucDto? Sonuc, string? Hata)> FirmayaTumGenelleriAtaAsync(int firmaId, CancellationToken ct = default)
            => GonderAsync<AtamaSonucDto>(() => _http.PostAsync($"{Kok}/atamalar/firma/{firmaId}/tum-genel", null, ct), ct);

        private static async Task<(T? Sonuc, string? Hata)> GonderAsync<T>(Func<Task<HttpResponseMessage>> istek, CancellationToken ct)
            where T : class
        {
            try
            {
                using var resp = await istek();
                var govde = await resp.Content.ReadAsStringAsync(ct);
                if (resp.IsSuccessStatusCode) return (JsonSerializer.Deserialize<T>(govde, Json), null);

                return (null, HataCoz(govde).Mesaj ?? $"İşlem yapılamadı ({(int)resp.StatusCode}).");
            }
            catch (Exception)
            {
                return (null, SunucuYok);
            }
        }

        private static (string? Mesaj, string? Alan) HataCoz(string govde)
        {
            try
            {
                using var belge = JsonDocument.Parse(govde);
                var kok = belge.RootElement;
                if (kok.ValueKind != JsonValueKind.Object) return (null, null);
                var mesaj = kok.TryGetProperty("message", out var m) ? m.GetString() : null;
                var alan = kok.TryGetProperty("field", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
                return (mesaj, alan);
            }
            catch (JsonException)
            {
                return (null, null);
            }
        }
    }
}
