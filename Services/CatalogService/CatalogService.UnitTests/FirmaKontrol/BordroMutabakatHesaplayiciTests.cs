using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using CatalogService.Api.Features.FirmaKontrol.Domain;
using CatalogService.Api.Features.FirmaKontrol.Dtos;

namespace CatalogService.UnitTests.FirmaKontrol
{
    /// <summary>
    /// Örnek firma, 2026, imalat dışı (5510 2 puan teşvik), 3 personel:
    ///   A asgari ücretli 33.030; B 60.000 (Temmuz'dan 72.000); C 120.000 (Temmuz'dan 140.000).
    /// Kişi bazında: SGK işçi %14, işsizlik işçi %1, SGK işveren %21,75 (MYÖ 12 + GSS 7,5 + KVSK 2,25),
    /// işsizlik işveren %2, teşvik brüt × %2; GV kümülatif 2026 dilimleri − AÜ GV istisnası,
    /// DV brüt × %0,759 − AÜ DV istisnası (250,70). Kuruş yuvarlaması kişi bazında.
    ///
    /// Elle sağlama (Ocak): brüt 33.030+60.000+120.000 = 213.030; SGK işçi 4.624,20+8.400+16.800 = 29.824,20;
    /// SGK işveren 7.184,03+13.050+26.100 = 46.334,03; GV: B 51.000×%15−4.211,33 = 3.438,67,
    /// C 102.000×%15−4.211,33 = 11.088,67 → 14.527,34; DV 204,70+660,10 = 864,80;
    /// net 213.030−29.824,20−2.130,30−14.527,34−864,80 = 165.683,36.
    /// </summary>
    public class BordroMutabakatHesaplayiciTests
    {
        // Ay, Personel, Brüt, SgkIşçi, İşsizlikİşçi, Sgkİşveren(teşvik öncesi), İşsizlikİşveren, Teşvik, GV, DV, Net
        private static readonly IReadOnlyList<BordroIcmalAySatiri> Icmal2026 =
        [
            new(1, 3, 213030.00m, 29824.20m, 2130.30m, 46334.03m, 4260.60m, 4260.60m, 14527.34m, 864.80m, 165683.36m),
            new(2, 3, 213030.00m, 29824.20m, 2130.30m, 46334.03m, 4260.60m, 4260.60m, 15227.34m, 864.80m, 164983.36m),
            new(3, 3, 213030.00m, 29824.20m, 2130.30m, 46334.03m, 4260.60m, 4260.60m, 19627.34m, 864.80m, 160583.36m),
            new(4, 3, 213030.00m, 29824.20m, 2130.30m, 46334.03m, 4260.60m, 4260.60m, 20887.34m, 864.80m, 159323.36m),
            new(5, 3, 213030.00m, 29824.20m, 2130.30m, 46334.03m, 4260.60m, 4260.60m, 29317.34m, 864.80m, 150893.36m),
            new(6, 3, 213030.00m, 29824.20m, 2130.30m, 46334.03m, 4260.60m, 4260.60m, 29317.34m, 864.80m, 150893.36m),
            new(7, 3, 245030.00m, 34304.20m, 2450.30m, 53294.03m, 4900.60m, 4900.60m, 35294.50m, 1107.68m, 171873.32m),
            new(8, 3, 245030.00m, 34304.20m, 2450.30m, 53294.03m, 4900.60m, 4900.60m, 35127.80m, 1107.68m, 172040.02m),
            new(9, 3, 245030.00m, 34304.20m, 2450.30m, 53294.03m, 4900.60m, 4900.60m, 37423.80m, 1107.68m, 169744.02m),
            new(10, 3, 245030.00m, 34304.20m, 2450.30m, 53294.03m, 4900.60m, 4900.60m, 37423.80m, 1107.68m, 169744.02m),
            new(11, 3, 245030.00m, 34304.20m, 2450.30m, 53294.03m, 4900.60m, 4900.60m, 37423.80m, 1107.68m, 169744.02m),
            new(12, 3, 245030.00m, 34304.20m, 2450.30m, 53294.03m, 4900.60m, 4900.60m, 37423.80m, 1107.68m, 169744.02m),
        ];

        // ---- Elle hesaplanmış beklenenler ----
        // Ocak–Aralık: brüt 6×213.030 + 6×245.030 = 2.748.360,00
        //              SGK işveren 6×46.334,03 + 6×53.294,03 = 597.768,36
        //              işsizlik işveren = teşvik = 6×4.260,60 + 6×4.900,60 = 54.967,20
        private const decimal BrutYil = 2748360.00m;
        private const decimal SgkIsverenYil = 597768.36m;
        private const decimal TesvikYil = 54967.20m;           // = işsizlik işveren yıllık
        private const decimal GiderYil = 3346128.36m;          // 2.748.360 + 597.768,36 + 54.967,20 − 54.967,20
        private const decimal GiderYilTesviksiz = 3401095.56m; // teşvik düşülmeden

        // Ocak–Eylül: brüt 6×213.030 + 3×245.030 = 2.013.270,00
        //             SGK işveren 278.004,18 + 159.882,09 = 437.886,27; işsizlik işveren = teşvik
        private const decimal BrutEylul = 2013270.00m;
        private const decimal SgkIsverenEylul = 437886.27m;
        private const decimal GiderEylul = 2451156.27m;

        // Aralık ve Eylül tahakkuku (Temmuz'dan sonra aylar aynı):
        private const decimal Net335 = 169744.02m;
        private const decimal Gv = 37423.80m;
        private const decimal Dv = 1107.68m;
        private const decimal Vergi360 = 38531.48m;            // 37.423,80 + 1.107,68
        private const decimal Sgk361 = 90048.53m;              // 34.304,20 + 2.450,30 + 53.294,03 − 4.900,60 + 4.900,60

        private static readonly BordroHesapEslemesi Esleme = new()
        {
            // Farklı ayırıcılar bilerek: ağaçta "770 01" / "360 02" olarak duruyor.
            GiderHesaplari = ["770.01", "770-02"],
            GvHesaplari = ["360.01"],
            DvHesaplari = ["360 02"],
        };

        /// <summary>
        /// Mizanı gerçek okuyucudan geçirerek kurar. Alacak karakterli hesaplar negatif
        /// (borç − alacak) yazılır.
        /// </summary>
        private static Func<string, decimal?> Mizan(
            decimal ucret, decimal sgkPayi, decimal net335, decimal gv, decimal dv, decimal sgk361, decimal? tesvik602 = null)
        {
            var satirlar = new List<FirmaKontrolMizanSatir>
            {
                new() { Kod = "770", Bakiye = ucret + sgkPayi },
                new() { Kod = "335", Bakiye = -net335 },
                new() { Kod = "360", Bakiye = -(gv + dv) },
                new() { Kod = "361", Bakiye = -sgk361 },
            };
            if (tesvik602 is { } t) satirlar.Add(new() { Kod = "602", Bakiye = -t });

            var dugumler = new List<MizanHamDugumDto>
            {
                new() { Kod = "770 01", Bakiye = ucret },
                new() { Kod = "770 02", Bakiye = sgkPayi },
                new() { Kod = "360 01", Bakiye = -gv },
                new() { Kod = "360 02", Bakiye = -dv },
            };
            return MizanBakiyeOkuyucu.Olustur(satirlar, dugumler);
        }

        private static MutabakatSatiri Grup(BordroMutabakatSonucu s, MutabakatHesapGrubu g) =>
            s.Satirlar.Single(x => x.HesapGrubu == g);

        // (a)
        [Fact]
        public void Her_sey_tutuyor_aralik()
        {
            // 770 02 = SGK işveren + işsizlik işveren − teşvik
            var mizan = Mizan(BrutYil, SgkIsverenYil + TesvikYil - TesvikYil, Net335, Gv, Dv, Sgk361);

            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, maasAyIcindeOdendi: false, mizan);

            Assert.True(s.Gecerli);
            Assert.Empty(s.Uyarilar);
            Assert.Equal(
                new[] { MutabakatHesapGrubu.PersonelGideri, MutabakatHesapGrubu.PersoneleBorclar335,
                        MutabakatHesapGrubu.OdenecekVergiler360, MutabakatHesapGrubu.OdenecekSgk361 },
                s.Satirlar.Select(x => x.HesapGrubu));
            Assert.All(s.Satirlar, x => { Assert.True(x.Tutuyor); Assert.Equal(0m, x.Fark); });

            Assert.Equal(GiderYil, Grup(s, MutabakatHesapGrubu.PersonelGideri).Beklenen);
            Assert.Equal(Net335, Grup(s, MutabakatHesapGrubu.PersoneleBorclar335).Beklenen);
            Assert.Equal(Vergi360, Grup(s, MutabakatHesapGrubu.OdenecekVergiler360).Beklenen);
            Assert.Equal(Sgk361, Grup(s, MutabakatHesapGrubu.OdenecekSgk361).Beklenen);

            // Alacak hesapları kendi yönünde (pozitif) gösterilir.
            Assert.Equal(Sgk361, Grup(s, MutabakatHesapGrubu.OdenecekSgk361).MizanBakiyesi);
        }

        // (b)
        [Fact]
        public void Sgk361_de_1250_40_fark()
        {
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361 + 1250.40m);

            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            var sgk = Grup(s, MutabakatHesapGrubu.OdenecekSgk361);
            Assert.Equal(Sgk361, sgk.Beklenen);
            Assert.Equal(91298.93m, sgk.MizanBakiyesi);
            Assert.Equal(1250.40m, sgk.Fark);
            Assert.False(sgk.Tutuyor);

            Assert.All(s.Satirlar.Where(x => x.HesapGrubu != MutabakatHesapGrubu.OdenecekSgk361),
                x => Assert.True(x.Tutuyor));
        }

        // (c)
        [Fact]
        public void Tesvik_602_ye_gelir_yaziliyor()
        {
            // Gider teşviksiz: 770 02 = SGK işveren + işsizlik işveren; teşvik 602'de alacak.
            var mizan = Mizan(BrutYil, SgkIsverenYil + TesvikYil, Net335, Gv, Dv, Sgk361, tesvik602: TesvikYil);

            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 12, TesvikKayitSekli.Gelir602, false, mizan);

            Assert.True(s.Gecerli);
            Assert.Equal(GiderYilTesviksiz, Grup(s, MutabakatHesapGrubu.PersonelGideri).Beklenen);

            var t602 = Grup(s, MutabakatHesapGrubu.TesvikGeliri602);
            Assert.Equal(TesvikYil, t602.Beklenen);
            Assert.Equal(TesvikYil, t602.MizanBakiyesi);

            // 361 teşvik düşülmüş tahakkukla karşılaştırılmaya devam eder.
            Assert.Equal(Sgk361, Grup(s, MutabakatHesapGrubu.OdenecekSgk361).Beklenen);
            Assert.All(s.Satirlar, x => Assert.True(x.Tutuyor));
        }

        [Fact]
        public void Gelir602_degilken_602_satiri_yok()
        {
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, false, mizan);
            Assert.DoesNotContain(s.Satirlar, x => x.HesapGrubu == MutabakatHesapGrubu.TesvikGeliri602);
        }

        // (d)
        [Fact]
        public void Maas_ay_icinde_odendi_335_sifir_beklenir()
        {
            var mizan = Mizan(BrutYil, SgkIsverenYil, net335: 0m, Gv, Dv, Sgk361);

            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, maasAyIcindeOdendi: true, mizan);

            var n = Grup(s, MutabakatHesapGrubu.PersoneleBorclar335);
            Assert.Equal(0m, n.Beklenen);
            Assert.Equal(0m, n.MizanBakiyesi);
            Assert.True(n.Tutuyor);
        }

        [Fact]
        public void Maas_odendi_denmisken_335_de_bakiye_varsa_tutmaz()
        {
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, true, mizan);

            var n = Grup(s, MutabakatHesapGrubu.PersoneleBorclar335);
            Assert.Equal(Net335, n.Fark);
            Assert.False(n.Tutuyor);
        }

        // (e)
        [Fact]
        public void Karsilastirma_ayi_eylul_gecici_donem()
        {
            var mizan = Mizan(BrutEylul, SgkIsverenEylul, Net335, Gv, Dv, Sgk361);

            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 9, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            Assert.True(s.Gecerli);
            Assert.Equal(9, s.KarsilastirmaAyi);
            Assert.Equal(GiderEylul, Grup(s, MutabakatHesapGrubu.PersonelGideri).Beklenen);
            Assert.Contains("Ocak–Eylül", Grup(s, MutabakatHesapGrubu.PersonelGideri).Aciklama);
            Assert.Equal(Net335, Grup(s, MutabakatHesapGrubu.PersoneleBorclar335).Beklenen);
            Assert.Equal(Vergi360, Grup(s, MutabakatHesapGrubu.OdenecekVergiler360).Beklenen);
            Assert.Equal(Sgk361, Grup(s, MutabakatHesapGrubu.OdenecekSgk361).Beklenen);
            Assert.All(s.Satirlar, x => Assert.True(x.Tutuyor));
        }

        [Fact]
        public void Tahakkuk_secilen_ayin_degeri_ocak()
        {
            // Ocak: kümülatif = ilk ay; 360 = 14.527,34 + 864,80; 361 = 29.824,20 + 2.130,30 + 46.334,03 − 4.260,60 + 4.260,60
            var mizan = Mizan(213030.00m, 46334.03m, 165683.36m, 14527.34m, 864.80m, 78288.53m);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 1, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            Assert.Equal(259364.03m, Grup(s, MutabakatHesapGrubu.PersonelGideri).Beklenen);
            Assert.Equal(15392.14m, Grup(s, MutabakatHesapGrubu.OdenecekVergiler360).Beklenen);
            Assert.Equal(78288.53m, Grup(s, MutabakatHesapGrubu.OdenecekSgk361).Beklenen);
            Assert.All(s.Satirlar, x => Assert.True(x.Tutuyor));
        }

        // ---- 4. personel: seçilen ayın tahakkuku gerçekten kullanılıyor mu ----
        //
        // D: tüm yıl 180.000 brüt, 2026, imalat dışı 2 puan.
        //   SGK matrahı 180.000 < tavan 297.270 (33.030 × 9) → tavana takılmaz.
        //   SGK işçi 25.200, işsizlik işçi 1.800 → aylık GV matrahı 153.000.
        //   SGK işveren 180.000 × %21,75 = 39.150; işsizlik işveren = teşvik = 3.600.
        //   DV 180.000 × %0,759 = 1.366,20 − AÜ DV istisnası 250,70 = 1.115,50.
        //   AÜ GV istisnası Ağustos'tan itibaren 5.615,10 (AÜ kümülatif matrahı Temmuz sonu
        //   7 × 28.075,50 = 196.528,50 > 190.000 → 28.075,50 × %20).
        //
        //   Eylül: önceki kümülatif 8 × 153.000 = 1.224.000, Eylül sonu 1.377.000 → tamamı %27:
        //          153.000 × %27 = 41.310 − 5.615,10 = 35.694,90
        //   Ekim:  1.377.000 → 1.530.000, 1.500.000 sınırı EKİM'de aşılır:
        //          123.000 × %27 + 30.000 × %35 = 33.210 + 10.500 = 43.710 − 5.615,10 = 38.094,90
        //   Aralık: önceki kümülatif 11 × 153.000 = 1.683.000 > 1.500.000 → tamamı %35:
        //          153.000 × %35 = 53.550 − 5.615,10 = 47.934,90
        //
        //   Firma 360 (GV + DV):
        //     Eylül  = 37.423,80 + 1.107,68 (A,B,C) + 35.694,90 + 1.115,50 (D) = 75.341,88
        //     Aralık = 37.423,80 + 1.107,68 (A,B,C) + 47.934,90 + 1.115,50 (D) = 87.581,88
        private static readonly decimal[] GvD =
        [
            18738.67m, 24538.67m, 30518.67m, 37098.67m, 37098.67m, 37098.67m,
            36772.25m, 35694.90m, 35694.90m, 38094.90m, 47934.90m, 47934.90m,
        ];

        private static readonly IReadOnlyList<BordroIcmalAySatiri> Icmal2026DortKisi = Icmal2026
            .Select(a => a with
            {
                PersonelSayisi = a.PersonelSayisi + 1,
                Brut = a.Brut + 180000.00m,
                SgkIsci = a.SgkIsci + 25200.00m,
                IssizlikIsci = a.IssizlikIsci + 1800.00m,
                SgkIsveren = a.SgkIsveren + 39150.00m,
                IssizlikIsveren = a.IssizlikIsveren + 3600.00m,
                TesvikIndirimi = a.TesvikIndirimi + 3600.00m,
                OdenecekGv = a.OdenecekGv + GvD[a.Ay - 1],
                OdenecekDv = a.OdenecekDv + 1115.50m,
                Net = a.Net + (180000.00m - 25200.00m - 1800.00m - GvD[a.Ay - 1] - 1115.50m),
            })
            .ToList();

        [Fact]
        public void Vergi360_secilen_ayin_tahakkukundan_alinir_eylul_ve_aralik_farkli()
        {
            var mizanYok = MizanBakiyeOkuyucu.Olustur([], []);

            var eylul = Grup(BordroMutabakatHesaplayici.Hesapla(
                Icmal2026DortKisi, Esleme, 9, TesvikKayitSekli.GiderdenDusulur, false, mizanYok),
                MutabakatHesapGrubu.OdenecekVergiler360).Beklenen;
            var aralik = Grup(BordroMutabakatHesaplayici.Hesapla(
                Icmal2026DortKisi, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, false, mizanYok),
                MutabakatHesapGrubu.OdenecekVergiler360).Beklenen;

            Assert.Equal(75341.88m, eylul);
            Assert.Equal(87581.88m, aralik);
            Assert.NotEqual(eylul, aralik);
        }

        // (f)
        [Fact]
        public void Mart_eksikse_yalniz_gider_bekler_335_360_361_hesaplanir()
        {
            var eksik = Icmal2026.Where(a => a.Ay != 3).ToList();
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361);

            var s = BordroMutabakatHesaplayici.Hesapla(
                eksik, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            Assert.True(s.Gecerli);
            Assert.Contains("eksik ay var: Mart.", Assert.Single(s.Uyarilar));
            GiderBekliyor(s, "Mart");
            Assert.All(s.Satirlar.Where(x => x.HesapGrubu != MutabakatHesapGrubu.PersonelGideri),
                x => { Assert.True(x.Tutuyor); Assert.False(x.EksikAyVar); });
        }

        private static void GiderBekliyor(BordroMutabakatSonucu s, string eksikAy)
        {
            var g = Grup(s, MutabakatHesapGrubu.PersonelGideri);
            Assert.True(g.EksikAyVar);
            Assert.Null(g.Fark);
            Assert.False(g.Tutuyor);
            Assert.Equal(BrutYil + SgkIsverenYil, g.MizanBakiyesi); // bilgi olarak durur
            Assert.Contains(eksikAy, g.Aciklama);
        }

        [Fact]
        public void Yalniz_kasim_yuklu_gider_ve_602_bekler_digerleri_kasimdan_hesaplanir()
        {
            var kasim = Icmal2026.Where(a => a.Ay == 11).ToList();
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361 + 100m, tesvik602: TesvikYil);

            var s = BordroMutabakatHesaplayici.Hesapla(kasim, Esleme, 11, TesvikKayitSekli.Gelir602, false, mizan);

            Assert.True(s.Gecerli);
            Assert.Equal(5, s.Satirlar.Count);
            GiderBekliyor(s, "Ocak");
            var t = Grup(s, MutabakatHesapGrubu.TesvikGeliri602);
            Assert.True(t.EksikAyVar);
            Assert.Null(t.Fark);
            Assert.Contains("602", Assert.Single(s.Uyarilar));

            Assert.Equal(Net335, Grup(s, MutabakatHesapGrubu.PersoneleBorclar335).Beklenen);
            Assert.True(Grup(s, MutabakatHesapGrubu.OdenecekVergiler360).Tutuyor);
            Assert.Equal(100m, Grup(s, MutabakatHesapGrubu.OdenecekSgk361).Fark); // fark yine yakalanır
        }

        // ---- Ana hesap ve alt hesabı birlikte ----

        [Fact]
        public void Ana_ve_alt_hesap_birlikteyse_bakiye_bir_kez_sayilir()
        {
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme with { GiderHesaplari = ["770.01", "770"], GvHesaplari = ["360"], DvHesaplari = ["360 02"] },
                12, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            Assert.Equal(GiderYil, Grup(s, MutabakatHesapGrubu.PersonelGideri).MizanBakiyesi);
            Assert.Equal(Vergi360, Grup(s, MutabakatHesapGrubu.OdenecekVergiler360).MizanBakiyesi);
            Assert.All(s.Satirlar, x => Assert.True(x.Tutuyor));
            Assert.Contains(s.Uyarilar, u => u.Contains("770 01") && u.Contains("ayrıca toplanmadı"));
            Assert.Contains(s.Uyarilar, u => u.Contains("360 02") && u.Contains("ayrıca toplanmadı"));
        }

        [Fact]
        public void Ana_hesap_mizanda_yoksa_alt_hesap_sayilir()
        {
            var mizan = MizanBakiyeOkuyucu.Olustur([], [new() { Kod = "361 01", Bakiye = -Sgk361 }]);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme with { SgkHesaplari = ["361", "361.01"] },
                12, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            Assert.True(Grup(s, MutabakatHesapGrubu.OdenecekSgk361).Tutuyor);
            Assert.DoesNotContain(s.Uyarilar, u => u.Contains("ayrıca toplanmadı"));
        }

        [Fact]
        public void Mart_eksik_ama_karsilastirma_subat_ise_yalniz_uyari()
        {
            var eksik = Icmal2026.Where(a => a.Ay != 3).ToList();
            var mizan = Mizan(426060.00m, 92668.06m, 164983.36m, 15227.34m, 864.80m, 78288.53m);

            var s = BordroMutabakatHesaplayici.Hesapla(
                eksik, Esleme, 2, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            Assert.True(s.Gecerli);
            Assert.Contains(s.Uyarilar, u => u.Contains("Mart"));
            Assert.Equal(518728.06m, Grup(s, MutabakatHesapGrubu.PersonelGideri).Beklenen);
            Assert.All(s.Satirlar, x => Assert.True(x.Tutuyor));
        }

        [Fact]
        public void Karsilastirma_ayi_icmalde_yoksa_hata()
        {
            var dokuzAy = Icmal2026.Where(a => a.Ay <= 9).ToList();
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361);

            var s = BordroMutabakatHesaplayici.Hesapla(
                dokuzAy, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            Assert.False(s.Gecerli);
            Assert.Empty(s.Satirlar);
            Assert.Contains(s.Hatalar, h => h.Contains("Aralık") && h.Contains("icmalde yok"));
        }

        [Fact]
        public void Ayni_ay_iki_kez_hata()
        {
            var cift = Icmal2026.Append(Icmal2026[0]).ToList();
            var s = BordroMutabakatHesaplayici.Hesapla(
                cift, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, false, _ => 0m);
            Assert.False(s.Gecerli);
            Assert.Contains(s.Hatalar, h => h.Contains("Ocak"));
        }

        // ---- Tolerans, eksik hesap, varsayılan ay ----

        [Theory]
        [InlineData(0.99, true)]
        [InlineData(-0.99, true)]
        [InlineData(1.00, false)]
        [InlineData(-1.00, false)]
        public void Tolerans_bir_lira(double fark, bool tutuyor)
        {
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361 + (decimal)fark);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, false, mizan);
            Assert.Equal(tutuyor, Grup(s, MutabakatHesapGrubu.OdenecekSgk361).Tutuyor);
        }

        [Fact]
        public void Mizanda_olmayan_hesap_null_ve_tutmaz()
        {
            var mizan = MizanBakiyeOkuyucu.Olustur([], []);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme, 12, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            var sgk = Grup(s, MutabakatHesapGrubu.OdenecekSgk361);
            Assert.Null(sgk.MizanBakiyesi);
            Assert.Null(sgk.Fark);
            Assert.False(sgk.Tutuyor);
            Assert.Contains(s.Uyarilar, u => u.Contains("361") && u.Contains("mizanda yok"));
        }

        [Fact]
        public void Eslemesi_bos_grup_uyari_verir()
        {
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme with { GiderHesaplari = [] }, 12, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            Assert.Null(Grup(s, MutabakatHesapGrubu.PersonelGideri).MizanBakiyesi);
            Assert.Contains(s.Uyarilar, u => u.Contains("eşleme"));
        }

        [Fact]
        public void Gv_ve_dv_ayni_hesapsa_iki_kez_sayilmaz()
        {
            var mizan = Mizan(BrutYil, SgkIsverenYil, Net335, Gv, Dv, Sgk361);
            var s = BordroMutabakatHesaplayici.Hesapla(
                Icmal2026, Esleme with { GvHesaplari = ["360"], DvHesaplari = ["360"] },
                12, TesvikKayitSekli.GiderdenDusulur, false, mizan);

            var v = Grup(s, MutabakatHesapGrubu.OdenecekVergiler360);
            Assert.Equal(Vergi360, v.MizanBakiyesi);
            Assert.True(v.Tutuyor);
        }

        [Fact]
        public void Varsayilan_karsilastirma_ayi_icmaldeki_son_ay()
        {
            Assert.Equal(12, BordroMutabakatHesaplayici.VarsayilanKarsilastirmaAyi(Icmal2026));
            Assert.Equal(9, BordroMutabakatHesaplayici.VarsayilanKarsilastirmaAyi(Icmal2026.Where(a => a.Ay <= 9)));
            Assert.Null(BordroMutabakatHesaplayici.VarsayilanKarsilastirmaAyi([]));
        }
    }
}
