using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Forms;

namespace WebApp.Application.Services
{
    public sealed record ProgramPaketDto(int Id, string Surum, string DosyaAdi, long Boyut, string Sha256, DateTime YuklemeUtc, string? Yukleyen);
    public sealed record ProgramDto(string Kod, string Ad, string Aciklama, List<string> Adimlar, List<ProgramPaketDto> Paketler);
    public sealed record ProgramIndirDto(string Url, string DosyaAdi);
    public sealed record GazeteDosyaDto(int Id, string DosyaAdi, long Boyut);

    /// <summary>
    /// Dosya servisinin Gerekli Programlar ve Resmî Gazete uçları. <see cref="FileApiService"/>'ten ayrı: paket yüklemesi
    /// dakikalar sürebilir, bu istemcinin süresi uzundur. Yazma metotları hatada mesaj döner.
    /// </summary>
    public interface IProgramDosyaApiClient
    {
        Task<List<ProgramDto>?> ProgramlarAsync(CancellationToken ct = default);
        Task<(ProgramIndirDto? Sonuc, string? Hata)> ProgramIndirAsync(string kod, CancellationToken ct = default);
        Task<string?> ProgramYukleAsync(string kod, IBrowserFile dosya, CancellationToken ct = default);
        Task<string?> ProgramSilAsync(string kod, int id, CancellationToken ct = default);
        Task<(GazeteDosyaDto? Sonuc, string? Hata)> GazeteIndirAsync(string adres, CancellationToken ct = default);
        Task<(GazeteDosyaDto? Sonuc, string? Hata)> GazeteYukleAsync(IBrowserFile dosya, CancellationToken ct = default);
    }

    /// <inheritdoc cref="IProgramDosyaApiClient"/>
    public class ProgramDosyaApiClient(HttpClient http) : IProgramDosyaApiClient
    {
        public const long EnBuyukPaket = 200L * 1024 * 1024, EnBuyukPdf = 20L * 1024 * 1024;

        public async Task<List<ProgramDto>?> ProgramlarAsync(CancellationToken ct = default)
        {
            try { return await http.GetFromJsonAsync<List<ProgramDto>>("programlar", ct); }
            catch (Exception) { return null; }
        }

        public Task<(ProgramIndirDto? Sonuc, string? Hata)> ProgramIndirAsync(string kod, CancellationToken ct = default)
            => IsteAsync<ProgramIndirDto>(() => http.GetAsync($"programlar/{kod}/indir", ct), ct);

        public async Task<string?> ProgramYukleAsync(string kod, IBrowserFile dosya, CancellationToken ct = default)
        {
            // Oturum token'ı 20 dakikalık: süresi dolmuşsa 80 MB'ı gönderdikten sonra değil, önce bu küçük istekte yenilensin.
            await ProgramlarAsync(ct);
            return (await GonderAsync<ProgramPaketDto>($"programlar/{kod}", dosya, EnBuyukPaket, ct)).Hata;
        }

        public async Task<string?> ProgramSilAsync(string kod, int id, CancellationToken ct = default)
        {
            try
            {
                using var y = await http.DeleteAsync($"programlar/{kod}/{id}", ct);
                return y.IsSuccessStatusCode ? null : await HataMesaji.OkuAsync(y, ct);
            }
            catch (Exception) { return HataMesaji.SunucuYok; }
        }

        public Task<(GazeteDosyaDto? Sonuc, string? Hata)> GazeteIndirAsync(string adres, CancellationToken ct = default)
            => IsteAsync<GazeteDosyaDto>(() => http.PostAsJsonAsync("resmi-gazete/indir", new { adres }, ct), ct);

        public Task<(GazeteDosyaDto? Sonuc, string? Hata)> GazeteYukleAsync(IBrowserFile dosya, CancellationToken ct = default)
            => GonderAsync<GazeteDosyaDto>("resmi-gazete/yukle", dosya, EnBuyukPdf, ct);

        private Task<(T? Sonuc, string? Hata)> GonderAsync<T>(string yol, IBrowserFile dosya, long sinir, CancellationToken ct) where T : class
        {
            if (dosya.Size > sinir) return Task.FromResult<(T?, string?)>((null, $"Dosya {sinir / 1024 / 1024} MB'tan büyük."));
            return IsteAsync<T>(async () =>
            {
                using var form = new MultipartFormDataContent();
                var parca = new StreamContent(dosya.OpenReadStream(sinir, ct));
                parca.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                form.Add(parca, "file", dosya.Name);
                return await http.PostAsync(yol, form, ct);
            }, ct);
        }

        private static async Task<(T? Sonuc, string? Hata)> IsteAsync<T>(Func<Task<HttpResponseMessage>> istek, CancellationToken ct) where T : class
        {
            try
            {
                using var y = await istek();
                return y.IsSuccessStatusCode ? (await y.Content.ReadFromJsonAsync<T>(cancellationToken: ct), null) : (null, await HataMesaji.OkuAsync(y, ct));
            }
            catch (Exception) { return (null, HataMesaji.SunucuYok); }
        }
    }
}
