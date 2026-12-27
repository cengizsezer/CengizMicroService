using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat;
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

        public MutabakatController(IBordroFisMutabakatService bordro, IAylikMutabakatService aylik)
        {
            _bordro = bordro;
            _aylik = aylik;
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
