using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using CatalogService.Api.Features.FirmaKontrol.Domain;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using static CatalogService.UnitTests.FirmaKontrol.LucaUcretBordrosuParserTests;

namespace CatalogService.UnitTests.FirmaKontrol
{
    /// <summary>BordroMutabakatService — Luca aylık bordro yüklemesi (EF InMemory).</summary>
    public class BordroLucaYuklemeTests
    {
        private const int FirmaId = 1;
        private const int Yil = 2026;

        private static readonly string IcmalDosya = Path.Combine(
            AppContext.BaseDirectory, "TestData", "BordroMutabakat", "ornek-bordro-icmali-2026.xlsx");

        private static CatalogContext Context(string ad) =>
            new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(ad).Options,
                new FixedTenantAccessor("201"));

        private static async Task<(BordroMutabakatService Servis, string DbAdi)> HazirAsync()
        {
            var ad = $"bordro-luca-{Guid.NewGuid()}";
            await using var db = Context(ad);
            db.Firmalar.Add(new Firma { Id = FirmaId, Unvan = "Örnek Danışmanlık A.Ş.", KisaAd = "Örnek" });
            await db.SaveChangesAsync();
            return (new BordroMutabakatService(Context(ad)), ad);
        }

        private static MemoryStream Kasim() => LucaDegistir(ws => BaslikYaz(ws, "KASIM 2026 ÜCRET BORDROSU"));

        private static async Task<List<BordroIcmalAy>> AylarAsync(string db)
        {
            await using var c = Context(db);
            return await c.BordroIcmalAylari.AsNoTracking().OrderBy(a => a.Ay).ToListAsync();
        }

        [Fact]
        public async Task Aylik_bordrolar_ayri_yuklenir_ayni_ay_tekrar_yuklenince_guncellenir()
        {
            var (s, db) = await HazirAsync();

            await using (var kasim = Kasim())
                Assert.True((await s.IcmalYukleAsync(FirmaId, Yil, kasim, "kasim.xls")).Basarili);
            await using (var aralik = File.OpenRead(LucaDosya))
                Assert.True((await s.IcmalYukleAsync(FirmaId, Yil, aralik, "aralik.xls")).Basarili);

            var aylar = await AylarAsync(db);
            Assert.Equal([11, 12], aylar.Select(a => a.Ay));
            Assert.Equal("kasim.xls", aylar[0].DosyaAdi);
            Assert.Equal("aralik.xls", aylar[1].DosyaAdi);

            // Aralık düzeltilmiş haliyle tekrar: hâlâ iki ay, Aralık güncel, Kasım dokunulmamış.
            await using (var duzeltilmis = LucaDegistir(ws => Deger(ws, "Toplam Kişi Sayısı").SetCellValue(5d)))
            {
                var sonuc = await s.IcmalYukleAsync(FirmaId, Yil, duzeltilmis, "aralik-duzeltme.xls");
                Assert.True(sonuc.Basarili);
                var icmal = sonuc.Icmal!;
                Assert.Equal("2 dosya", icmal.DosyaAdi);
                Assert.Equal(["kasim.xls", "aralik-duzeltme.xls"], icmal.Aylar.Select(a => a.DosyaAdi));
            }

            aylar = await AylarAsync(db);
            Assert.Equal([11, 12], aylar.Select(a => a.Ay));
            Assert.Equal(5, aylar[1].PersonelSayisi);
            Assert.Equal("aralik-duzeltme.xls", aylar[1].DosyaAdi);
            Assert.Equal(4, aylar[0].PersonelSayisi);
            Assert.Equal("kasim.xls", aylar[0].DosyaAdi);
        }

        [Fact]
        public async Task Dosya_yili_secili_yildan_farkliysa_hata_ve_kayit_yok()
        {
            var (s, db) = await HazirAsync();
            await using var fs = File.OpenRead(LucaDosya);

            var sonuc = await s.IcmalYukleAsync(FirmaId, 2025, fs, "aralik.xls");

            Assert.False(sonuc.Basarili);
            Assert.Null(sonuc.Icmal);
            Assert.Contains(sonuc.Hatalar, h => h.Contains("Aralık 2026") && h.Contains("seçili yıl 2025"));
            var d = Assert.Single(sonuc.Dosyalar);
            Assert.False(d.Kaydedildi);
            Assert.Equal("LucaAylik", d.Bicim);
            Assert.Empty(await AylarAsync(db));
        }

        [Fact]
        public async Task Ozet_etiketi_eksikse_hata_ve_kayit_yok()
        {
            var (s, db) = await HazirAsync();
            await using var ms = LucaDegistir(ws => Hucre(ws, "Net Damga Vergisi").SetCellValue("—"));

            var sonuc = await s.IcmalYukleAsync(FirmaId, Yil, ms, "aralik.xls");

            Assert.False(sonuc.Basarili);
            Assert.Contains(sonuc.Hatalar, h => h.Contains("'Net Damga Vergisi'"));
            Assert.Empty(await AylarAsync(db));
        }

        [Fact]
        public async Task Ozel_kesinti_varsa_kaydedilir_ve_uyari_doner()
        {
            var (s, db) = await HazirAsync();
            await using var ms = LucaDegistir(ws => Deger(ws, "Özel Kesintiler").SetCellValue(250d));

            var sonuc = await s.IcmalYukleAsync(FirmaId, Yil, ms, "aralik.xls");

            Assert.True(sonuc.Basarili);
            Assert.Contains(LucaUcretBordrosuParser.OzelKesintiUyarisi, sonuc.Uyarilar);
            Assert.Single(await AylarAsync(db));
        }

        [Fact]
        public async Task Luca_ayi_12_aylik_icmalin_yalniz_o_ayini_degistirir()
        {
            var (s, db) = await HazirAsync();
            await using (var icmal = File.OpenRead(IcmalDosya))
                Assert.True((await s.IcmalYukleAsync(FirmaId, Yil, icmal, "icmal.xlsx")).Basarili);
            var once = await AylarAsync(db);

            await using (var aralik = File.OpenRead(LucaDosya))
                Assert.True((await s.IcmalYukleAsync(FirmaId, Yil, aralik, "aralik.xls")).Basarili);

            var sonra = await AylarAsync(db);
            Assert.Equal(12, sonra.Count);
            Assert.Equal(762_224.90m, sonra[11].Brut);
            Assert.Equal("aralik.xls", sonra[11].DosyaAdi);
            for (var i = 0; i < 11; i++)
            {
                Assert.Equal(once[i].Brut, sonra[i].Brut);
                Assert.Equal("icmal.xlsx", sonra[i].DosyaAdi);
            }
        }

        [Fact]
        public async Task Cok_dosya_birinin_hatasi_digerini_engellemez()
        {
            var (s, db) = await HazirAsync();
            await using var kasim = Kasim();
            await using var bozuk = new MemoryStream([1, 2, 3, 4]);

            var sonuc = await s.IcmalYukleAsync(FirmaId, Yil,
            [
                new BordroIcmalDosyasi("kasim.xls", kasim),
                new BordroIcmalDosyasi("bozuk.xlsx", bozuk),
                new BordroIcmalDosyasi("notlar.txt", new MemoryStream()),
            ]);

            Assert.True(sonuc.Basarili);
            Assert.Equal(3, sonuc.Dosyalar.Count);
            Assert.True(sonuc.Dosyalar[0].Kaydedildi);
            Assert.Equal([11], sonuc.Dosyalar[0].Aylar);
            Assert.False(sonuc.Dosyalar[1].Kaydedildi);
            Assert.NotEmpty(sonuc.Dosyalar[1].Hatalar);
            Assert.False(sonuc.Dosyalar[2].Kaydedildi);
            Assert.Equal([BordroMutabakatService.UzantiHatasi], sonuc.Dosyalar[2].Hatalar);
            // Çok dosyada üst düzey hatalar dosya adı önekli.
            Assert.Contains(sonuc.Hatalar, h => h.StartsWith("bozuk.xlsx: "));
            Assert.Equal([11], (await AylarAsync(db)).Select(a => a.Ay));
        }

        // ------------------------------------------------------------------ bordro yok

        private static async Task CariMizanEkleAsync(string db)
        {
            await using var c = Context(db);
            foreach (var (kod, bakiye) in new[] { ("770", 917_723.45m), ("335", -465_754.99m), ("360", -189_229.54m), ("361", -262_738.92m) })
                c.FirmaKontrolMizanSatirlari.Add(new FirmaKontrolMizanSatir
                {
                    FirmaId = FirmaId, Donem = BordroMutabakatService.CariDonem, Yil = Yil, Kod = kod, Bakiye = bakiye,
                    UploadedAt = new DateTime(2027, 1, 20, 9, 0, 0, DateTimeKind.Utc),
                });
            await c.SaveChangesAsync();
        }

        [Fact]
        public async Task Bordro_yok_aylari_eksik_sayilmaz()
        {
            var (s, db) = await HazirAsync();
            await CariMizanEkleAsync(db);
            await using (var aralik = File.OpenRead(LucaDosya))
                await s.IcmalYukleAsync(FirmaId, Yil, aralik, "aralik.xls");

            // Önce: Ocak–Kasım eksik → yalnız kümülatif gider bekler.
            var once = await s.MutabakatHesaplaAsync(FirmaId, Yil, null, false);
            Assert.Empty(once.Hatalar);
            Assert.Contains(once.Uyarilar, u => u.Contains("eksik ay"));
            Assert.Equal(MutabakatHesapGrubu.PersonelGideri, Assert.Single(once.Satirlar, x => x.EksikAyVar).HesapGrubu);
            Assert.All(once.Satirlar.Where(x => !x.EksikAyVar), x => Assert.True(x.Tutuyor, x.Aciklama));

            BordroIcmalDto icmal = null!;
            for (var ay = 1; ay <= 11; ay++)
                icmal = await s.IcmalAyBordroYokAsync(FirmaId, Yil, ay);

            Assert.Equal(12, icmal.Aylar.Count);
            Assert.All(icmal.Aylar.Where(a => a.Ay < 12), a =>
            {
                Assert.True(a.BordroYok);
                Assert.Equal(0, a.PersonelSayisi);
                Assert.Equal(0m, a.Brut + a.Net + a.SgkIsveren + a.OdenecekGv);
                Assert.Equal(BordroMutabakatService.BordroYokDosyaAdi, a.DosyaAdi);
            });
            Assert.False(icmal.Aylar.Single(a => a.Ay == 12).BordroYok);
            Assert.Equal("aralik.xls", icmal.DosyaAdi); // "bordro yok" dosya sayılmaz

            var sonra = await s.MutabakatHesaplaAsync(FirmaId, Yil, null, false);
            Assert.Empty(sonra.Hatalar);
            Assert.DoesNotContain(sonra.Uyarilar, u => u.Contains("eksik ay"));
            Assert.DoesNotContain(sonra.Satirlar, x => x.EksikAyVar);
            Assert.Equal(12, sonra.KarsilastirmaAyi);
            Assert.All(sonra.Satirlar, x => Assert.True(x.Tutuyor, x.Aciklama));
            Assert.Equal(917_723.45m, sonra.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.PersonelGideri).Beklenen);
        }

        [Fact]
        public async Task Bordro_yok_ayinin_uzerine_luca_yuklenince_gercek_degerler_gelir()
        {
            var (s, db) = await HazirAsync();
            await s.IcmalAyBordroYokAsync(FirmaId, Yil, 12);

            await using (var aralik = File.OpenRead(LucaDosya))
            {
                var sonuc = await s.IcmalYukleAsync(FirmaId, Yil, aralik, "aralik.xls");
                var a = Assert.Single(sonuc.Icmal!.Aylar);
                Assert.False(a.BordroYok);
                Assert.Equal(762_224.90m, a.Brut);
                Assert.Equal(4, a.PersonelSayisi);
            }

            var kayit = Assert.Single(await AylarAsync(db));
            Assert.Equal("aralik.xls", kayit.DosyaAdi);
            Assert.Equal(465_754.99m, kayit.Net);
        }

        [Fact]
        public async Task Dolu_ay_bordro_yok_isaretlenince_ustune_yazilir()
        {
            var (s, db) = await HazirAsync();
            await using (var aralik = File.OpenRead(LucaDosya))
                await s.IcmalYukleAsync(FirmaId, Yil, aralik, "aralik.xls");

            var icmal = await s.IcmalAyBordroYokAsync(FirmaId, Yil, 12);

            Assert.True(Assert.Single(icmal.Aylar).BordroYok);
            Assert.Equal(0m, Assert.Single(await AylarAsync(db)).Brut);
        }

        [Fact]
        public async Task Bordro_yok_olmayan_firmada_KeyNotFound()
        {
            var (s, _) = await HazirAsync();
            await Assert.ThrowsAsync<KeyNotFoundException>(() => s.IcmalAyBordroYokAsync(999, Yil, 1));
        }

        [Fact]
        public async Task Tek_ay_silinir_digerleri_kalir()
        {
            var (s, db) = await HazirAsync();
            await using (var kasim = Kasim())
                await s.IcmalYukleAsync(FirmaId, Yil, kasim, "kasim.xls");
            await using (var aralik = File.OpenRead(LucaDosya))
                await s.IcmalYukleAsync(FirmaId, Yil, aralik, "aralik.xls");

            await s.IcmalAySilAsync(FirmaId, Yil, 11);
            await s.IcmalAySilAsync(FirmaId, Yil, 5); // olmayan ay: sessiz

            Assert.Equal([12], (await AylarAsync(db)).Select(a => a.Ay));
        }
    }
}
