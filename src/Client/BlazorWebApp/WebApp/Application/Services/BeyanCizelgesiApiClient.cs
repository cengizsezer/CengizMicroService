using System.Net.Http.Json;
using System.Text.Json;
using WebApp.Shared.Dto.BeyanCizelgesi;

namespace WebApp.Application.Services
{
    /// <summary>
    /// Beyanname → Beyan Çizelgesi uçları (<c>/catalog/beyan-cizelgesi</c>). Her çağrı (sonuç, hata) döner;
    /// hata sunucunun <c>{ field, message }</c> gövdesindeki mesajdır.
    /// </summary>
    public interface IBeyanCizelgesiApiClient
    {
        Task<(CizelgeDto? Cizelge, string? Hata)> CizelgeAsync(int yil, int ay, CancellationToken ct = default);
        Task<(HucreSonucDto? Sonuc, string? Hata)> DurumKaydetAsync(DurumKaydetDto dto, CancellationToken ct = default);
        Task<(NotKaydetDto? Sonuc, string? Hata)> NotKaydetAsync(NotKaydetDto dto, CancellationToken ct = default);
        Task<(FirmaBeyanAyarlariDto? Sonuc, string? Hata)> FirmaAyarlariAsync(int firmaId, CancellationToken ct = default);
        Task<(FirmaBeyanAyarlariDto? Sonuc, string? Hata)> FirmaAyarlariKaydetAsync(int firmaId, FirmaBeyanAyarlariKaydetDto dto, CancellationToken ct = default);

        /// <summary>Seçili ayın .xlsx dökümü (ad sunucunun Content-Disposition'ından).</summary>
        Task<(string? DosyaAdi, byte[]? Icerik, string? Hata)> ExcelAsync(int yil, int ay, CancellationToken ct = default);
    }

    public class BeyanCizelgesiApiClient : IBeyanCizelgesiApiClient
    {
        private const string Kok = "/catalog/beyan-cizelgesi";
        private const string SunucuYok = "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.";
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly HttpClient _http;

        public BeyanCizelgesiApiClient(HttpClient http) => _http = http;

        public Task<(CizelgeDto? Cizelge, string? Hata)> CizelgeAsync(int yil, int ay, CancellationToken ct = default)
            => GonderAsync<CizelgeDto>(() => _http.GetAsync($"{Kok}?yil={yil}&ay={ay}", ct), ct);

        public Task<(HucreSonucDto? Sonuc, string? Hata)> DurumKaydetAsync(DurumKaydetDto dto, CancellationToken ct = default)
            => GonderAsync<HucreSonucDto>(() => _http.PutAsJsonAsync($"{Kok}/durum", dto, ct), ct);

        public Task<(NotKaydetDto? Sonuc, string? Hata)> NotKaydetAsync(NotKaydetDto dto, CancellationToken ct = default)
            => GonderAsync<NotKaydetDto>(() => _http.PutAsJsonAsync($"{Kok}/not", dto, ct), ct);

        public Task<(FirmaBeyanAyarlariDto? Sonuc, string? Hata)> FirmaAyarlariAsync(int firmaId, CancellationToken ct = default)
            => GonderAsync<FirmaBeyanAyarlariDto>(() => _http.GetAsync($"{Kok}/firmalar/{firmaId}", ct), ct);

        public Task<(FirmaBeyanAyarlariDto? Sonuc, string? Hata)> FirmaAyarlariKaydetAsync(int firmaId, FirmaBeyanAyarlariKaydetDto dto, CancellationToken ct = default)
            => GonderAsync<FirmaBeyanAyarlariDto>(() => _http.PutAsJsonAsync($"{Kok}/firmalar/{firmaId}", dto, ct), ct);

        /// <summary>Banka Ekstre'deki indirme kalıbı: baytlar döner, sayfa downloadFileFromBytes ile kaydeder.</summary>
        public async Task<(string? DosyaAdi, byte[]? Icerik, string? Hata)> ExcelAsync(int yil, int ay, CancellationToken ct = default)
        {
            try
            {
                using var resp = await _http.GetAsync($"{Kok}/excel?yil={yil}&ay={ay}", ct);
                if (!resp.IsSuccessStatusCode)
                    return (null, null, HataMesaji(await resp.Content.ReadAsStringAsync(ct)) ?? "Excel dosyası üretilemedi.");

                var ad = resp.Content.Headers.ContentDisposition?.FileNameStar
                         ?? resp.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                         ?? $"Beyan Cizelgesi {yil:D4}-{ay:D2}.xlsx";
                return (ad, await resp.Content.ReadAsByteArrayAsync(ct), null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return (null, null, SunucuYok);
            }
        }

        private static async Task<(T? Sonuc, string? Hata)> GonderAsync<T>(Func<Task<HttpResponseMessage>> istek, CancellationToken ct)
            where T : class
        {
            try
            {
                using var resp = await istek();
                var govde = await resp.Content.ReadAsStringAsync(ct);
                if (resp.IsSuccessStatusCode) return (JsonSerializer.Deserialize<T>(govde, Json), null);

                return (null, HataMesaji(govde) ?? $"İşlem yapılamadı ({(int)resp.StatusCode}).");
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

        private static string? HataMesaji(string govde)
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
