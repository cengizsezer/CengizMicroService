using FileApiService.Api.Api.Configuration;
using FileApiService.Api.Core.Abstractions;
using FileApiService.Api.Domain.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FileApiService.Api.ResmiGazete
{
    public sealed record ResmiGazeteIstek(string Adres);
    public sealed record ResmiGazeteSonuc(int Id, string DosyaAdi, long Boyut);

    public static class ResmiGazeteAdresi
    {
        /// <summary>Yalnız Resmî Gazete'nin kendi sitesindeki bir PDF. Sunucu başka hiçbir adrese istek göndermez.</summary>
        public static bool Gecerli(string? adres, out Uri uri) =>
            Uri.TryCreate(adres, UriKind.Absolute, out uri!)
            && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0
            && uri.Host is "www.resmigazete.gov.tr" or "resmigazete.gov.tr"
            && uri.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
    }

    public static class ResmiGazeteKaydi
    {
        public const string Istemci = "ResmiGazete";

        public static IServiceCollection AddResmiGazete(this IServiceCollection services)
        {
            services.AddHttpClient(Istemci, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(60);
                // Site, program adı göndermeyen isteğe yanıt vermiyor.
                c.DefaultRequestHeaders.UserAgent.ParseAdd("BelgeIndirici/1.0");
            })
            // Yönlendirme izlenmez: izinli adres başka bir siteye ya da iç ağa götüremesin.
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
            return services;
        }
    }

    /// <summary>
    /// Müşavir sayfasının tebliğ PDF'leri. Dosya burada saklanır, hangi belgeye ait olduğunu CatalogService bilir.
    /// Açma mevcut <c>download?id=</c> ucundandır.
    /// </summary>
    [ApiController]
    [Route("api/file/v1/resmi-gazete")]
    [Authorize(Policy = DosyaYetkisi.YonetimiDuzenle)]
    public class ResmiGazeteController(IHttpClientFactory http, IFileStorage depo, IFileCommandsRepository kayitlar, ILogger<ResmiGazeteController> log) : ControllerBase
    {
        private const int EnFazlaBayt = 20 * 1024 * 1024;

        [HttpPost("indir")]
        public async Task<IActionResult> Indir([FromBody] ResmiGazeteIstek istek, CancellationToken ct)
        {
            if (!ResmiGazeteAdresi.Gecerli(istek.Adres, out var uri))
                return BadRequest(new { message = "Yalnız https://www.resmigazete.gov.tr adresindeki PDF indirilebilir." });
            try
            {
                using var y = await http.CreateClient(ResmiGazeteKaydi.Istemci).GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!y.IsSuccessStatusCode)
                    return Hata($"Resmî Gazete belgeyi vermedi (yanıt {(int)y.StatusCode}). PDF'i elle yükleyebilirsiniz.");
                await using var s = await y.Content.ReadAsStreamAsync(ct);
                return await KaydetAsync(s, Path.GetFileName(uri.AbsolutePath), ct);
            }
            catch (Exception e) when (e is HttpRequestException or IOException || (e is OperationCanceledException && !ct.IsCancellationRequested))
            {
                log.LogWarning(e, "Resmî Gazete belgesi indirilemedi: {Adres}", uri);
                return Hata("Resmî Gazete'ye ulaşılamadı. Biraz sonra yeniden deneyin ya da PDF'i elle yükleyin.");
            }
        }

        [HttpPost("yukle")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Yukle(IFormFile file, CancellationToken ct)
        {
            await using var s = file.OpenReadStream();
            return await KaydetAsync(s, Path.GetFileName(file.FileName.Replace('\\', '/')), ct);
        }

        private async Task<IActionResult> KaydetAsync(Stream kaynak, string ad, CancellationToken ct)
        {
            using var ms = new MemoryStream();
            var tampon = new byte[81920];
            int n;
            while ((n = await kaynak.ReadAsync(tampon, ct)) > 0)
            {
                if (ms.Length + n > EnFazlaBayt) return BadRequest(new { message = "Dosya 20 MB'tan büyük." });
                ms.Write(tampon, 0, n);
            }
            if (!ms.GetBuffer().AsSpan(0, (int)ms.Length).StartsWith("%PDF-"u8)) return BadRequest(new { message = "Gelen dosya PDF değil; kaydedilmedi." });

            ad = string.Concat(ad.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_'));
            if (ad.Length > 150) ad = ad[^150..];
            var anahtar = $"resmi-gazete/{Guid.NewGuid():N}_{ad}";
            ms.Position = 0;
            await depo.UploadAsync(anahtar, ms, "application/pdf", ct);
            var id = await kayitlar.AddFileMetaAsync(new FileMetaDto
            {
                CompanyId = DosyaYetkisi.ResmiGazeteSahibi, Year = "0000", DeclType = "RESMIGAZETE", DocType = "resmi-gazete",
                Key = anahtar, FileName = ad, ContentType = "application/pdf", Length = ms.Length
            }, ct);
            return Ok(new ResmiGazeteSonuc(id, ad, ms.Length));
        }

        private ObjectResult Hata(string mesaj) => StatusCode(StatusCodes.Status502BadGateway, new { message = mesaj });
    }
}
