using System.Globalization;
using CatalogService.Api.Features.Kur.Dtos;
using CatalogService.Api.Features.Kur.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.Api.Features.Kur.Controllers
{
    /// <summary>
    /// TCMB kur bültenleri. Rota diğer CatalogService uçları gibi <c>api/catalog/...</c>:
    /// gateway'in <c>/catalog/{everything}</c> kuralı ve nginx'in <c>/catalog/</c> location'ı
    /// onu taşır. (Eski ayrı <c>/kur</c> öneki canlıda nginx'te karşılıksızdı; istek SPA
    /// fallback'ine düşüp index.html dönüyordu.) TCMB'ye ulaşılamazsa 502 döner.
    /// </summary>
    [ApiController]
    [Route("api/catalog/kur")]
    [Authorize]
    public class KurController : ControllerBase
    {
        private readonly IKurService _service;
        private readonly TimeProvider _saat;

        public KurController(IKurService service, TimeProvider saat)
        {
            _service = service;
            _saat = saat;
        }

        [HttpGet("son-bulten")]
        public async Task<ActionResult<KurBulteniDto>> SonBulten(CancellationToken ct)
        {
            var bulten = await _service.SonBultenAsync(ct);
            return bulten is null ? NotFound(new { message = "Kayıtlı kur bülteni yok." }) : Ok(bulten);
        }

        /// <param name="tarih">YYYY-AA-GG</param>
        [HttpGet("bulten")]
        public Task<ActionResult<BultenSonucDto>> Bulten([FromQuery] string? tarih, CancellationToken ct)
            => Calistir<BultenSonucDto>(async () =>
            {
                if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
                    return BadRequest(new { field = "tarih", message = "Tarih YYYY-AA-GG biçiminde olmalı." });

                var sonuc = await _service.BulteniGetirAsync(gun, ct);
                if (sonuc is null)
                    return NotFound(new { message = $"{gun:dd.MM.yyyy} ve önceki {KurService.GeriyeEnFazlaGun} günde bülten bulunamadı." });

                return Ok(sonuc);
            });

        [HttpGet("ay-sonu")]
        public Task<ActionResult<List<AySonuDto>>> AySonu([FromQuery] int yil, CancellationToken ct)
            => Calistir<List<AySonuDto>>(async () =>
            {
                var buYil = KurSaati.Bugun(_saat).Year;
                if (yil < 1996 || yil > buYil)
                    return BadRequest(new { field = "yil", message = $"Yıl 1996 ile {buYil} arasında olmalı." });

                return Ok(await _service.AySonuAsync(yil, ct));
            });

        private async Task<ActionResult<T>> Calistir<T>(Func<Task<ActionResult<T>>> is_)
        {
            try
            {
                return await is_();
            }
            catch (KurKuralException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            // TaskCanceledException: HttpClient zaman aşımı; istemci isteği bıraktıysa yakalanmaz.
            catch (Exception ex) when (ex is HttpRequestException or FormatException or TaskCanceledException
                                       && !HttpContext.RequestAborted.IsCancellationRequested)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new { message = "TCMB'den kur alınamadı: " + ex.Message });
            }
        }
    }
}
