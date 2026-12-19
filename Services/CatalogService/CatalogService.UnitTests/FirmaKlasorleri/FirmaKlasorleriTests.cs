using CatalogService.Api.Features.FirmaKlasorleri;
using CatalogService.Api.Features.FirmaKlasorleri.Controllers;
using CatalogService.Api.Features.FirmaKlasorleri.Domain;
using CatalogService.Api.Features.FirmaKlasorleri.Dtos;
using CatalogService.Api.Features.FirmaKlasorleri.Services;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Features.Yapilacaklar;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace CatalogService.UnitTests.FirmaKlasorleri
{
    public class FirmaKlasorleriTests
    {
        private static readonly DateTime Bugun = new(2026, 12, 19);

        private sealed class Ayar(FirmaKlasorleriAyarlari deger) : IOptionsSnapshot<FirmaKlasorleriAyarlari>
        {
            public FirmaKlasorleriAyarlari Value => deger;
            public FirmaKlasorleriAyarlari Get(string? name) => deger;
        }

        private static FirmaKlasorleriAyarlari Ornek() => new()
        {
            KokYolu = @"Z:\KOK",
            GeciciYolu = @"{KlasorAdi}\Beyannameler\{Yil}\{KlasorAdi} Geçici {Yil}\Q{Donem}",
            KurumlarYolu = @"{KlasorAdi}\Beyannameler\{Yil}\{KlasorAdi} Kurumlar {Yil}",
            AltKlasorler = { "1-)Muavin", "2-)Mizan" }
        };

        private static FirmaKlasorleriService Servis(CatalogContext db)
            => new(db, new Ayar(Ornek()), TestSaati.Gun(Bugun));

        private static async Task<CatalogContext> KurAsync()
        {
            var db = new CatalogContext(
                new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase($"klasor-{Guid.NewGuid():N}").Options,
                new FixedTenantAccessor("test"));
            db.Firmalar.AddRange(
                new Firma { Id = 1, VergiKimlikNo = "1", Unvan = "ÖRNEK BİR A.Ş.", KisaAd = "BİR", KlasorAdi = "ORNEK" },
                new Firma { Id = 2, VergiKimlikNo = "2", Unvan = "ÖRNEK İKİ A.Ş.", KisaAd = "İKİ" },
                new Firma { Id = 3, VergiKimlikNo = "3", Unvan = "PASİF A.Ş.", KisaAd = "PASİF", KlasorAdi = "PASIF", Aktif = false });
            await db.SaveChangesAsync();
            return db;
        }

        private static KlasorTaramaKaydetDto Tarama(int muavin, int mizan, int firmaId = 1) => new()
        {
            FirmaId = firmaId,
            Yil = 2026,
            Tur = KlasorTuru.Gecici,
            Donem = 3,
            Klasorler =
            {
                // Ayardakinden farklı sırada: sunucu ayar sırasıyla yazmalı.
                new() { Ad = "2-)Mizan", Var = true, DosyaSayisi = mizan },
                new() { Ad = "1-)Muavin", Var = true, DosyaSayisi = muavin, EnYeniDosyaTarihi = new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.FromHours(3)) }
            }
        };

        private static async Task KuralAsync(string alan, Func<Task> is_)
            => Assert.Equal(alan, (await Assert.ThrowsAsync<FirmaKlasorleriKuralException>(is_)).Field);

        [Theory]
        [InlineData(1, 2025)]
        [InlineData(4, 2025)]
        [InlineData(5, 2026)]
        [InlineData(12, 2026)]
        public void Varsayilan_yil_nisana_kadar_onceki_yildir(int ay, int beklenen)
            => Assert.Equal(beklenen, KlasorDonemKurallari.VarsayilanYil(new DateTime(2026, ay, 1)));

        [Fact]
        public async Task Donemler_sirali_tarihler_takvimden_q4_subat()
        {
            using var db = await KurAsync();
            await VergiTakvimiSeed.SeedAsync(db, Bugun);   // geçmiş satırlar pasif yazılır, yine okunmalı

            var ozet = await Servis(db).OzetAsync(null, KlasorTuru.Gecici, 4);

            Assert.Equal(2026, ozet.Yil);
            Assert.Equal(new[] { "Q1", "Q2", "Q3", "Q4 · yıl sonu (beyan yok)", "Kurumlar" }, ozet.Donemler.Select(d => d.Etiket));
            Assert.Equal(new[] { "17.05.2026", "17.08.2026", "17.11.2026", "Şubat", "30.04.2027" }, ozet.Donemler.Select(d => d.SonGunMetni));
            Assert.Equal(-32, ozet.Donemler[2].KalanGun);
            Assert.Null(ozet.Donemler[3].SonGun);
            Assert.Equal(KlasorTuru.Kurumlar, ozet.Donemler[4].Tur);

            var eski = await Servis(db).OzetAsync(2025, KlasorTuru.Kurumlar, null);
            Assert.Equal("Takvimde yok", eski.Donemler[4].SonGunMetni);
        }

        [Fact]
        public async Task Ozet_yalniz_aktif_firmalar_adi_olmayana_oneri_verir_ama_kaydetmez()
        {
            using var db = await KurAsync();
            var ozet = await Servis(db).OzetAsync(2026, KlasorTuru.Gecici, 3);

            Assert.Equal(new[] { 1, 2 }, ozet.Firmalar.Select(f => f.FirmaId).Order());
            var bir = ozet.Firmalar.Single(f => f.FirmaId == 1);
            Assert.Equal(FirmaKlasorDurum.Taranmadi, bir.Durum);
            Assert.Equal(@"Z:\KOK\ORNEK\Beyannameler\2026\ORNEK Geçici 2026\Q3", bir.TamYol);

            var iki = ozet.Firmalar.Single(f => f.FirmaId == 2);
            Assert.Equal(FirmaKlasorDurum.KlasorAdiTanimsiz, iki.Durum);
            Assert.Null(iki.KlasorAdi);
            Assert.Null(iki.TamYol);
            Assert.Equal("İKİ", iki.OnerilenKlasorAdi);
            Assert.Null((await db.Firmalar.AsNoTracking().SingleAsync(f => f.Id == 2)).KlasorAdi);

            var kurumlar = await Servis(db).OzetAsync(2026, KlasorTuru.Kurumlar, null);
            Assert.Equal(@"ORNEK\Beyannameler\2026\ORNEK Kurumlar 2026", kurumlar.Firmalar.Single(f => f.FirmaId == 1).GoreliYol);
        }

        [Fact]
        public async Task Her_tarama_yeni_kayit_ozet_sonuncuyu_gosterir()
        {
            using var db = await KurAsync();
            var servis = Servis(db);

            Assert.Equal(FirmaKlasorDurum.EksikVar, (await servis.TaramaKaydetAsync(Tarama(4, 0))).Durum);
            await servis.TaramaKaydetAsync(Tarama(4, 1));

            Assert.Equal(2, await db.FirmaKlasorTaramalari.CountAsync());
            var ozet = await servis.OzetAsync(2026, KlasorTuru.Gecici, 3);
            var satir = ozet.Firmalar.Single(f => f.FirmaId == 1);
            Assert.Equal(FirmaKlasorDurum.Hazir, satir.Durum);
            Assert.Equal((2, 0, 2), (satir.SonTarama!.Dolu, satir.SonTarama.Eksik, satir.SonTarama.Toplam));
            Assert.Equal(new[] { "1-)Muavin", "2-)Mizan" }, satir.SonTarama.Klasorler.Select(k => k.Ad));
            Assert.Equal(new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero), satir.SonTarama.Klasorler[0].EnYeniDosyaTarihi);
            Assert.NotNull(ozet.SonTaramaZamani);

            // Başka dönem etkilenmez.
            Assert.Null((await servis.OzetAsync(2026, KlasorTuru.Gecici, 2)).Firmalar.Single(f => f.FirmaId == 1).SonTarama);
        }

        [Fact]
        public async Task Klasor_adi_degisince_eski_klasorun_taramasi_gosterilmez()
        {
            using var db = await KurAsync();
            var servis = Servis(db);
            await servis.TaramaKaydetAsync(Tarama(4, 1));

            Assert.Equal("YENI", await servis.KlasorAdiGuncelleAsync(1, "  YENI "));

            var satir = (await servis.OzetAsync(2026, KlasorTuru.Gecici, 3)).Firmalar.Single(f => f.FirmaId == 1);
            Assert.Equal(FirmaKlasorDurum.Taranmadi, satir.Durum);
            Assert.Equal(1, await db.FirmaKlasorTaramalari.CountAsync());
        }

        [Fact]
        public async Task Gecersiz_tarama_kaydedilmez()
        {
            using var db = await KurAsync();
            var servis = Servis(db);

            await Assert.ThrowsAsync<KeyNotFoundException>(() => servis.TaramaKaydetAsync(Tarama(1, 1, firmaId: 3)));   // pasif
            await KuralAsync("klasorAdi", () => servis.TaramaKaydetAsync(Tarama(1, 1, firmaId: 2)));

            var eksikListe = Tarama(1, 1);
            eksikListe.Klasorler.RemoveAt(0);
            await KuralAsync("klasorler", () => servis.TaramaKaydetAsync(eksikListe));

            var tekrarli = Tarama(1, 1);
            tekrarli.Klasorler[0].Ad = "1-)Muavin";
            await KuralAsync("klasorler", () => servis.TaramaKaydetAsync(tekrarli));

            var kurumlar = Tarama(1, 1);
            kurumlar.Tur = KlasorTuru.Kurumlar;   // dönem dolu kaldı
            await KuralAsync("donem", () => servis.TaramaKaydetAsync(kurumlar));
            await KuralAsync("donem", () => servis.OzetAsync(2026, KlasorTuru.Gecici, null));

            Assert.Empty(await db.FirmaKlasorTaramalari.ToListAsync());
        }

        [Theory]
        [InlineData(@"A\B")]
        [InlineData("A/B")]
        [InlineData("..")]
        [InlineData("A:")]
        [InlineData("ORNEK")]   // başka aktif firmada
        public async Task Gecersiz_klasor_adi_reddedilir(string ad)
        {
            using var db = await KurAsync();
            await KuralAsync("klasorAdi", () => Servis(db).KlasorAdiGuncelleAsync(2, ad));
        }

        [Fact]
        public void Controller_giris_ister()
            => Assert.NotEmpty(typeof(FirmaKlasorleriController).GetCustomAttributes(typeof(AuthorizeAttribute), false));
    }
}
