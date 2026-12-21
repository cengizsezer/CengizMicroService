using System.Globalization;
using CatalogService.Api.Features.GunNotu.Dtos;
using CatalogService.Api.Features.GunNotu.Services;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogService.Api.Features.GunNotu.Controllers
{
    /// <summary>
    /// Takvim › gün notları (kişisel). Rota <c>api/catalog/gun-notlari</c>; gateway'in genel
    /// <c>/catalog/{everything}</c> rotası (Bearer, GET/PUT/DELETE) yeterli.
    ///
    /// TenantNo ve KullaniciId istemciden ALINMAZ: JobsController ile aynı kaynak
    /// (<see cref="IHttpCurrentTenant"/>, <see cref="IHttpCurrentUser.UserId"/>). Tarihler <c>yyyy-MM-dd</c>.
    /// </summary>
    [ApiController]
    [Route("api/catalog/gun-notlari")]
    [Authorize]
    public class GunNotlariController : ControllerBase
    {
        private readonly IGunNotuService _service;
        private readonly IHttpCurrentTenant _tenant;
        private readonly IHttpCurrentUser _user;

        public GunNotlariController(IGunNotuService service, IHttpCurrentTenant tenant, IHttpCurrentUser user)
        {
            _service = service;
            _tenant = tenant;
            _user = user;
        }

        /// <summary>Aralıktaki notlar (iki uç dahil).</summary>
        [HttpGet]
        public Task<ActionResult<List<GunNotuDto>>> Liste([FromQuery] string? baslangic, [FromQuery] string? bitis, CancellationToken ct)
            => Calistir<List<GunNotuDto>>(async tenantNo =>
            {
                if (!TarihOku(baslangic, out var bas))
                    return BadRequest(new { field = "baslangic", message = "Başlangıç YYYY-AA-GG biçiminde olmalı." });
                if (!TarihOku(bitis, out var bit))
                    return BadRequest(new { field = "bitis", message = "Bitiş YYYY-AA-GG biçiminde olmalı." });

                return Ok(await _service.ListeAsync(tenantNo, _user.UserId, bas, bit, ct));
            });

        /// <summary>Varsa güncelle, yoksa ekle (200 + not). Metin boşsa o günün notu silinir (204).</summary>
        [HttpPut("{tarih}")]
        public Task<ActionResult<GunNotuDto>> Kaydet(string tarih, [FromBody] GunNotuKaydetDto dto, CancellationToken ct)
            => Calistir<GunNotuDto>(async tenantNo =>
            {
                if (!TarihOku(tarih, out var gun))
                    return BadRequest(new { field = "tarih", message = "Tarih YYYY-AA-GG biçiminde olmalı." });

                var sonuc = await _service.KaydetAsync(tenantNo, _user.UserId, gun, dto, ct);
                return sonuc is null ? NoContent() : Ok(sonuc);
            });

        /// <summary>O günün notunu siler; not yoksa da 204.</summary>
        [HttpDelete("{tarih}")]
        public async Task<IActionResult> Sil(string tarih, CancellationToken ct)
        {
            var tenantNo = _tenant.CurrentTenantNo;
            if (string.IsNullOrWhiteSpace(tenantNo))
                return BadRequest(new { message = "Tenant eksik (JWT claim 'tn')." });
            if (!TarihOku(tarih, out var gun))
                return BadRequest(new { field = "tarih", message = "Tarih YYYY-AA-GG biçiminde olmalı." });

            await _service.SilAsync(tenantNo, _user.UserId, gun, ct);
            return NoContent();
        }

        private static bool TarihOku(string? deger, out DateOnly gun)
            => DateOnly.TryParseExact(deger, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out gun);

        private async Task<ActionResult<T>> Calistir<T>(Func<string, Task<ActionResult<T>>> is_)
        {
            var tenantNo = _tenant.CurrentTenantNo;
            if (string.IsNullOrWhiteSpace(tenantNo))
                return BadRequest(new { message = "Tenant eksik (JWT claim 'tn')." });

            try
            {
                return await is_(tenantNo);
            }
            catch (GunNotuKuralException ex)
            {
                return BadRequest(new { field = ex.Alan, message = ex.Message });
            }
        }
    }
}
