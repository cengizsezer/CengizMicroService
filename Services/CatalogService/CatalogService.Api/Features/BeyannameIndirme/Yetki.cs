using System.Collections.Concurrent;
using System.Security.Claims;
using CatalogService.Api.Features.Ajanlar;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.BeyannameIndirme
{
    /// <summary>
    /// Bir kullanıcının hangi firmaların beyannamelerini görebileceği; tek yer burası.
    ///
    /// Sitede kullanıcı–firma eşlemesi yok, firma listesi her kiracıya açık. Vergi belgelerinde o genişlik
    /// kullanılmaz: yalnız büro kullanıcıları (kiracı 500 ya da <c>pkf</c> rolü) görür, diğer kiracılara liste boştur.
    /// Kullanıcı bazlı kısıt gelirse yalnız bu sınıf değişir.
    /// </summary>
    public class BeyannameFirmaErisimi
    {
        public const string VarsayilanKiraci = "500";
        private readonly string _buro;

        public BeyannameFirmaErisimi(IConfiguration ayar) =>
            _buro = ayar["BeyannameIndirme:BuroKiraciNo"] is { Length: > 0 } k ? k.Trim() : VarsayilanKiraci;

        public bool Gorebilir(ClaimsPrincipal k) =>
            k.Identity?.IsAuthenticated == true && !AjanKimligi.AjanMi(k) &&
            (k.FindFirst("tn")?.Value?.Trim() == _buro || k.IsInRole("pkf"));

        public IQueryable<Firmalar.Domain.Firma> Firmalar(CatalogContext db, ClaimsPrincipal k) =>
            Gorebilir(k) ? db.Firmalar.AsNoTracking() : db.Firmalar.AsNoTracking().Where(_ => false);
    }

    /// <summary>Programın son sesi, bellekte. Sunucu yeniden başlarsa program 10 saniyede yeniden görünür.</summary>
    public class BeyannameAjanDurumu
    {
        public static readonly TimeSpan Esik = TimeSpan.FromSeconds(45);
        private readonly ConcurrentDictionary<string, (string Makine, string Surum, DateTimeOffset Zaman)> _son = new();
        private readonly TimeProvider _saat;

        public BeyannameAjanDurumu(TimeProvider saat) => _saat = saat;

        public void Ses(string ajanId, string makine, string surum) => _son[ajanId] = (makine, surum, _saat.GetUtcNow());

        public string? BagliMakine() => _son.Values.Where(x => _saat.GetUtcNow() - x.Zaman <= Esik)
            .OrderByDescending(x => x.Zaman).Select(x => x.Makine).FirstOrDefault();
    }

    /// <summary>
    /// Beyanname programının anahtarı yalnız <see cref="AjanPolitikalari.YalnizBeyannameAjani"/> taşıyan uçları açar.
    /// Serviste [Authorize] taşımayan eski controller'lar var; politika tek başına onları kapatmıyor.
    /// </summary>
    public static class BeyannameAjanSiniri
    {
        public static bool Engelle(ClaimsPrincipal kullanici, Endpoint? uc) =>
            AjanKimligi.BeyannameAjaniMi(kullanici) &&
            uc?.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy == AjanPolitikalari.YalnizBeyannameAjani) != true;

        public static IApplicationBuilder UseBeyannameAjanSiniri(this IApplicationBuilder app) => app.Use(async (ctx, sonraki) =>
        {
            if (Engelle(ctx.User, ctx.GetEndpoint())) { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return; }
            await sonraki(ctx);
        });
    }
}
