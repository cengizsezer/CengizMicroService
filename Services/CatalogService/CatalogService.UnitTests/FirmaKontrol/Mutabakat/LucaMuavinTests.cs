using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.UnitTests.FirmaKontrol.Mutabakat
{
    public class LucaMuavinTests
    {
        private const int Yil = MuavinTestVerisi.Yil;

        private static CatalogContext Ctx(string ad) =>
            new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(ad).Options, new FixedTenantAccessor("201"));

        private static async Task<string> FirmaliDb(string unvan = "Örnek Tekstil A.Ş.")
        {
            var ad = $"muavin-{Guid.NewGuid():N}";
            await using var db = Ctx(ad);
            db.Firmalar.Add(new Firma { Id = 1, Unvan = unvan, KisaAd = unvan.Split(' ')[0] });
            await db.SaveChangesAsync();
            return ad;
        }

        private static MuavinTestVerisi Kucuk() => new MuavinTestVerisi()
            .Fis("01.01", "00001", "AÇILIŞ FİŞİ", ("102.01", 500m, 0m), ("500.01", 0m, 500m))
            .Fis("15.02", "00002", "Kira", ("770.01.12", 100.10m, 0m), ("102.01", 0m, 100.10m))
            .Fis("16.02", "00003", "Yakıt", ("770.01.1", 7m, 0m), ("102.01", 0m, 7m));

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Sutunlar_basliktan_bulunur_toplam_satirlari_atlanir(bool karisik)
        {
            var s = LucaMuavinOkuyucu.Oku(Kucuk().Dosya(sutunlarKarisik: karisik), Yil);

            Assert.Empty(s.Hatalar);
            Assert.Equal(MuavinTestVerisi.Unvan, s.Unvan);
            Assert.Equal(4, s.HesapSayisi);
            Assert.Equal(6, s.Satirlar.Count);
            Assert.Equal(607.10m, s.Satirlar.Sum(x => x.Borc));
            var kira = Assert.Single(s.Satirlar, x => x.HesapKodu == "770 01 12");
            Assert.Equal((new DateTime(Yil, 2, 15), "00002", "Kira", 100.10m, 0m), (kira.Tarih, kira.FisNo, kira.Aciklama, kira.Borc, kira.Alacak));
        }

        [Fact]
        public void Bakiye_borc_ve_alacaktan_hesaplanir_acilis_dahil()
        {
            var d = new MuavinDefteri(Yil, LucaMuavinOkuyucu.Oku(Kucuk().Dosya(), Yil).Satirlar);
            Assert.Equal(500m, d.AySonuBakiyesi(1, "102 01"));
            Assert.Equal(392.90m, d.AySonuBakiyesi(2, "102 01"));
        }

        [Fact]
        public void Dengesiz_dosya_farkiyla_reddedilir()
        {
            var s = LucaMuavinOkuyucu.Oku(Kucuk().Fis("20.02", "00004", "Tek taraf", ("100.01", 12.34m, 0m)).Dosya(), Yil);
            Assert.False(s.Gecerli);
            Assert.Contains("fark 12,34", Assert.Single(s.Hatalar));
        }

        [Fact]
        public void Baska_yilin_dosyasi_reddedilir()
            => Assert.Contains("seçili yıl 2025", Assert.Single(LucaMuavinOkuyucu.Oku(Kucuk().Dosya(), 2025).Hatalar));

        [Fact]
        public void Muavin_olmayan_ve_bozuk_dosya_reddedilir()
        {
            Assert.False(LucaMuavinOkuyucu.Oku(new MemoryStream([1, 2, 3]), Yil).Gecerli);
            using var wb = new ClosedXML.Excel.XLWorkbook();
            wb.Worksheets.Add("x").Cell(1, 1).Value = "Başka bir tablo";
            var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;
            Assert.Equal([LucaMuavinOkuyucu.BicimHatasi], LucaMuavinOkuyucu.Oku(ms, Yil).Hatalar);
        }

        [Fact]
        public async Task Yeni_yukleme_eskisinin_yerine_gecer_bozuk_yuklemede_eskisi_kalir()
        {
            var ad = await FirmaliDb();
            Assert.True((await new LucaMuaviniService(Ctx(ad)).YukleAsync(1, Yil, Kucuk().Dosya(), "ilk.xlsx", false)).Kaydedildi);

            var dengesiz = Kucuk().Fis("20.02", "00004", "Tek taraf", ("100.01", 1m, 0m)).Dosya();
            var red = await new LucaMuaviniService(Ctx(ad)).YukleAsync(1, Yil, dengesiz, "bozuk.xlsx", false);
            Assert.False(red.Kaydedildi);
            var ozet = await new LucaMuaviniService(Ctx(ad)).OzetAsync(1, Yil);
            Assert.Equal(("ilk.xlsx", 6, new DateTime(Yil, 2, 16)), (ozet!.DosyaAdi, ozet.SatirSayisi, ozet.SonFisTarihi));

            var yeni = Kucuk().Fis("31.03", "00005", "Mart", ("770.02", 5m, 0m), ("102.01", 0m, 5m)).Dosya();
            Assert.True((await new LucaMuaviniService(Ctx(ad)).YukleAsync(1, Yil, yeni, "yeni.xlsx", false)).Kaydedildi);

            await using var db = Ctx(ad);
            Assert.Equal("yeni.xlsx", Assert.Single(db.LucaMuavinleri).DosyaAdi);
            Assert.Equal(8, db.LucaMuavinSatirlari.Count());
        }

        [Fact]
        public async Task Unvan_benzemiyorsa_onaysiz_kaydedilmez()
        {
            var ad = await FirmaliDb("Bambaşka Gıda Ltd. Şti.");
            var s = await new LucaMuaviniService(Ctx(ad)).YukleAsync(1, Yil, Kucuk().Dosya(), "a.xlsx", false);
            Assert.True(s.UnvanOnayiGerekli);
            Assert.Null(await new LucaMuaviniService(Ctx(ad)).OzetAsync(1, Yil));
            Assert.True((await new LucaMuaviniService(Ctx(ad)).YukleAsync(1, Yil, Kucuk().Dosya(), "a.xlsx", true)).Kaydedildi);
        }

        [Fact]
        public async Task Ust_hesap_altindakileri_okur_benzer_kodu_okumaz()
        {
            var ad = await FirmaliDb();
            var servis = new LucaMuaviniService(Ctx(ad));
            await servis.YukleAsync(1, Yil, Kucuk().Dosya(), "a.xlsx", false);

            Assert.Equal(2, (await servis.SatirlarAsync(1, Yil, "770")).Count);
            Assert.Equal("770 01 1", Assert.Single(await servis.SatirlarAsync(1, Yil, "770.01.1")).HesapKodu);
            Assert.Single(await servis.SatirlarAsync(1, Yil, "770 01", bit: new DateTime(Yil, 2, 15)));
        }

        [Theory]
        [InlineData("770.01.1", "770.01.12", false)]
        [InlineData("770.01.1", "770 01 1", true)]
        [InlineData("770.01", "770.01.12", true)]
        [InlineData("770", "770.01.12", true)]
        [InlineData("77", "770.01", false)]
        public void Kapsama_seviye_bazinda(string ust, string kod, bool beklenen)
            => Assert.Equal(beklenen, HesapKodlari.Kapsar(HesapKodlari.Normalize(ust), HesapKodlari.Normalize(kod)));

        [Theory]
        [InlineData("ÖRNEK TEKSTİL ANONİM ŞİRKETİ", "Örnek Tekstil A.Ş.", true)]
        [InlineData("ORNEK TEKSTIL MAGAZACILIK ANONIM SIRKETI", "Örnek Mağazacılık", true)]
        [InlineData("BAŞKA TEKSTİL A.Ş.", "Örnek Tekstil A.Ş.", false)]
        [InlineData("", "Örnek Tekstil A.Ş.", false)]
        public void Unvan_benzerligi(string dosya, string firma, bool beklenen) => Assert.Equal(beklenen, SadeMetin.UnvanBenzer(dosya, firma));

        // ── Ortak kavramlar ──

        private static bool Bordro(MuavinFisi f, params string[] haric) => MuavinDefteri.BordroFisiMi(f, ["740 01", "770 01"], haric);

        [Fact]
        public void Bordro_fisi_gideri_borclandirip_335_361i_alacaklandirandir()
        {
            var d = new MuavinTestVerisi()
                .BordroFisi("31.01", "1")
                .Fis("31.01", "2", "Virman", ("740.01", 50m, 0m), ("770.01", 0m, 50m))
                .Fis("20.02", "3", "Ödeme", ("335.01", 700m, 0m), ("102.01", 0m, 700m))
                .Fis("21.02", "4", "Sigorta poliçesi", ("770.01.5", 10m, 0m), ("335.02", 0m, 10m)).Defter();

            Assert.Equal(["1", "4"], d.Fisler.Where(f => Bordro(f)).Select(f => f.No));
            Assert.Equal(["1"], d.Fisler.Where(f => Bordro(f, "335 02")).Select(f => f.No));
        }

        [Fact]
        public void Yil_sonu_yansitma_ve_kapanis_fisleri_ne_bordro_ne_bakiye()
        {
            var d = new MuavinTestVerisi()
                .BordroFisi("31.12", "10")
                .Fis("31.12", "11", "Yansıtma", ("632.01", 1130m, 0m), ("741.01", 0m, 1130m))
                .Fis("31.12", "12", "Kapanış", ("741.01", 1130m, 0m), ("740.01", 0m, 1130m))
                .Fis("31.12", "13", "Bilanço kapanış fişi", ("335.01", 700m, 0m), ("361.01", 270m, 0m), ("500.01", 0m, 970m)).Defter();

            Assert.Equal(["11", "12", "13"], d.Fisler.Where(f => f.Kapanis).Select(f => f.No));
            Assert.Equal(["10"], d.Fisler.Where(f => Bordro(f)).Select(f => f.No));
            Assert.Equal(-700m, d.AySonuBakiyesi(12, "335 01"));
        }

        [Fact]
        public void Acilis_yalniz_1_Ocak_ve_aciklamasindan_anlasilir()
        {
            var d = new MuavinTestVerisi()
                .Fis("01.01", "1", "01/01/2026-Açılış fişi", ("102.01", 5m, 0m), ("500.01", 0m, 5m))
                .Fis("01.01", "2", "Kira", ("770.03", 5m, 0m), ("102.01", 0m, 5m)).Defter();
            Assert.Equal(["2"], d.AyFisleri(1).Select(f => f.No));
            Assert.True(d.AcilisVar);
        }
    }
}
