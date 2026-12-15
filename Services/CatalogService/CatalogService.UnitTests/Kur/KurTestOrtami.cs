using CatalogService.Api.Features.Kur.Services;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.UnitTests.Kur
{
    /// <summary>Kur testleri: bellek içi DB, İstanbul saatine sabitlenmiş saat ve sahte TCMB.</summary>
    public static class KurTestOrtami
    {
        public static DateOnly G(int yil, int ay, int gun) => new(yil, ay, gun);

        /// <summary>Verilen İstanbul yerel saatini gösteren sabit saat.</summary>
        public static TimeProvider Istanbul(int yil, int ay, int gun, int saat = 12, int dakika = 0)
            => new SabitSaat(new DateTimeOffset(yil, ay, gun, saat, dakika, 0, TimeSpan.FromHours(3)));

        public static CatalogContext YeniContext()
        {
            var options = new DbContextOptionsBuilder<CatalogContext>()
                .UseInMemoryDatabase($"kur-{Guid.NewGuid()}")
                .Options;
            return new CatalogContext(options, new FixedTenantAccessor("201"));
        }

        public static KurService Servis(CatalogContext db, SahteTcmbKurClient tcmb, TimeProvider saat,
                                        KurBulteniYokKaydi? yok = null)
            => new(db, tcmb, yok ?? new KurBulteniYokKaydi(), saat);

        private sealed class SabitSaat(DateTimeOffset an) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => an.ToUniversalTime();
        }
    }

    /// <summary>
    /// Sahte TCMB arşivi: hafta içi her gün bülten var, <see cref="Yok"/>'taki günler 404.
    /// Varsayılan olarak 2026 Kurban Bayramı (26–29.05.2026) bültensiz.
    /// </summary>
    public sealed class SahteTcmbKurClient : ITcmbKurClient
    {
        public HashSet<DateOnly> Yok { get; } = new()
        {
            new(2026, 5, 26), new(2026, 5, 27), new(2026, 5, 28), new(2026, 5, 29)
        };

        public List<DateOnly> ArsivCagrilari { get; } = new();

        /// <summary>today.xml'in döndüreceği bülten günü; null → 404.</summary>
        public DateOnly? TodayXmlGunu { get; set; }

        public Task<TcmbBulten?> ArsivBulteniAsync(DateOnly tarih, CancellationToken ct = default)
        {
            ArsivCagrilari.Add(tarih);
            var yok = Yok.Contains(tarih) || KurTakvimi.HaftaSonuMu(tarih);
            return Task.FromResult(yok ? null : Bulten(tarih));
        }

        public Task<TcmbBulten?> BugununBulteniAsync(CancellationToken ct = default)
            => Task.FromResult(TodayXmlGunu is DateOnly g ? Bulten(g) : null);

        public static TcmbBulten Bulten(DateOnly tarih) => new(
            tarih,
            $"{tarih.Year}/{tarih.DayOfYear:000}",
            new[]
            {
                new TcmbKur("USD", "ABD DOLARI", 1, 42.1234m, 42.2000m, 42.1000m, 42.3000m),
                new TcmbKur("RON", "RUMEN LEYI", 1, 9.5000m, 9.6000m, null, null)
            },
            Array.Empty<string>());
    }
}
