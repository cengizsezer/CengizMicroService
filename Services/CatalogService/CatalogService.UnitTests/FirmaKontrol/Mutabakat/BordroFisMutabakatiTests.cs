using System.Text.Json;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.UnitTests.FirmaKontrol.Mutabakat
{
    public class BordroFisMutabakatiTests
    {
        internal static BordroHesapEslemesiDto Esleme(params string[] haric) => new()
        {
            GiderHesaplari = ["740.01"], GvHesaplari = ["360.01"], DvHesaplari = ["360.02"], SgkHesaplari = ["361"],
            NetHesaplari = ["335"], TesvikGelirHesaplari = ["602.99"], TesvikKayitSekli = TesvikKayitSekli.Gelir602,
            HaricHesaplar = [.. haric],
        };

        /// <summary><see cref="MuavinTestVerisi.BordroFisi"/> ile birebir tutan bordro ayı; özel kesinti yok.</summary>
        internal static BordroIcmalAyDto Tam(int ay, decimal kat = 1m) => new()
        {
            Ay = ay, PersonelSayisi = 2, Brut = 1000m * kat, SgkIsci = 180m * kat, IssizlikIsci = 10m * kat, SgkIsveren = 110m * kat,
            IssizlikIsveren = 20m * kat, TesvikIndirimi = 20m * kat, OdenecekGv = 100m * kat, OdenecekDv = 10m * kat, Net = 700m * kat, DosyaAdi = "x.xls",
        };

        private static BordroAyDto Ay(BordroAyAyDto s, int ay) => s.Aylar.Single(a => a.Ay == ay);
        private static BordroKalemDto Kalem(BordroAyDto a, MutabakatHesapGrubu g) => a.Kalemler.Single(k => k.HesapGrubu == g);

        [Fact]
        public void Tutan_ay_iki_fisli_ay_fissiz_ay_ve_bordrosuz_ay()
        {
            var d = new MuavinTestVerisi()
                .BordroFisi("31.01", "10")
                .BordroFisi("15.02", "20").BordroFisi("28.02", "21", 2m)
                .BordroFisi("30.04", "40").Defter();
            var s = BordroFisMutabakati.Hesapla(d, [Tam(1), Tam(2, 3m), Tam(3)], Esleme());

            Assert.Equal(12, s.Aylar.Count);
            Assert.Equal(BordroAyDurumu.Tutuyor, Ay(s, 1).Durum);
            Assert.All(Ay(s, 1).Kalemler, k => Assert.Equal(0m, k.Fark));
            Assert.Equal(1130m, Ay(s, 1).Maliyet);
            Assert.Equal((BordroAyDurumu.Tutuyor, 2), (Ay(s, 2).Durum, Ay(s, 2).Fisler.Count));
            Assert.Equal(BordroAyDurumu.FisYok, Ay(s, 3).Durum);
            Assert.Equal(BordroAyDurumu.BordroYok, Ay(s, 4).Durum);
            Assert.Equal(BordroAyDurumu.KayitYok, Ay(s, 5).Durum);
        }

        [Fact]
        public void Odeme_ve_acilis_ayin_net_tutarina_karismaz()
        {
            var d = new MuavinTestVerisi()
                .Fis("01.01", "1", "AÇILIŞ", ("500.01", 999m, 0m), ("335.01", 0m, 999m))
                .Fis("05.01", "2", "Maaş ödemesi", ("335.01", 999m, 0m), ("102.01", 0m, 999m))
                .BordroFisi("31.01", "10").Defter();
            Assert.Equal(700m, Kalem(Ay(BordroFisMutabakati.Hesapla(d, [Tam(1)], Esleme()), 1), MutabakatHesapGrubu.PersoneleBorclar335).Fis);
        }

        [Fact]
        public void Fark_fis_eksi_bordro_ve_bir_lira_toleransli()
        {
            var bir = Tam(1); bir.Net += 0.99m;
            var iki = Tam(2); iki.Net += 1.00m;
            var s = BordroFisMutabakati.Hesapla(new MuavinTestVerisi().BordroFisi("31.01", "1").BordroFisi("28.02", "2").Defter(), [bir, iki], Esleme());
            Assert.Equal(BordroAyDurumu.Tutuyor, Ay(s, 1).Durum);
            Assert.Equal((BordroAyDurumu.Fark, -1.00m), (Ay(s, 2).Durum, Kalem(Ay(s, 2), MutabakatHesapGrubu.PersoneleBorclar335).Fark));
        }

        [Fact]
        public void Haric_hesap_335ten_duser_girilmemisse_onerilir()
        {
            var d = new MuavinTestVerisi().Fis("31.01", "1", "Bordro",
                ("740.01", 1130m, 0m), ("335.01", 0m, 650m), ("335.02", 0m, 50m), ("360.01", 0m, 100m), ("360.02", 0m, 10m),
                ("361.01", 20m, 320m), ("602.99", 0m, 20m)).Defter();
            var icmal = Tam(1); icmal.Net = 650m;   // özel kesinti 50

            var haricsiz = BordroFisMutabakati.Hesapla(d, [icmal], Esleme());
            Assert.Equal(50m, Kalem(Ay(haricsiz, 1), MutabakatHesapGrubu.PersoneleBorclar335).Fark);
            Assert.Contains("335.02", haricsiz.Oneri);

            var haricli = BordroFisMutabakati.Hesapla(d, [icmal], Esleme("335.02"));
            Assert.Equal(BordroAyDurumu.Tutuyor, Ay(haricli, 1).Durum);
            Assert.Null(haricli.Oneri);
        }

        [Fact]
        public void Yil_sonu_virmani_ve_kardes_hesabi_ayri_listeler_yansitmayi_listelemez()
        {
            var v = new MuavinTestVerisi();
            for (var ay = 1; ay <= 12; ay++) v.BordroFisi($"{DateTime.DaysInMonth(2026, ay)}.{ay}", $"B{ay}");
            var d = v.Fis("30.06", "V", "Virman", ("740.01.001", 40m, 0m), ("770.01.001", 0m, 40m))
                .Fis("10.07", "S", "Poliçe", ("740.01.012", 5m, 0m), ("102.01", 0m, 5m))
                .Fis("31.12", "Y", "Yansıtma", ("741.01", 13560m, 0m), ("740.01", 0m, 13560m)).Defter();
            var e = Esleme();
            e.GiderHesaplari = ["740.01.001", "740.01.002"];
            var s = BordroFisMutabakati.Hesapla(d, [], e).YilSonu;
            // Bordro fişleri 740.01'e yazılıyor, bu eşlemede bordro fişi yok; virman bordro dışı harekettir.
            Assert.Equal("V", Assert.Single(s.BordroDisiHareketler).FisNo);
            Assert.Equal("740 01 012", Assert.Single(s.BordroDisiHesaplar).Kod);

            var tam = BordroFisMutabakati.Hesapla(d, Enumerable.Range(1, 12).Select(a => Tam(a)).ToList(), Esleme()).YilSonu;
            Assert.Equal((13560m, 13560m, true), (tam.Toplamlar[0].Bordro, tam.Toplamlar[0].Fis, tam.Toplamlar[0].Tutuyor));
            Assert.Equal(240m, tam.Toplamlar[1].Fis);
            Assert.DoesNotContain(tam.BordroDisiHareketler, h => h.FisNo == "Y");
            Assert.Equal(12 * 700m, tam.Bakiyeler[0].Fis);
            Assert.Equal(new DateTime(2026, 12, 31), tam.BakiyeTarihi);
        }

        [Fact]
        public void Bordrosu_eksik_ay_varken_yil_toplami_karsilastirilmaz()
        {
            var d = new MuavinTestVerisi().BordroFisi("31.01", "1").BordroFisi("28.02", "2").Defter();
            var s = BordroFisMutabakati.Hesapla(d, [Tam(1)], Esleme()).YilSonu;
            Assert.Equal([2], s.EksikBordroAylari);
            Assert.All(s.Toplamlar, t => Assert.Equal((null, false), (t.Fark, t.Tutuyor)));
        }

        [Fact]
        public void Yil_sonu_SGK_odenme_durumu()
        {
            var d = new MuavinTestVerisi()
                .BordroFisi("31.01", "1")
                .Fis("20.02", "2", "SGK ödemesi", ("361.01", 270m, 0m), ("361.02", 30m, 0m), ("102.01", 0m, 300m))
                .BordroFisi("28.02", "3").BordroFisi("31.03", "4").BordroFisi("31.12", "5").Defter();
            var s = BordroFisMutabakati.Hesapla(d, [], Esleme()).YilSonu;
            Assert.Equal(("Ödendi", 300m, 300m), (s.SgkOdemeleri[0].Durum, s.SgkOdemeleri[0].Tahakkuk, s.SgkOdemeleri[0].Odenen));
            Assert.Equal(("Açık tutar", 300m), (s.SgkOdemeleri[1].Durum, s.SgkOdemeleri[1].Acik));
            Assert.Equal("Ocak'ta ödenecek", s.SgkOdemeleri[11].Durum);
            Assert.Equal("Aralık primi Ocak içinde ödenmezse gider yazılamaz.", s.SgkNotu);
        }

        // ── Servis ──

        private static CatalogContext Ctx(string ad) =>
            new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(ad).Options, new FixedTenantAccessor("201"));

        [Fact]
        public async Task Eski_kayitli_esleme_bozulmaz_yeni_alanlar_bos_okunur_ve_bilmeyen_istemci_silmez()
        {
            var ad = $"esleme-{Guid.NewGuid():N}";
            await using (var db = Ctx(ad))
            {
                db.Firmalar.Add(new Firma { Id = 1, Unvan = "Örnek" });
                db.BordroHesapEslemeleri.Add(new BordroHesapEslemesiKaydi
                {
                    FirmaId = 1, TesvikKayitSekli = TesvikKayitSekli.Gelir602,
                    EslemeJson = """{"giderHesaplari":["770 01"],"gvHesaplari":["360 01"],"dvHesaplari":[],"sgkHesaplari":["361"],"netHesaplari":["335"],"tesvikGelirHesaplari":["602"]}""",
                });
                await db.SaveChangesAsync();
            }

            var eski = await new BordroMutabakatService(Ctx(ad)).EslemeGetirAsync(1);
            Assert.Equal(["770 01"], eski.GiderHesaplari);
            Assert.Empty(eski.HaricHesaplar!);
            Assert.False(eski.VarsayilanMi);

            eski.HaricHesaplar = ["335.01.001"];
            await new BordroMutabakatService(Ctx(ad)).EslemeKaydetAsync(1, eski);
            eski.HaricHesaplar = null;   // alanı bilmeyen istemci
            var son = await new BordroMutabakatService(Ctx(ad)).EslemeKaydetAsync(1, eski);
            Assert.Equal(["335 01 001"], son.HaricHesaplar!);
        }

        [Fact]
        public async Task Muavin_yokken_muavinli_gorunum_bos_doner_mizan_karsilastirmasi_haric_hesaptan_etkilenmez()
        {
            var ad = $"muavinsiz-{Guid.NewGuid():N}";
            await using (var db = Ctx(ad))
            {
                db.Firmalar.Add(new Firma { Id = 1, Unvan = "Örnek" });
                db.BordroIcmalAylari.Add(new BordroIcmalAy { FirmaId = 1, Yil = 2026, Ay = 1, Net = 700m, DosyaAdi = "x.xls" });
                db.FirmaKontrolMizanSatirlari.Add(new Api.Features.FirmaKontrol.Domain.FirmaKontrolMizanSatir
                    { FirmaId = 1, Yil = 2026, Donem = 1, Kod = "335", Ad = "Personele borçlar", Bakiye = -700m });
                await db.SaveChangesAsync();
            }
            var bordro = new BordroMutabakatService(Ctx(ad));
            var e = await bordro.EslemeGetirAsync(1);
            e.HaricHesaplar = ["335"];
            await bordro.EslemeKaydetAsync(1, e);

            Assert.Null((await new BordroFisMutabakatService(new LucaMuaviniService(Ctx(ad)), bordro).HesaplaAsync(1, 2026)).Muavin);
            var mizan = await bordro.MutabakatHesaplaAsync(1, 2026, null, false);
            Assert.True(mizan.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.PersoneleBorclar335).Tutuyor);
        }
    }
}
