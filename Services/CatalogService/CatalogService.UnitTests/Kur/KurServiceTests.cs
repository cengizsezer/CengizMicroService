using CatalogService.Api.Features.Kur.Services;
using Microsoft.EntityFrameworkCore;
using static CatalogService.UnitTests.Kur.KurTestOrtami;

namespace CatalogService.UnitTests.Kur
{
    public class KurServiceTests
    {
        // ---- Ay sonu ----

        [Fact]
        public async Task Ay_sonu_bultenleri_gercek_2026_takvimiyle()
        {
            using var db = YeniContext();
            var servis = Servis(db, new SahteTcmbKurClient(), Istanbul(2026, 12, 13));

            var aylar = await servis.AySonuAsync(2026);

            Assert.Equal(12, aylar.Count);
            Assert.Equal(G(2026, 1, 30), aylar[0].Sonuc!.BultenTarihi);   // 31.01 Cumartesi
            Assert.Equal(G(2026, 4, 29), aylar[3].Sonuc!.BultenTarihi);   // 30.04'ün kendisi sayılmaz
            Assert.Equal(G(2026, 5, 25), aylar[4].Sonuc!.BultenTarihi);   // Kurban Bayramı 26–29.05
            Assert.Equal(G(2026, 11, 27), aylar[10].Sonuc!.BultenTarihi); // 30.11 Pazartesi
            Assert.Equal(G(2026, 5, 31), aylar[4].AySonGunu);
        }

        [Fact]
        public async Task Aralik_30_12_bulteni_gelmeden_bekleniyor()
        {
            using var db = YeniContext();
            var servis = Servis(db, new SahteTcmbKurClient(), Istanbul(2026, 12, 13));

            var aralik = (await servis.AySonuAsync(2026))[11];

            Assert.True(aralik.Bekleniyor);
            Assert.Null(aralik.Sonuc);
        }

        [Fact]
        public async Task Aralik_30_12_bulteni_DBye_girince_dolar()
        {
            using var db = YeniContext();
            var tcmb = new SahteTcmbKurClient();
            var saat = Istanbul(2026, 12, 30, 16, 0);
            var servis = Servis(db, tcmb, saat);

            Assert.True((await servis.AySonuAsync(2026))[11].Bekleniyor);

            tcmb.TodayXmlGunu = G(2026, 12, 30);
            Assert.Equal(BugununBulteniSonucu.Var, await servis.BugununBulteniniCekAsync());

            var aralik = (await servis.AySonuAsync(2026))[11];
            Assert.False(aralik.Bekleniyor);
            Assert.Equal(G(2026, 12, 30), aralik.Sonuc!.BultenTarihi);
        }

        [Fact]
        public async Task Son_hafta_ici_gun_tatilse_ayin_son_gunu_dolar()
        {
            // 29.05.2026 (son hafta içi gün) bayram → DB'ye hiç girmez; ayın son günü (31.05) gelince dolar.
            var tcmb = new SahteTcmbKurClient();

            using (var db = YeniContext())
            {
                var mayis = (await Servis(db, tcmb, Istanbul(2026, 5, 30)).AySonuAsync(2026))[4];
                Assert.True(mayis.Bekleniyor);
                Assert.Null(mayis.Sonuc);
            }

            using (var db = YeniContext())
            {
                var mayis = (await Servis(db, tcmb, Istanbul(2026, 5, 31)).AySonuAsync(2026))[4];
                Assert.False(mayis.Bekleniyor);
                Assert.Equal(G(2026, 5, 25), mayis.Sonuc!.BultenTarihi);
            }
        }

        [Fact]
        public async Task Cekilme_zamani_UTC_saklanir_DTOda_Istanbul_hali_de_doner()
        {
            using var db = YeniContext();
            var servis = Servis(db, new SahteTcmbKurClient(), Istanbul(2026, 12, 14, 15, 40));

            await servis.BulteniGetirAsync(G(2026, 12, 11));
            db.ChangeTracker.Clear();

            var kayit = await db.KurBultenleri.SingleAsync();
            Assert.Equal(new DateTime(2026, 12, 14, 12, 40, 0), kayit.CekilmeZamani);

            var dto = (await servis.SonBultenAsync())!;
            Assert.Equal(DateTimeKind.Utc, dto.CekilmeZamani.Kind);
            Assert.Equal(new DateTime(2026, 12, 14, 12, 40, 0, DateTimeKind.Utc), dto.CekilmeZamani);
            Assert.Equal(new DateTimeOffset(2026, 12, 14, 15, 40, 0, TimeSpan.FromHours(3)), dto.CekilmeZamaniIstanbul);
            Assert.Equal(TimeSpan.FromHours(3), dto.CekilmeZamaniIstanbul.Offset);
        }

        [Fact]
        public async Task Gelecek_aylar_bekleniyor_ve_TCMBye_gidilmez()
        {
            using var db = YeniContext();
            var tcmb = new SahteTcmbKurClient();
            var servis = Servis(db, tcmb, Istanbul(2026, 3, 10));

            var aylar = await servis.AySonuAsync(2026);

            Assert.All(aylar.Skip(2), a => { Assert.True(a.Bekleniyor); Assert.Null(a.Sonuc); });
            Assert.DoesNotContain(tcmb.ArsivCagrilari, g => g.Month >= 3);
        }

        // ---- Fallback ----

        [Fact]
        public async Task Bayram_gunu_istenince_onceki_bulten_doner()
        {
            using var db = YeniContext();
            var servis = Servis(db, new SahteTcmbKurClient(), Istanbul(2026, 12, 13));

            var sonuc = await servis.BulteniGetirAsync(G(2026, 5, 29));

            Assert.NotNull(sonuc);
            Assert.Equal(G(2026, 5, 29), sonuc!.IstenenTarih);
            Assert.Equal(G(2026, 5, 25), sonuc.BultenTarihi);
            Assert.True(sonuc.GeriyeGidildi);
            Assert.Equal(G(2026, 5, 26), sonuc.Bulten.FaturaTarihi);
        }

        [Fact]
        public async Task Gecmis_gunun_404u_bellekte_tutulur_ikinci_istekte_TCMBye_gidilmez()
        {
            using var db = YeniContext();
            var tcmb = new SahteTcmbKurClient();
            var yok = new KurBulteniYokKaydi();
            var servis = Servis(db, tcmb, Istanbul(2026, 12, 13), yok);

            await servis.BulteniGetirAsync(G(2026, 5, 29));
            var ilkCagri = tcmb.ArsivCagrilari.Count;

            var ikinci = await servis.BulteniGetirAsync(G(2026, 5, 29));

            Assert.Equal(G(2026, 5, 25), ikinci!.BultenTarihi);
            Assert.Equal(ilkCagri, tcmb.ArsivCagrilari.Count);
            Assert.Equal(4, yok.Sayi);
        }

        [Fact]
        public async Task Bugunun_404u_cachelenmez_yayimlaninca_bugunku_bulten_doner()
        {
            using var db = YeniContext();
            var tcmb = new SahteTcmbKurClient();
            var yok = new KurBulteniYokKaydi();
            tcmb.Yok.Add(G(2026, 12, 14));                     // 10:00 — henüz yayımlanmadı
            var servis = Servis(db, tcmb, Istanbul(2026, 12, 14, 10, 0), yok);

            var sabah = await servis.BulteniGetirAsync(G(2026, 12, 14));
            Assert.Equal(G(2026, 12, 11), sabah!.BultenTarihi);
            Assert.False(yok.Iceriyor(G(2026, 12, 14)));

            tcmb.Yok.Remove(G(2026, 12, 14));                  // 15:30 — yayımlandı
            var aksam = await servis.BulteniGetirAsync(G(2026, 12, 14));
            Assert.Equal(G(2026, 12, 14), aksam!.BultenTarihi);
            Assert.False(aksam.GeriyeGidildi);
        }

        [Fact]
        public async Task Hafta_sonu_gunleri_icin_TCMBye_istek_atilmaz()
        {
            using var db = YeniContext();
            var tcmb = new SahteTcmbKurClient();
            var servis = Servis(db, tcmb, Istanbul(2026, 12, 14));

            var sonuc = await servis.BulteniGetirAsync(G(2026, 12, 13)); // Pazar

            Assert.Equal(G(2026, 12, 11), sonuc!.BultenTarihi);
            Assert.Equal(new[] { G(2026, 12, 11) }, tcmb.ArsivCagrilari);
        }

        [Fact]
        public async Task DBde_olan_bulten_icin_TCMBye_gidilmez_ve_tekrar_kaydedilmez()
        {
            using var db = YeniContext();
            var tcmb = new SahteTcmbKurClient();
            var servis = Servis(db, tcmb, Istanbul(2026, 12, 13));

            await servis.BulteniGetirAsync(G(2026, 12, 11));
            await servis.BulteniGetirAsync(G(2026, 12, 11));

            Assert.Single(tcmb.ArsivCagrilari);
            Assert.Equal(1, await db.KurBultenleri.CountAsync());
            Assert.Equal(2, await db.KurSatirlari.CountAsync());
        }

        [Fact]
        public async Task Kaydedilen_bultende_efektifi_olmayan_doviz_null_kalir()
        {
            using var db = YeniContext();
            var servis = Servis(db, new SahteTcmbKurClient(), Istanbul(2026, 12, 13));

            var sonuc = await servis.BulteniGetirAsync(G(2026, 12, 11));

            var ron = sonuc!.Bulten.Satirlar.Single(s => s.DovizKodu == "RON");
            Assert.Null(ron.EfektifAlis);
            Assert.Null(ron.EfektifSatis);
        }

        [Fact]
        public async Task On_bir_gunde_bulten_yoksa_null()
        {
            using var db = YeniContext();
            var tcmb = new SahteTcmbKurClient();
            for (var g = G(2026, 12, 1); g <= G(2026, 12, 11); g = g.AddDays(1)) tcmb.Yok.Add(g);
            var servis = Servis(db, tcmb, Istanbul(2026, 12, 13));

            Assert.Null(await servis.BulteniGetirAsync(G(2026, 12, 11)));
            Assert.DoesNotContain(G(2026, 11, 30), tcmb.ArsivCagrilari);
        }

        [Fact]
        public async Task Gelecek_tarih_kural_hatasidir()
        {
            using var db = YeniContext();
            var servis = Servis(db, new SahteTcmbKurClient(), Istanbul(2026, 12, 13));

            await Assert.ThrowsAsync<KurKuralException>(() => servis.BulteniGetirAsync(G(2026, 12, 14)));
        }

        // ---- today.xml ----

        [Fact]
        public async Task Today_xml_onceki_gunu_gosteriyorsa_bugunun_bulteni_sayilmaz()
        {
            using var db = YeniContext();
            var tcmb = new SahteTcmbKurClient { TodayXmlGunu = G(2026, 12, 11) };
            var servis = Servis(db, tcmb, Istanbul(2026, 12, 14, 15, 40));

            Assert.Equal(BugununBulteniSonucu.HenuzYok, await servis.BugununBulteniniCekAsync());
            Assert.False(await db.KurBultenleri.AnyAsync(b => b.BultenTarihi == G(2026, 12, 14)));

            tcmb.TodayXmlGunu = G(2026, 12, 14);
            Assert.Equal(BugununBulteniSonucu.Var, await servis.BugununBulteniniCekAsync());
            Assert.Equal(2, await db.KurBultenleri.CountAsync());
        }

        [Fact]
        public async Task Son_bulten_en_yeni_tarihlidir()
        {
            using var db = YeniContext();
            var servis = Servis(db, new SahteTcmbKurClient(), Istanbul(2026, 12, 13));

            Assert.Null(await servis.SonBultenAsync());

            await servis.BulteniGetirAsync(G(2026, 12, 9));
            await servis.BulteniGetirAsync(G(2026, 12, 11));
            await servis.BulteniGetirAsync(G(2026, 12, 10));

            Assert.Equal(G(2026, 12, 11), (await servis.SonBultenAsync())!.BultenTarihi);
        }
    }
}
