using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Features.KapanisKontrol.Domain;
using CatalogService.Api.Features.KapanisKontrol.Dtos;
using CatalogService.Api.Features.KapanisKontrol.Services;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace CatalogService.UnitTests.KapanisKontrol
{
    /// <summary>Durum/not kaydı upsert'tür; eşzamanlı ikinci yazmanın unique çakışması kullanıcıya hata olarak dönmez.</summary>
    public class KapanisKontrolServiceTests
    {
        private const int FirmaId = 1;
        private const int KalemId = 1;

        private readonly InMemoryDatabaseRoot _kok = new();
        private readonly string _ad = $"kapanis-{Guid.NewGuid():N}";

        private CatalogContext Db(params IInterceptor[] araya)
            => new(new DbContextOptionsBuilder<CatalogContext>()
                       .UseInMemoryDatabase(_ad, _kok)
                       .AddInterceptors(araya)
                       .Options,
                   new FixedTenantAccessor("test"));

        private async Task KurAsync()
        {
            await using var db = Db();
            db.Firmalar.Add(new Firma { Id = FirmaId, Unvan = "ÖRNEK A.Ş.", KisaAd = "ORNEK", Aktif = true });
            db.KontrolKalemleri.Add(new KontrolKalemi { Id = KalemId, Ad = "Bankalar", KisaAd = "102", Grup = KontrolGrubu.HesapKontrolu, AyMaskesi = KapanisAyMaskesi.Aylik, Aktif = true });
            db.FirmaKontrolKalemleri.Add(new FirmaKontrolKalemi { FirmaId = FirmaId, KontrolKalemiId = KalemId });
            await db.SaveChangesAsync();
        }

        private static KapanisKontrolService Servis(CatalogContext db) => new(db, TestSaati.Gun(new DateTime(2026, 4, 2)));

        private static DurumKaydetDto Istek(KontrolDurumu durum, string? not = null)
            => new() { FirmaId = FirmaId, Yil = 2026, Ay = 3, KalemId = KalemId, Durum = durum, Not = not };

        [Fact]
        public async Task Ikinci_kayit_ayni_satiri_gunceller_bakilmadi_ve_bos_not_siler()
        {
            await KurAsync();

            await using (var db = Db()) await Servis(db).DurumKaydetAsync(Istek(KontrolDurumu.Sorunlu, "bakiye tutmuyor"));
            await using (var db = Db()) await Servis(db).DurumKaydetAsync(Istek(KontrolDurumu.Tamam, "düzeltildi"));

            await using (var db = Db())
            {
                var kayit = Assert.Single(await db.AylikKapanisKontrolleri.ToListAsync());
                Assert.Equal(KontrolDurumu.Tamam, kayit.Durum);
                Assert.Equal("düzeltildi", kayit.Not);
            }

            await using (var db = Db())
            {
                var sonuc = await Servis(db).DurumKaydetAsync(Istek(KontrolDurumu.Bakilmadi, "  "));
                Assert.Null(sonuc.GuncellemeTarihi);
            }

            await using (var db = Db()) Assert.Empty(await db.AylikKapanisKontrolleri.ToListAsync());
        }

        [Fact]
        public async Task Esszamanli_ekleme_cakismasi_kaydi_yeniden_okuyup_gunceller_hata_vermez()
        {
            await KurAsync();
            var araya = new ArayaGirenYazma(Db);

            await using (var db = Db(araya))
            {
                var sonuc = await Servis(db).DurumKaydetAsync(Istek(KontrolDurumu.Tamam, "benim notum"));
                Assert.Equal(KontrolDurumu.Tamam, sonuc.Durum);
                Assert.NotNull(sonuc.GuncellemeTarihi);
            }

            Assert.Equal(2, araya.Cagri);   // ilk deneme düştü, ikinci yazdı

            await using (var db = Db())
            {
                var kayit = Assert.Single(await db.AylikKapanisKontrolleri.ToListAsync());
                Assert.Equal(KontrolDurumu.Tamam, kayit.Durum);
                Assert.Equal("benim notum", kayit.Not);
            }
        }

        /// <summary>
        /// İlk SaveChanges'te başka bir istek aynı hücreyi yazmış gibi davranır: rakip satırı ayrı bir context'le
        /// ekler ve SQL Server'ın unique index ihlalini taklit eden <see cref="DbUpdateException"/> fırlatır.
        /// (InMemory unique index'i zorlamaz.)
        /// </summary>
        private sealed class ArayaGirenYazma(Func<IInterceptor[], CatalogContext> db) : SaveChangesInterceptor
        {
            public int Cagri { get; private set; }

            public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
                DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
            {
                if (++Cagri == 1)
                {
                    await using var rakip = db(Array.Empty<IInterceptor>());
                    rakip.AylikKapanisKontrolleri.Add(new AylikKapanisKontrol
                    {
                        FirmaId = FirmaId, Yil = 2026, Ay = 3, KontrolKalemiId = KalemId,
                        Durum = KontrolDurumu.Sorunlu, Not = "rakip"
                    });
                    await rakip.SaveChangesAsync(ct);
                    throw new DbUpdateException("Cannot insert duplicate key row (IX_AylikKapanisKontrolleri_FirmaId_Yil_Ay_KontrolKalemiId).");
                }

                return result;
            }
        }
    }
}
