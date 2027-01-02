using CatalogService.Api.Features.Payroll.Acik;
using CatalogService.Api.Features.Payroll.Parametreler;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CatalogService.Api.Features.Payroll.Controllers
{
    /// <summary>
    /// Bordro parametre ekranı. Uygulama içi sayfa da girişsiz sayfa da buraya gelir. Okuma herkese açık (yasal
    /// değerler; ad, zaman, dayanak ve geçmiş yok). Yazan her uç <see cref="BordroKilidi"/> oturumunu sunucuda
    /// yeniden denetler; uygulama girişi bu kilidi AÇMAZ.
    /// </summary>
    [ApiController]
    [Route("api/catalog/payroll/acik/parametreler")]
    [AllowAnonymous]
    [EnableRateLimiting(BordroAcikHizSiniri.ParametrePolitika)]
    public class BordroParametreController(BordroParametreServisi servis, BordroKilidi kilit) : ControllerBase
    {
        public const string Baslik = "X-Bordro-Kilit";
        private string? Jeton => Request.Headers[Baslik].ToString() is { Length: > 0 } j ? j : null;

        [HttpGet]
        public ActionResult<List<BordroYilDto>> Yillar() => Ok(servis.Yillar());

        /// <summary>Okuma oturumu uzatmaz; yalnız kişinin işlemi uzatır.</summary>
        [HttpGet("{yil:int}")]
        public Task<IActionResult> Getir(int yil, CancellationToken ct) =>
            Calistir(async () => await servis.GetirAsync(yil, kilit.Kim(Jeton, uzat: false), ct));

        [HttpGet("{yil:int}/gecmis")]
        public Task<IActionResult> Gecmis(int yil, CancellationToken ct) => Kilitli(_ => servis.GecmisAsync(yil, ct));

        [HttpPost("{yil:int}")]
        public Task<IActionResult> Kaydet(int yil, [FromBody] BordroKaydetDto dto, CancellationToken ct) =>
            Kilitli(kisi => servis.KaydetAsync(yil, dto, kisi, ct));

        [HttpPost("{yil:int}/dogrula")]
        public Task<IActionResult> Dogrula(int yil, [FromBody] BordroDogrulaDto dto, CancellationToken ct) =>
            Kilitli(kisi => servis.DogrulaAsync(yil, dto, kisi, ct));

        [HttpPost("kilit/ac")]
        [EnableRateLimiting(BordroAcikHizSiniri.KilitPolitika)]
        public IActionResult Ac([FromBody] BordroKilitAcDto dto)
        {
            var (sonuc, oturum) = kilit.Ac(dto.Kisi, dto.Sifre, BordroAcikHizSiniri.IstemciAnahtari(HttpContext));
            return sonuc switch
            {
                BordroGirisSonucu.Acildi => Ok(oturum),
                BordroGirisSonucu.Kapali => Hata(429, "Çok fazla yanlış deneme yapıldı. 15 dakika sonra yeniden deneyin."),
                BordroGirisSonucu.AyarYok => Hata(503, "Ekranın şifresi sunucuda tanımlı değil; değerler yalnız okunabilir."),
                _ => Hata(401, "Ad ya da şifre yanlış.")
            };
        }

        [HttpPost("kilit/uzat")]
        public IActionResult Uzat() => kilit.Kim(Jeton) is null ? KilitYok() : NoContent();

        [HttpPost("kilit/kapat")]
        public IActionResult Kapat()
        {
            kilit.Kapat(Jeton);
            return NoContent();
        }

        private async Task<IActionResult> Kilitli<T>(Func<string, Task<T>> is_) =>
            kilit.Kim(Jeton) is { } kisi ? await Calistir(() => is_(kisi)) : KilitYok();

        private async Task<IActionResult> Calistir<T>(Func<Task<T>> is_)
        {
            // Ara bellekte kilidi açık yanıt kalmasın.
            Response.Headers.CacheControl = "no-store";
            try { return Ok(await is_()); }
            catch (BordroParametreHatasi h) { return Hata(h.Durum, h.Message, h.Anahtar); }
        }

        private IActionResult KilitYok() => Hata(401, "Ekran kilitli. Değişiklik için kilidi yeniden açın.");
        private IActionResult Hata(int durum, string mesaj, string? anahtar = null) => StatusCode(durum, new { mesaj, anahtar });
    }
}
