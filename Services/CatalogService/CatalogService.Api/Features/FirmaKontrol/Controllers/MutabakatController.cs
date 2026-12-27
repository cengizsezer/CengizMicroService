using System.Text.Json;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.Api.Features.FirmaKontrol.Controllers
{
    /// <summary>
    /// Mutabakat alanının muavinli hesapları (saklanmaz, her istekte yeniden hesaplanır) ve elle girilen beyan/ekstre tutarları.
    /// </summary>
    [ApiController]
    [Route("api/catalog/firma-kontrol/{firmaId:int}")]
    [Authorize]
    public class MutabakatController : ControllerBase
    {
        private readonly IBordroFisMutabakatService _bordro;
        private readonly IAylikMutabakatService _aylik;
        private readonly IBeyannameService _beyanname;

        /// <summary>nginx'in istek sınırıyla aynı.</summary>
        private const long BeyannameEnFazlaBayt = 20 * 1024 * 1024;
        private const int BeyannameEnFazlaDosya = 60;

        public MutabakatController(IBordroFisMutabakatService bordro, IAylikMutabakatService aylik, IBeyannameService beyanname)
        {
            _bordro = bordro;
            _aylik = aylik;
            _beyanname = beyanname;
        }

        /// <summary>Bordro Mutabakatı'nın "Ay ay" ve "Yıl sonu" görünümleri. Muavin yoksa <c>Muavin</c> null.</summary>
        [HttpGet("bordro-ay-ay")]
        public Task<IActionResult> BordroAyAy(int firmaId, [FromQuery] int yil, CancellationToken ct)
            => Calistir(yil, 1, async () => Ok(await _bordro.HesaplaAsync(firmaId, yil, ct)));

        [HttpGet("aylik-mutabakat")]
        public Task<IActionResult> Aylik(int firmaId, [FromQuery] int yil, CancellationToken ct)
            => Calistir(yil, 1, async () => Ok(await _aylik.HesaplaAsync(firmaId, yil, ct)));

        [HttpPut("aylik-mutabakat/{ay:int}/beyan")]
        public Task<IActionResult> BeyanKaydet(int firmaId, int ay, [FromQuery] int yil, [FromBody] BeyanTutariKaydetDto istek, CancellationToken ct)
            => Calistir(yil, ay, async () => { await _aylik.BeyanKaydetAsync(firmaId, yil, ay, istek, ct); return NoContent(); });

        [HttpPut("aylik-mutabakat/{ay:int}/ekstre")]
        public Task<IActionResult> EkstreKaydet(int firmaId, int ay, [FromQuery] int yil, [FromBody] EkstreBakiyesiKaydetDto istek, CancellationToken ct)
            => Calistir(yil, ay, async () => { await _aylik.EkstreKaydetAsync(firmaId, yil, ay, istek, ct); return NoContent(); });

        /// <summary>
        /// KDV1 beyannamesi PDF'lerini okur, hiçbir şey saklamaz. Firma belgeden bulunduğu için adreste firma yok.
        /// <paramref name="secimler"/>: JSON <see cref="BeyannameSecimiDto"/> listesi (elle seçilen firma, onay).
        /// </summary>
        [HttpPost("~/api/catalog/firma-kontrol/beyanname/oku")]
        [RequestSizeLimit(BeyannameEnFazlaBayt)]
        public Task<IActionResult> BeyannameOku(List<IFormFile>? file, [FromForm] string? secimler, CancellationToken ct) => Beyanname(file, secimler, false, ct);

        /// <summary>Seçilen beyannameleri yeniden okuyup saklar; PDF'in kendisi saklanmaz.</summary>
        [HttpPost("~/api/catalog/firma-kontrol/beyanname/kaydet")]
        [RequestSizeLimit(BeyannameEnFazlaBayt)]
        public Task<IActionResult> BeyannameKaydet(List<IFormFile>? file, [FromForm] string? secimler, CancellationToken ct) => Beyanname(file, secimler, true, ct);

        private async Task<IActionResult> Beyanname(List<IFormFile>? file, string? secimler, bool kaydet, CancellationToken ct)
        {
            if (file is not { Count: > 0 }) return BadRequest(new { mesaj = "Dosya gönderilmedi." });
            if (file.Count > BeyannameEnFazlaDosya) return BadRequest(new { mesaj = $"Tek seferde en çok {BeyannameEnFazlaDosya} dosya seçin." });

            List<BeyannameSecimiDto> kararlar;
            try
            {
                kararlar = string.IsNullOrWhiteSpace(secimler) ? [] : JsonSerializer.Deserialize<List<BeyannameSecimiDto>>(secimler, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
            }
            catch (JsonException)
            {
                return BadRequest(new { mesaj = "Seçim bilgisi okunamadı." });
            }

            var dosyalar = new List<(string, byte[])>();
            foreach (var f in file)
            {
                using var bellek = new MemoryStream();
                await f.CopyToAsync(bellek, ct);
                dosyalar.Add((f.FileName, bellek.ToArray()));
            }
            return Ok(await _beyanname.IsleAsync(dosyalar, kararlar, kaydet, ct));
        }

        private async Task<IActionResult> Calistir(int yil, int ay, Func<Task<IActionResult>> is_)
        {
            if (yil is < 2000 or > 2100) return BadRequest(new { mesaj = "Geçerli bir yıl verin (yil=2000-2100)." });
            if (ay is < 1 or > 12) return BadRequest(new { mesaj = "Ay 1-12 arasında olmalı." });
            try
            {
                return await is_();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { mesaj = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { mesaj = ex.Message });
            }
        }
    }
}
