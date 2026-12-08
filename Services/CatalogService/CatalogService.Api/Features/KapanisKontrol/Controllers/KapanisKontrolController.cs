using CatalogService.Api.Features.KapanisKontrol.Domain;
using CatalogService.Api.Features.KapanisKontrol.Dtos;
using CatalogService.Api.Features.KapanisKontrol.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.Api.Features.KapanisKontrol.Controllers
{
    /// <summary>
    /// Firma Panosu → Kapanış Kontrolü. Rota <c>api/catalog/*</c> altında; gateway'in genel
    /// <c>/catalog/{everything}</c> kuralı kapsıyor, Ocelot değişmedi. Kural ihlali 400/404 + { field, message }.
    /// </summary>
    [ApiController]
    [Route("api/catalog/kapanis-kontrol")]
    [Authorize]
    public class KapanisKontrolController : ControllerBase
    {
        private readonly IKapanisKontrolService _service;

        public KapanisKontrolController(IKapanisKontrolService service) => _service = service;

        /// <summary>Aktif firmalar (seçiciler için).</summary>
        [HttpGet("firmalar")]
        public Task<ActionResult<List<FirmaSecenekDto>>> Firmalar(CancellationToken ct)
            => Calistir(() => _service.FirmalarAsync(ct));

        /// <param name="grup">Boş = hepsi.</param>
        [HttpGet("matris")]
        public Task<ActionResult<MatrisDto>> Matris([FromQuery] int yil, [FromQuery] int ay, [FromQuery] KontrolGrubu? grup, CancellationToken ct)
            => Calistir(() => _service.MatrisAsync(yil, ay, grup, ct));

        [HttpGet("firmalar/{firmaId:int}")]
        public Task<ActionResult<FirmaGorunumDto>> FirmaGorunum(int firmaId, [FromQuery] int yil, [FromQuery] int ay, CancellationToken ct)
            => Calistir(() => _service.FirmaGorunumAsync(firmaId, yil, ay, ct));

        /// <summary>Tek hücrenin durumu + notu. Bakılmadı + boş not kaydı siler.</summary>
        [HttpPut("durum")]
        public Task<ActionResult<DurumSonucDto>> Durum([FromBody] DurumKaydetDto istek, CancellationToken ct)
            => Calistir(() => _service.DurumKaydetAsync(istek, ct));

        [HttpGet("kalemler")]
        public Task<ActionResult<List<KalemDto>>> Kalemler(CancellationToken ct)
            => Calistir(() => _service.KalemlerAsync(ct));

        [HttpPost("kalemler")]
        public Task<ActionResult<KalemDto>> KalemOlustur([FromBody] KalemOlusturDto istek, CancellationToken ct)
            => Calistir(() => _service.KalemOlusturAsync(istek, ct));

        /// <summary>Pasife al / aktifleştir. Kalem silinmez.</summary>
        [HttpPut("kalemler/{kalemId:int}/aktif")]
        public Task<ActionResult<KalemDto>> KalemAktiflik(int kalemId, [FromBody] AktiflikDto istek, CancellationToken ct)
            => Calistir(() => _service.KalemAktiflikAsync(kalemId, istek.Aktif, ct));

        [HttpGet("atamalar")]
        public Task<ActionResult<AtamaMatrisiDto>> Atamalar([FromQuery] KontrolGrubu? grup, CancellationToken ct)
            => Calistir(() => _service.AtamalarAsync(grup, ct));

        [HttpPut("atamalar")]
        public Task<ActionResult<AtamaSonucDto>> Atama([FromBody] AtamaDto istek, CancellationToken ct)
            => Calistir(() => _service.AtamaAsync(istek, ct));

        /// <summary>Genel kalemi bütün aktif firmalara aç / kapat.</summary>
        [HttpPut("atamalar/kalem/{kalemId:int}")]
        public Task<ActionResult<AtamaSonucDto>> KalemTopluAtama(int kalemId, [FromBody] TopluAtamaDto istek, CancellationToken ct)
            => Calistir(() => _service.KalemTopluAtamaAsync(kalemId, istek.Atanmis, ct));

        /// <summary>"Bu firmaya tüm genel kalemleri ata" — yalnız eksik atamaları ekler.</summary>
        [HttpPost("atamalar/firma/{firmaId:int}/tum-genel")]
        public Task<ActionResult<AtamaSonucDto>> FirmayaTumGenelleriAta(int firmaId, CancellationToken ct)
            => Calistir(() => _service.FirmayaTumGenelleriAtaAsync(firmaId, ct));

        private async Task<ActionResult<T>> Calistir<T>(Func<Task<T>> is_)
        {
            try
            {
                return Ok(await is_());
            }
            catch (KapanisKontrolException ex)
            {
                return StatusCode(ex.Durum, new { field = ex.Field, message = ex.Message });
            }
        }
    }
}
