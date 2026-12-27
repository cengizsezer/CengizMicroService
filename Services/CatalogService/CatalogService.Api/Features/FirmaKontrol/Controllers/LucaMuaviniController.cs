using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.Api.Features.FirmaKontrol.Controllers
{
    /// <summary>
    /// Firma ve yılın ortak Luca muavini. Rota mizan uçlarıyla aynı önek altında (gateway'in genel
    /// <c>/catalog/{everything}</c> kuralı); yetki de aynı: oturum açmış kullanıcı.
    /// </summary>
    [ApiController]
    [Route("api/catalog/firma-kontrol/{firmaId:int}/luca-muavini")]
    [Authorize]
    public class LucaMuaviniController : ControllerBase
    {
        /// <summary>Mizan yüklemesinin sınırı (20 MB).</summary>
        private const long EnFazlaBayt = 20 * 1024 * 1024;

        private readonly ILucaMuaviniService _muavin;

        private readonly IAylikMutabakatService _aylik;

        public LucaMuaviniController(ILucaMuaviniService muavin, IAylikMutabakatService aylik) => (_muavin, _aylik) = (muavin, aylik);

        /// <summary>204: yüklü muavin yok.</summary>
        [HttpGet]
        public async Task<ActionResult<LucaMuavinOzetDto>> Ozet(int firmaId, [FromQuery] int yil, CancellationToken ct)
            => await _muavin.OzetAsync(firmaId, yil, ct) is { } o ? Ok(o) : NoContent();

        [HttpGet("hesaplar")]
        public async Task<ActionResult<MuavinHesaplariDto>> Hesaplar(int firmaId, [FromQuery] int yil, CancellationToken ct)
        {
            var defter = await _muavin.DefterAsync(firmaId, yil, ct);
            var turKodlari = await _aylik.TurKoduOnerileriAsync(firmaId, defter, ct);
            if (defter is null) return Ok(new MuavinHesaplariDto { TurKoduOnerileri = turKodlari });
            return Ok(new MuavinHesaplariDto
            {
                Hesaplar = defter.Hesaplar.Select(h => new MuavinHesabiDto
                {
                    Kod = h.Key,
                    Ad = h.Value,
                    Bakiye = defter.AySonuBakiyesi(12, h.Key),
                }).ToList(),
                MuhtasarVarsayilan = VergiHesaplari.MuhtasarVarsayilan(defter).ToList(),
                OdenecekKdvVarsayilan = VergiHesaplari.OdenecekKdvVarsayilan(defter).ToList(),
                TurKoduOnerileri = turKodlari,
            });
        }

        /// <summary>
        /// 200: kaydedildi. 400: dosya reddedildi (<c>Hatalar</c>). 409: unvan firmaya benzemiyor, onay gerekli;
        /// hiçbir şey kaydedilmedi.
        /// </summary>
        [HttpPost]
        [RequestSizeLimit(EnFazlaBayt)]
        public async Task<ActionResult<LucaMuavinYuklemeSonucuDto>> Yukle(
            int firmaId, [FromQuery] int yil, [FromQuery] bool unvanOnay, IFormFile? file, CancellationToken ct)
        {
            if (yil is < 2000 or > 2100) return BadRequest(new { mesaj = "Geçerli bir yıl verin (yil=2000-2100)." });
            if (file is null || file.Length == 0) return BadRequest(new { mesaj = "Dosya boş ya da gönderilmedi." });
            if (file.Length > EnFazlaBayt)
                return StatusCode(StatusCodes.Status413PayloadTooLarge, new { mesaj = "Dosya boyutu 20 MB sınırını aşıyor." });
            if (!BordroMutabakatService.UzantiGecerli(file.FileName))
                return StatusCode(StatusCodes.Status415UnsupportedMediaType, new { mesaj = BordroMutabakatService.UzantiHatasi });

            try
            {
                using var bellek = new MemoryStream();
                await file.CopyToAsync(bellek, ct);
                bellek.Position = 0;

                var sonuc = await _muavin.YukleAsync(firmaId, yil, bellek, file.FileName, unvanOnay, ct);
                return sonuc.Kaydedildi ? Ok(sonuc) : sonuc.UnvanOnayiGerekli ? Conflict(sonuc) : BadRequest(sonuc);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { mesaj = ex.Message });
            }
        }
    }
}
