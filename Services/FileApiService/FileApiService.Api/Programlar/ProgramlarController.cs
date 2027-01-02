using System.Security.Claims;
using FileApiService.Api.Api.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FileApiService.Api.Programlar
{
    /// <summary>Ayarlar > Gerekli Programlar. Listeleme ve indirme giriş ister; yükleme ve silme yönetici izni ister.</summary>
    [ApiController]
    [Route("api/file/v1/programlar")]
    [Authorize]
    public class ProgramlarController(ProgramPaketServisi servis) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<List<ProgramDto>>> Liste(CancellationToken ct) => Ok(await servis.ListeAsync(ct));

        [HttpGet("{kod}/indir")]
        public Task<IActionResult> Indir(string kod, CancellationToken ct) => Calistir(async () => Ok(await servis.IndirAsync(kod, ct)));

        // Genel 20 MB sınırı yalnız bu uçta yükselir.
        [HttpPost("{kod}")]
        [Authorize(Policy = DosyaYetkisi.YonetimiDuzenle)]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(ProgramPaketServisi.EnFazlaBayt + 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = ProgramPaketServisi.EnFazlaBayt)]
        public Task<IActionResult> Yukle(string kod, IFormFile file, CancellationToken ct) => Calistir(async () =>
        {
            await using var s = file.OpenReadStream();
            return Ok(await servis.YukleAsync(kod, file.FileName, s, KullaniciAdi(User), ct));
        });

        [HttpDelete("{kod}/{id:int}")]
        [Authorize(Policy = DosyaYetkisi.YonetimiDuzenle)]
        public Task<IActionResult> Sil(string kod, int id, CancellationToken ct) => Calistir(async () =>
        {
            await servis.SilAsync(kod, id, ct);
            return NoContent();
        });

        internal static string? KullaniciAdi(ClaimsPrincipal u) =>
            u.Identity?.Name ?? u.FindFirstValue("unique_name") ?? u.FindFirstValue(ClaimTypes.NameIdentifier) ?? u.FindFirstValue("sub");

        private async Task<IActionResult> Calistir(Func<Task<IActionResult>> is_)
        {
            try { return await is_(); }
            catch (ProgramHatasi h) { return StatusCode(h.Durum, new { message = h.Message }); }
        }
    }
}
