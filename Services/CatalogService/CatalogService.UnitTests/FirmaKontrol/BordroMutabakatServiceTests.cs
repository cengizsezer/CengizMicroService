using System.Text.Json;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using CatalogService.Api.Features.FirmaKontrol.Domain;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.UnitTests.FirmaKontrol
{
    /// <summary>
    /// BordroMutabakatService — EF InMemory (VergiBeyannameServiceTests deseni). InMemory
    /// unique index'i zorlamaz; testler bu yüzden tekilliği satır sayısıyla doğrular.
    /// </summary>
    public class BordroMutabakatServiceTests
    {
        private const int FirmaId = 1;
        private const int Yil = 2026;

        private static readonly string OrnekDosya = Path.Combine(
            AppContext.BaseDirectory, "TestData", "BordroMutabakat", "ornek-bordro-icmali-2026.xlsx");

        private static CatalogContext YeniContext(string ad) =>
            new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(ad).Options,
                new FixedTenantAccessor("201"));

        private static async Task<(BordroMutabakatService Servis, string DbAdi)> HazirAsync()
        {
            var ad = $"bordro-{Guid.NewGuid()}";
            await using var db = YeniContext(ad);
            db.Firmalar.Add(new Firma { Id = FirmaId, Unvan = "Örnek Danışmanlık A.Ş.", KisaAd = "Örnek" });
            await db.SaveChangesAsync();
            return (new BordroMutabakatService(YeniContext(ad)), ad);
        }

        private static async Task<BordroIcmalYuklemeSonucuDto> OrnekYukleAsync(BordroMutabakatService s)
        {
            await using var fs = File.OpenRead(OrnekDosya);
            return await s.IcmalYukleAsync(FirmaId, Yil, fs, "ornek-bordro-icmali-2026.xlsx");
        }

        private static MemoryStream KucukIcmal(params (int Ay, double Brut)[] aylar)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Icmal");
            string[] baslik =
            [
                "Ay", "Brüt Ücret", "SGK İşçi Payı", "İşsizlik İşçi Payı", "SGK İşveren Payı", "İşsizlik İşveren Payı",
                "5510 Teşvik İndirimi", "Ödenecek Gelir Vergisi", "Ödenecek Damga Vergisi", "Net Ödenecek"
            ];
            for (var c = 0; c < baslik.Length; c++) ws.Cell(1, c + 1).Value = baslik[c];
            var r = 2;
            foreach (var (ay, brut) in aylar)
            {
                ws.Cell(r, 1).Value = ay;
                ws.Cell(r, 2).Value = brut;
                for (var c = 3; c <= 9; c++) ws.Cell(r, c).Value = 0;
                ws.Cell(r, 10).Value = brut; // kesinti yok: net = brüt, makullük uyarısı çıkmaz
                r++;
            }
            var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;
            return ms;
        }

        private static async Task CariMizanEkleAsync(string dbAdi,
            IEnumerable<(string Kod, decimal Bakiye)> satirlar,
            IEnumerable<(string Kod, decimal Bakiye)> dugumler)
        {
            await using var db = YeniContext(dbAdi);
            foreach (var (kod, b) in satirlar)
                db.FirmaKontrolMizanSatirlari.Add(new FirmaKontrolMizanSatir
                    { FirmaId = FirmaId, Donem = 1, Yil = Yil, Kod = kod, Bakiye = b, UploadedAt = new DateTime(2027, 1, 20, 9, 0, 0, DateTimeKind.Utc) });
            db.FirmaKontrolMizanAgaclari.Add(new FirmaKontrolMizanAgac
            {
                FirmaId = FirmaId, Donem = 1, Yil = Yil,
                DugumlerJson = JsonSerializer.Serialize(
                    dugumler.Select(d => new MizanHamDugumDto { Kod = d.Kod, Bakiye = d.Bakiye }).ToList(),
                    new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
            });
            await db.SaveChangesAsync();
        }

        // Örnek dosyanın "Beklenen Mutabakat" sayfasındaki Aralık tutarları; alacak hesapları negatif.
        private static readonly (string, decimal)[] OrnekCariSatirlar =
        [
            ("770", 5975928.36m), ("335", -273693.62m), ("360", -87581.88m), ("361", -156198.53m)
        ];

        private static readonly (string, decimal)[] OrnekCariDugumler =
        [
            ("360 01", -85358.70m), ("360 02", -2223.18m)
        ];

        // ---------------- (a) hatalı dosya → hiçbir satır kaydedilmez ----------------

        [Fact]
        public async Task Hatali_dosya_hicbir_sey_kaydetmez_onceki_icmal_yerinde_kalir()
        {
            var (s, ad) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);

            using var bozuk = new MemoryStream("excel değil"u8.ToArray());
            var sonuc = await s.IcmalYukleAsync(FirmaId, Yil, bozuk, "bozuk.xlsx");

            Assert.False(sonuc.Basarili);
            Assert.NotEmpty(sonuc.Hatalar);
            Assert.Null(sonuc.Icmal);

            await using var db = YeniContext(ad);
            var kayitli = await db.BordroIcmalAylari.Where(a => a.FirmaId == FirmaId && a.Yil == Yil).ToListAsync();
            Assert.Equal(12, kayitli.Count);
            Assert.All(kayitli, a => Assert.Equal("ornek-bordro-icmali-2026.xlsx", a.DosyaAdi));
        }

        [Fact]
        public async Task Hatali_dosya_bos_veritabaninda_satir_acmaz()
        {
            var (s, ad) = await HazirAsync();
            using var bozuk = new MemoryStream("excel değil"u8.ToArray());

            Assert.False((await s.IcmalYukleAsync(FirmaId, Yil, bozuk, "bozuk.xlsx")).Basarili);

            await using var db = YeniContext(ad);
            Assert.Equal(0, await db.BordroIcmalAylari.CountAsync());
        }

        // ---------------- (b) ikinci yükleme eskisinin yerine geçer ----------------

        [Fact]
        public async Task Ikinci_yukleme_eskisinin_yerine_gecer()
        {
            var (s, ad) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);

            using var ikinci = KucukIcmal((1, 1000.00), (2, 2000.00));
            var sonuc = await s.IcmalYukleAsync(FirmaId, Yil, ikinci, @"C:\yol\ikinci.xlsx");

            Assert.True(sonuc.Basarili);
            Assert.Equal([1, 2], sonuc.Icmal!.Aylar.Select(a => a.Ay));
            Assert.Equal("ikinci.xlsx", sonuc.Icmal.DosyaAdi); // yol atılır

            await using var db = YeniContext(ad);
            var kayitli = await db.BordroIcmalAylari.Where(a => a.FirmaId == FirmaId && a.Yil == Yil)
                .OrderBy(a => a.Ay).ToListAsync();
            Assert.Equal(2, kayitli.Count);
            Assert.Equal(1000.00m, kayitli[0].Brut);
            Assert.Equal(2000.00m, kayitli[1].Brut);
        }

        [Fact]
        public async Task Yukleme_baska_yila_dokunmaz_ve_sil_yalniz_o_yili_siler()
        {
            var (s, ad) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);
            using var onceki = KucukIcmal((12, 5000.00));
            Assert.True((await s.IcmalYukleAsync(FirmaId, Yil - 1, onceki, "2025.xlsx")).Basarili);

            await s.IcmalSilAsync(FirmaId, Yil);

            Assert.Empty((await s.IcmalGetirAsync(FirmaId, Yil)).Aylar);
            Assert.Single((await s.IcmalGetirAsync(FirmaId, Yil - 1)).Aylar);
        }

        [Fact]
        public async Task Olmayan_firmaya_yukleme_KeyNotFound()
        {
            var (s, _) = await HazirAsync();
            using var dosya = KucukIcmal((1, 1000.00));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => s.IcmalYukleAsync(999, Yil, dosya, "x.xlsx"));
        }

        // ---------------- (c) mizan yokken mutabakat hata döner ----------------

        [Fact]
        public async Task Mizan_yokken_mutabakat_hata_doner()
        {
            var (s, _) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);

            var m = await s.MutabakatHesaplaAsync(FirmaId, Yil, null, false);

            Assert.False(m.Gecerli);
            Assert.Equal([BordroMutabakatService.MizanYokHatasi], m.Hatalar);
            Assert.Empty(m.Satirlar);
            Assert.Equal(Enumerable.Range(1, 12), m.YukluAylar);
            Assert.Equal("ornek-bordro-icmali-2026.xlsx", m.IcmalDosyaAdi);
            Assert.Null(m.MizanYuklenmeTarihi);
        }

        [Fact]
        public async Task Icmal_yokken_mutabakat_hata_doner()
        {
            var (s, ad) = await HazirAsync();
            await CariMizanEkleAsync(ad, OrnekCariSatirlar, OrnekCariDugumler);

            var m = await s.MutabakatHesaplaAsync(FirmaId, Yil, null, false);

            Assert.False(m.Gecerli);
            Assert.Equal([BordroMutabakatService.IcmalYokHatasi], m.Hatalar);
            Assert.Null(m.KarsilastirmaAyi);
        }

        [Fact]
        public async Task Onceki_donem_mizani_cari_sayilmaz()
        {
            var (s, ad) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);
            await using (var db = YeniContext(ad))
            {
                db.FirmaKontrolMizanSatirlari.Add(new FirmaKontrolMizanSatir
                    { FirmaId = FirmaId, Donem = 0, Yil = Yil, Kod = "361", Bakiye = -1m });
                await db.SaveChangesAsync();
            }

            var m = await s.MutabakatHesaplaAsync(FirmaId, Yil, null, false);
            Assert.Contains(BordroMutabakatService.MizanYokHatasi, m.Hatalar);
        }

        // ---------------- uçtan uca ----------------

        [Fact]
        public async Task Ornek_icmal_ve_cari_mizanla_aralik_tutuyor()
        {
            var (s, ad) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);
            await CariMizanEkleAsync(ad, OrnekCariSatirlar, OrnekCariDugumler);
            await s.EslemeKaydetAsync(FirmaId, new BordroHesapEslemesiDto
            {
                GiderHesaplari = ["770"], GvHesaplari = ["360.01"], DvHesaplari = ["360-02"],
                SgkHesaplari = ["361"], NetHesaplari = ["335"], TesvikGelirHesaplari = ["602"],
            });

            var m = await s.MutabakatHesaplaAsync(FirmaId, Yil, null, false);

            Assert.True(m.Gecerli, string.Join(" | ", m.Hatalar));
            Assert.Empty(m.Uyarilar);
            Assert.Equal(12, m.KarsilastirmaAyi);
            Assert.Equal(new DateTime(2027, 1, 20, 9, 0, 0, DateTimeKind.Utc), m.MizanYuklenmeTarihi);
            Assert.NotNull(m.IcmalYuklenmeTarihi);
            Assert.All(m.Satirlar, x => Assert.True(x.Tutuyor, x.Aciklama));

            Assert.Equal(5975928.36m, m.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.PersonelGideri).Beklenen);
            Assert.Equal(273693.62m, m.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.PersoneleBorclar335).Beklenen);
            Assert.Equal(87581.88m, m.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.OdenecekVergiler360).Beklenen);
            Assert.Equal(156198.53m, m.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.OdenecekSgk361).Beklenen);
            Assert.Equal("OdenecekSgk361", m.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.OdenecekSgk361).HesapGrubuAdi);
        }

        [Fact]
        public async Task Varsayilan_eslemede_360_ana_hesap_uyarisi()
        {
            var (s, ad) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);
            await CariMizanEkleAsync(ad, OrnekCariSatirlar, OrnekCariDugumler);

            var m = await s.MutabakatHesaplaAsync(FirmaId, Yil, 12, false);

            Assert.True(m.Gecerli);
            Assert.Contains(BordroMutabakatService.Ana360Uyarisi, m.Uyarilar);
            // Varsayılan GV=["360"], DV=[]: 360 ana hesabı GV+DV toplamını taşıdığı için tutar.
            Assert.True(m.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.OdenecekVergiler360).Tutuyor);
        }

        [Fact]
        public async Task Mizanda_ayni_kod_iki_kez_hata_olarak_doner_istisna_firlatmaz()
        {
            var (s, ad) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);
            await CariMizanEkleAsync(ad, OrnekCariSatirlar, [("360 01", -1m), ("360.01", -2m)]);

            var m = await s.MutabakatHesaplaAsync(FirmaId, Yil, null, false);

            Assert.False(m.Gecerli);
            Assert.Contains(m.Hatalar, h => h.StartsWith("Cari mizan okunamadı") && h.Contains("360 01"));
            Assert.Empty(m.Satirlar);
        }

        [Fact]
        public async Task Gecersiz_karsilastirma_ayi_hesaplayici_hatasi_olarak_doner()
        {
            var (s, ad) = await HazirAsync();
            Assert.True((await OrnekYukleAsync(s)).Basarili);
            await CariMizanEkleAsync(ad, OrnekCariSatirlar, OrnekCariDugumler);

            var m = await s.MutabakatHesaplaAsync(FirmaId, Yil, 13, false);

            Assert.False(m.Gecerli);
            Assert.Contains(m.Hatalar, h => h.Contains("Karşılaştırma ayı geçersiz"));
        }

        // ---------------- eşleme ----------------

        [Fact]
        public async Task Esleme_kaydi_yoksa_varsayilan()
        {
            var (s, _) = await HazirAsync();
            var e = await s.EslemeGetirAsync(FirmaId);

            Assert.True(e.VarsayilanMi);
            Assert.Equal(["770"], e.GiderHesaplari);
            Assert.Equal(["360"], e.GvHesaplari);
            Assert.Empty(e.DvHesaplari);
            Assert.Equal(["361"], e.SgkHesaplari);
            Assert.Equal(["335"], e.NetHesaplari);
            Assert.Equal(["602"], e.TesvikGelirHesaplari);
            Assert.Equal(TesvikKayitSekli.GiderdenDusulur, e.TesvikKayitSekli);
        }

        [Fact]
        public async Task Esleme_kaydet_normalize_eder_bos_ve_yinelenenleri_atar()
        {
            var (s, ad) = await HazirAsync();
            await s.EslemeKaydetAsync(FirmaId, new BordroHesapEslemesiDto
            {
                GiderHesaplari = ["770.01", " 770 01 ", "770-02", "", "  "],
                GvHesaplari = ["360.01"],
                TesvikKayitSekli = TesvikKayitSekli.Gelir602,
                VarsayilanMi = true, // istekte yok sayılır
            });

            // İkinci kaydetme güncelleme olmalı, yeni kayıt değil.
            var e = await s.EslemeKaydetAsync(FirmaId, new BordroHesapEslemesiDto
            {
                GiderHesaplari = ["770.01", " 770 01 ", "770-02", "", "  "],
                GvHesaplari = ["360.01"],
                TesvikKayitSekli = TesvikKayitSekli.Gelir602,
            });

            Assert.False(e.VarsayilanMi);
            Assert.Equal(["770 01", "770 02"], e.GiderHesaplari);
            Assert.Equal(["360 01"], e.GvHesaplari);
            Assert.Empty(e.SgkHesaplari); // açıkça boş gönderildi; varsayılan geri gelmez
            Assert.Equal(TesvikKayitSekli.Gelir602, e.TesvikKayitSekli);

            var okunan = await s.EslemeGetirAsync(FirmaId);
            Assert.Equal(e.GiderHesaplari, okunan.GiderHesaplari);
            Assert.False(okunan.VarsayilanMi);

            await using var db = YeniContext(ad);
            Assert.Equal(1, await db.BordroHesapEslemeleri.CountAsync(x => x.FirmaId == FirmaId));
        }

        [Fact]
        public async Task Esleme_gecersiz_tesvik_kayit_sekli_reddedilir()
        {
            var (s, _) = await HazirAsync();
            await Assert.ThrowsAsync<ArgumentException>(() => s.EslemeKaydetAsync(FirmaId,
                new BordroHesapEslemesiDto { TesvikKayitSekli = (TesvikKayitSekli)7 }));
        }
    }
}
