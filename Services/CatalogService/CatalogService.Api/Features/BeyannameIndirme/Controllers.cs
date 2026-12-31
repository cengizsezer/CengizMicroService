using CatalogService.Api.Features.Ajanlar;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CatalogService.Api.Features.BeyannameIndirme
{
    public sealed class IndirmeHatasiFiltresi : ExceptionFilterAttribute
    {
        public override void OnException(ExceptionContext c)
        {
            if (c.Exception is not IndirmeKuralHatasi h) return;
            c.Result = new ObjectResult(new { message = h.Message }) { StatusCode = h.Kod };
            c.ExceptionHandled = true;
        }
    }

    /// <summary>Beyanname → Toplu Beyanname İndir. Rota gateway'in genel <c>/catalog/{everything}</c> kuralından geçer.</summary>
    [ApiController]
    [Route("api/catalog/beyanname-indirme")]
    [Authorize(Policy = AjanPolitikalari.YalnizInsan)]
    [IndirmeHatasiFiltresi]
    public class BeyannameIndirmeController : ControllerBase
    {
        private readonly IndirmeServisi _s;
        private readonly TakipBaglayici _takip;
        public BeyannameIndirmeController(IndirmeServisi s, TakipBaglayici takip) => (_s, _takip) = (s, takip);

        /// <summary>Takip'e bağlanmamış belgeler için ne yapılacağı; yazmaz.</summary>
        [HttpGet("takip")]
        public Task<TakipRaporu> TakipOnizle(CancellationToken ct) => _takip.OnizleAsync(User, ct);

        [HttpPost("takip")]
        public Task<TakipRaporu> TakibeIsle([FromBody] TakipIstegi istek, CancellationToken ct) => _takip.UygulaAsync(User, istek.BelgeIdler, ct);

        [HttpGet]
        public Task<EkranDto> Ekran([FromQuery] DateOnly baslangic, [FromQuery] DateOnly bitis, CancellationToken ct) => _s.EkranAsync(User, baslangic, bitis, ct);

        [HttpPost("is")]
        public async Task<IActionResult> Baslat([FromBody] YeniIsDto istek, CancellationToken ct) => Ok(new { id = await _s.BaslatAsync(User, istek, ct) });

        [HttpPost("is/{id:guid}/iptal")]
        public async Task<IActionResult> Iptal(Guid id, CancellationToken ct) { await _s.IptalAsync(User, id, ct); return NoContent(); }

        [HttpGet("belge/{id:guid}")]
        public async Task<IActionResult> Belge(Guid id, CancellationToken ct)
        {
            var (ad, pdf) = await _s.BelgeAsync(User, id, ct);
            Response.Headers.CacheControl = "no-store";
            return File(pdf, "application/pdf", ad);
        }

        [HttpPost("zip")]
        public async Task<IActionResult> Zip([FromBody] ZipIstegi istek, CancellationToken ct)
        {
            Response.Headers.CacheControl = "no-store";
            return File(await _s.ZipAsync(User, istek.BelgeIdler, ct), "application/zip", "Beyannameler.zip");
        }
    }

    /// <summary>Ofisteki programın uçları: iş alma, durum yazma, belge yükleme. Okuma ucu yok.</summary>
    [ApiController]
    [Route("api/catalog/beyanname-indirme/ajan")]
    [Authorize(Policy = AjanPolitikalari.YalnizBeyannameAjani)]
    [IndirmeHatasiFiltresi]
    public class BeyannameAjanController : ControllerBase
    {
        private readonly IndirmeServisi _s;
        public BeyannameAjanController(IndirmeServisi s) => _s = s;
        private string AjanId => AjanKimligi.AjanId(User);

        [HttpPost("yokla")]
        public Task<YoklamaYaniti> Yokla([FromBody] YoklamaDto d, CancellationToken ct) => _s.YoklaAsync(AjanId, d, ct);

        [HttpPost("is/{isId:guid}/firma/{firmaId:int}")]
        public async Task<IActionResult> Firma(Guid isId, int firmaId, [FromBody] FirmaBildirimi d, CancellationToken ct) { await _s.FirmaBildirAsync(AjanId, isId, firmaId, d, ct); return NoContent(); }

        [HttpPost("is/{isId:guid}/firma/{firmaId:int}/belge")]
        [RequestSizeLimit(IndirmeServisi.EnBuyukBelge + 64 * 1024)]
        public async Task<IActionResult> Belge(Guid isId, int firmaId, [FromQuery] BelgeBilgisi bilgi, CancellationToken ct)
        {
            using var bellek = new MemoryStream();
            await Request.Body.CopyToAsync(bellek, ct);
            return Ok(new { yeni = await _s.BelgeEkleAsync(AjanId, isId, firmaId, bilgi, bellek.ToArray(), ct) });
        }

        [HttpPost("is/{isId:guid}/bitti")]
        public async Task<IActionResult> Bitti(Guid isId, [FromBody] BitisBildirimi d, CancellationToken ct) { await _s.BitirAsync(AjanId, isId, d, ct); return NoContent(); }
    }
}
