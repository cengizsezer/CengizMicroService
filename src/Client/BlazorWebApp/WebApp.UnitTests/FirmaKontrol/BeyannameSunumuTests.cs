using WebApp.Application.Services.FirmaKontrol;
using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.UnitTests.FirmaKontrol
{
    public class BeyannameSunumuTests
    {
        private static BeyannameSatiriDto Satir(int sira, BeyannameDurumu d, bool onerilen = true, string? damga = null, int ay = 10) => new()
        {
            Sira = sira, Durum = d, Onerilen = onerilen, FirmaId = 1, Yil = 2026, Ay = ay, Mevcut = damga is null ? null : new() { Damga = damga }
        };

        private static List<BeyannameSecimiDto> Secimler(int n) => Enumerable.Range(0, n).Select(i => new BeyannameSecimiDto { Sira = i }).ToList();

        [Fact]
        public void Yalniz_kaydi_olmayan_onerilen_satir_kendiliginden_secilir()
        {
            var secim = Secimler(4);
            BeyannameSunumu.SecimleriYenile([], [Satir(0, BeyannameDurumu.Hazir), Satir(1, BeyannameDurumu.Hazir, onerilen: false),
                Satir(2, BeyannameDurumu.KayitVar, damga: "5"), Satir(3, BeyannameDurumu.FirmaSec)], secim);
            Assert.Equal([true, false, false, false], secim.Select(s => s.Kaydet));
            Assert.All(secim, s => Assert.Null(s.UzerineYazDamgasi));
        }

        [Fact]
        public void Ayni_ay_icin_tek_secim_kalir_uzerine_yazma_gorulen_kayda_baglidir()
        {
            List<BeyannameSatiriDto> satirlar = [Satir(0, BeyannameDurumu.KayitVar, damga: "5"), Satir(1, BeyannameDurumu.KayitVar, damga: "5"), Satir(2, BeyannameDurumu.Hazir, ay: 11)];
            var secim = Secimler(3);
            secim[2].Kaydet = true;
            BeyannameSunumu.Sec(satirlar[0], true, satirlar, secim);
            BeyannameSunumu.Sec(satirlar[1], true, satirlar, secim);
            Assert.Equal([false, true, true], secim.Select(s => s.Kaydet));
            Assert.Equal([null, "5", null], secim.Select(s => s.UzerineYazDamgasi));

            // Aynı sonuç gelirse karar korunur, kayıt değişmişse onay düşer.
            BeyannameSunumu.SecimleriYenile(satirlar, satirlar, secim);
            Assert.True(secim[1].Kaydet);
            BeyannameSunumu.SecimleriYenile(satirlar, [satirlar[0], Satir(1, BeyannameDurumu.KayitVar, damga: "6"), satirlar[2]], secim);
            Assert.Equal((false, null), (secim[1].Kaydet, secim[1].UzerineYazDamgasi));
        }

        [Fact]
        public void Ikinci_MUHSGK_kendiliginden_secilmez_yerine_gecer_acikca_onaylanir()
        {
            BeyannameSatiriDto Muh(int sira, bool sor) { var s = Satir(sira, BeyannameDurumu.Hazir); (s.Tur, s.YerineGecerGerekli) = (BeyannameTuru.Muhsgk, sor); return s; }
            var kdv = Satir(2, BeyannameDurumu.Hazir);
            kdv.Tur = BeyannameTuru.Kdv1;
            List<BeyannameSatiriDto> satirlar = [Muh(0, true), Muh(1, true), kdv];
            var secim = Secimler(3);
            BeyannameSunumu.SecimleriYenile([], satirlar, secim);
            Assert.Equal([false, false, true], secim.Select(s => s.Kaydet));

            BeyannameSunumu.Sec(satirlar[0], true, satirlar, secim);
            BeyannameSunumu.Sec(satirlar[1], true, satirlar, secim);
            Assert.Equal([(false, false), (true, true), (true, false)], secim.Select(s => (s.Kaydet, s.YerineGecer)));   // aynı ayın KDV1'i seçili kalır
            Assert.Equal(("Bu belge öncekinin yerine geçer", true), (BeyannameSunumu.SecimMetni(satirlar[0]), BeyannameSunumu.EkBeyanSorulur(satirlar[0])));
            Assert.Equal((null, false), (BeyannameSunumu.SecimMetni(kdv), BeyannameSunumu.EkBeyanSorulur(kdv)));

            // Öteki belge "ek beyan" denince soru kalkar, asıl belge yeniden önerilir.
            BeyannameSunumu.SecimleriYenile(satirlar, [Muh(0, false), satirlar[1], kdv], secim);
            Assert.Equal((true, false), (secim[0].Kaydet, secim[0].YerineGecer));
        }

        [Fact]
        public void Dosya_adindaki_TCKN_maskelenir_VKN_kalir()
        {
            Assert.Equal("*********46_Kdv1.pdf", BeyannameSunumu.KimlikMaskele("10000000146_Kdv1.pdf"));
            Assert.Equal("1234567890_Kdv1_202610202610.pdf", BeyannameSunumu.KimlikMaskele("1234567890_Kdv1_202610202610.pdf"));
        }
    }
}
