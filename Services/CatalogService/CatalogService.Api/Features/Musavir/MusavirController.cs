using CatalogService.Api.Features.Ajanlar;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.Api.Features.Musavir
{
    /// <summary>
    /// Okuma ve tutar düzeltme giriş yapan herkese açık (Vergi Takvimi, Sistemler ile aynı; ajan giremez).
    /// Yıl ekleme, belge tanımı ve PDF bağlama yönetici izni ister. Rota <c>api/catalog/*</c>, gateway değişmedi.
    /// </summary>
    [ApiController]
    [Route("api/catalog/musavir")]
    [Authorize]
    public class MusavirController(MusavirService servis) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<MusavirDto>> Hepsi(CancellationToken ct) => Ok(await servis.HepsiAsync(ct));

        [HttpGet("gecmis")]
        public Task<IActionResult> Gecmis([FromQuery] int? kalemId, [FromQuery] int? kartId, CancellationToken ct)
            => Calistir(() => servis.GecmisAsync(kalemId, kartId, ct));

        [HttpPut("kalem/{id:int}/{yil:int}")]
        public Task<IActionResult> Deger(int id, int yil, [FromBody] MusavirDegerKaydetDto dto, CancellationToken ct)
            => Calistir(() => servis.DegerKaydetAsync(id, yil, dto, ct));

        [HttpPut("kart/{id:int}/{yil:int}")]
        public Task<IActionResult> Icerik(int id, int yil, [FromBody] MusavirIcerikKaydetDto dto, CancellationToken ct)
            => Calistir(() => servis.IcerikKaydetAsync(id, yil, dto, ct));

        [HttpPost("yil")]
        [Authorize(Policy = AjanPolitikalari.YonetimiDuzenle)]
        public Task<IActionResult> YilEkle([FromBody] MusavirYilEkleDto dto, CancellationToken ct)
            => Calistir(async () => { await servis.YilEkleAsync(dto, ct); return dto; });

        [HttpPost("belge")]
        [Authorize(Policy = AjanPolitikalari.YonetimiDuzenle)]
        public Task<IActionResult> BelgeEkle([FromBody] MusavirBelgeKaydetDto dto, CancellationToken ct)
            => Calistir(() => servis.BelgeKaydetAsync(null, dto, ct));

        [HttpPut("belge/{id:int}")]
        [Authorize(Policy = AjanPolitikalari.YonetimiDuzenle)]
        public Task<IActionResult> BelgeGuncelle(int id, [FromBody] MusavirBelgeKaydetDto dto, CancellationToken ct)
            => Calistir(() => servis.BelgeKaydetAsync(id, dto, ct));

        [HttpPut("belge/{id:int}/dosya")]
        [Authorize(Policy = AjanPolitikalari.YonetimiDuzenle)]
        public Task<IActionResult> Dosya(int id, [FromBody] MusavirDosyaDto dto, CancellationToken ct)
            => Calistir(() => servis.DosyaBaglaAsync(id, dto.DosyaId, ct));

        private async Task<IActionResult> Calistir<T>(Func<Task<T>> is_)
        {
            try { return Ok(await is_()); }
            catch (MusavirException h) { return StatusCode(h.Durum, new { field = h.Field, message = h.Message }); }
        }
    }
}
