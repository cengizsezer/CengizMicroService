using CatalogService.Api.Features.FirmaKlasorleri.Domain;
using CatalogService.Api.Features.FirmaKlasorleri.Dtos;
using CatalogService.Api.Features.FirmaKlasorleri.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.Api.Features.FirmaKlasorleri.Controllers
{
    /// <summary>
    /// Firma Panosu → Dönem Klasörleri. Gateway'in genel <c>/catalog/{everything}</c> kuralı kapsıyor, Ocelot değişmedi.
    /// Kural ihlali 400, firma yok/pasif 404 + <c>{ field, message }</c>.
    /// </summary>
    [ApiController]
    [Route("api/catalog/firma-klasorleri")]
    [Authorize]
    public class FirmaKlasorleriController : ControllerBase
    {
        private readonly IFirmaKlasorleriService _service;

        public FirmaKlasorleriController(IFirmaKlasorleriService service) => _service = service;

        /// <summary>Alt klasör listesi, sayılmayan dosyalar, kök yol metni, varsayılan yıl.</summary>
        [HttpGet("ayarlar")]
        public Task<ActionResult<KlasorAyarlariDto>> Ayarlar()
            => Calistir(() => Task.FromResult(_service.Ayarlar()));

        /// <summary>Bütün aktif firmaların seçili dönemdeki son taraması ve yılın dönemleri.</summary>
        /// <param name="yil">Boş = varsayılan yıl.</param>
        /// <param name="tur">1 Geçici, 2 Kurumlar.</param>
        /// <param name="donem">Geçici'de 1–4; Kurumlar'da gönderilmez.</param>
        [HttpGet]
        public Task<ActionResult<FirmaKlasorOzetiDto>> Ozet([FromQuery] int? yil, [FromQuery] KlasorTuru tur, [FromQuery] int? donem,
                                                            CancellationToken ct)
            => Calistir(() => _service.OzetAsync(yil, tur, donem, ct));

        /// <summary>Tek firmanın tarama sonucu; her çağrı yeni kayıttır.</summary>
        [HttpPost("taramalar")]
        public Task<ActionResult<FirmaKlasorSatiriDto>> TaramaKaydet([FromBody] KlasorTaramaKaydetDto dto, CancellationToken ct)
            => Calistir(() => _service.TaramaKaydetAsync(dto, ct));

        [HttpPut("firmalar/{firmaId:int}/klasor-adi")]
        public Task<ActionResult<KlasorAdiGuncelleDto>> KlasorAdi(int firmaId, [FromBody] KlasorAdiGuncelleDto dto, CancellationToken ct)
            => Calistir(async () => new KlasorAdiGuncelleDto
            {
                KlasorAdi = await _service.KlasorAdiGuncelleAsync(firmaId, dto.KlasorAdi, ct)
            });

        private async Task<ActionResult<T>> Calistir<T>(Func<Task<T>> is_)
        {
            try
            {
                return Ok(await is_());
            }
            catch (FirmaKlasorleriKuralException ex)
            {
                return BadRequest(new { field = ex.Field, message = ex.Message });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { field = "firmaId", message = ex.Message });
            }
        }
    }
}
