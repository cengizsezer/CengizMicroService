using CatalogService.Api.Features.BeyanCizelgesi.Dtos;
using CatalogService.Api.Features.BeyanCizelgesi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.Api.Features.BeyanCizelgesi.Controllers
{
    /// <summary>
    /// Beyanname → Beyan Çizelgesi. Rota <c>api/catalog/*</c> altında; gateway'in genel
    /// <c>/catalog/{everything}</c> kuralı kapsıyor, Ocelot değişmedi. Kural ihlali 400/404 + { field, message }.
    /// </summary>
    [ApiController]
    [Route("api/catalog/beyan-cizelgesi")]
    [Authorize]
    public class BeyanCizelgesiController : ControllerBase
    {
        private const string XlsxTuru = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        private readonly IBeyanCizelgesiService _service;

        public BeyanCizelgesiController(IBeyanCizelgesiService service) => _service = service;

        [HttpGet]
        public Task<ActionResult<CizelgeDto>> Cizelge([FromQuery] int yil, [FromQuery] int ay, CancellationToken ct)
            => Calistir(() => _service.CizelgeAsync(yil, ay, ct));

        /// <summary>Firma detay sayfasının "Verdiği beyannameler" kartı.</summary>
        [HttpGet("firmalar/{firmaId:int}")]
        public Task<ActionResult<FirmaBeyanAyarlariDto>> FirmaAyarlari(int firmaId, CancellationToken ct)
            => Calistir(() => _service.FirmaAyarlariAsync(firmaId, ct));

        /// <summary>Kartın KAYDET'i: muhtasar dönemi (Firma kaydı) + beyanname ayarları.</summary>
        [HttpPut("firmalar/{firmaId:int}")]
        public Task<ActionResult<FirmaBeyanAyarlariDto>> FirmaAyarlariKaydet(int firmaId, [FromBody] FirmaBeyanAyarlariKaydetDto istek, CancellationToken ct)
            => Calistir(() => _service.FirmaAyarlariKaydetAsync(firmaId, istek, ct));

        /// <summary>Seçili ayın Excel dökümü ("Beyan Cizelgesi 2026-11.xlsx").</summary>
        [HttpGet("excel")]
        public async Task<IActionResult> Excel([FromQuery] int yil, [FromQuery] int ay, CancellationToken ct)
        {
            try
            {
                var (icerik, ad) = await _service.ExcelAsync(yil, ay, ct);
                return File(icerik, XlsxTuru, ad);
            }
            catch (BeyanCizelgesiException ex)
            {
                return StatusCode(ex.Durum, new { field = ex.Field, message = ex.Message });
            }
        }

        /// <summary>Tek hücrenin durumu. Hesaplanan varsayılana eşit durum kaydı siler.</summary>
        [HttpPut("durum")]
        public Task<ActionResult<HucreSonucDto>> Durum([FromBody] DurumKaydetDto istek, CancellationToken ct)
            => Calistir(() => _service.DurumKaydetAsync(istek, ct));

        /// <summary>Firma + ay notu. Boş metin kaydı siler.</summary>
        [HttpPut("not")]
        public Task<ActionResult<NotKaydetDto>> Not([FromBody] NotKaydetDto istek, CancellationToken ct)
            => Calistir(() => _service.NotKaydetAsync(istek, ct));

        private async Task<ActionResult<T>> Calistir<T>(Func<Task<T>> is_)
        {
            try
            {
                return Ok(await is_());
            }
            catch (BeyanCizelgesiException ex)
            {
                return StatusCode(ex.Durum, new { field = ex.Field, message = ex.Message });
            }
        }
    }
}
