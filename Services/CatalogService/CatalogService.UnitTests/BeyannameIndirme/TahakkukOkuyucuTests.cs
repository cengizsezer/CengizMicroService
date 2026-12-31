using CatalogService.Api.Features.BeyannameIndirme;
using static CatalogService.UnitTests.BeyannameIndirme.TahakkukTestVerisi;

namespace CatalogService.UnitTests.BeyannameIndirme
{
    public class TahakkukOkuyucuTests
    {
        private const string Vkn = "9990000005", Donem = "11/2026-11/2026";

        [Fact]
        public void Fis_kod_kod_okunur()
        {
            var satirlar = Fis(Vkn, "0003", "1.241,60", Donem, Satir("0003", "STPJ", "1.200,00", "26/12/2026"), Satir("1046", "TDMG", "40,10"), Satir("1048", "5035", "1,50"));
            foreach (var f in new[] { TahakkukOkuyucu.Coz(satirlar), TahakkukOkuyucu.Oku(Pdf(satirlar)) })
            {
                Assert.Null(f.Neden);
                Assert.Equal((Vkn, "2026-11", "0003"), (f.Vkn, f.Donem, f.AnaKod));
                Assert.Equal(new[] { ("0003", "STPJ", 1200m), ("1046", "TDMG", 40.10m), ("1048", "5035", 1.50m) }, f.Satirlar.Select(s => (s.Kod, s.Ad, s.Odenecek)));
                Assert.Equal(new DateOnly(2026, 12, 26), f.Satirlar[0].Vade);
            }
        }

        [Fact]
        public void Odenecek_sutunu_alinir_mahsup_ya_da_tahakkuk_degil()
        {
            var f = TahakkukOkuyucu.Coz(Fis(Vkn, "0015", "791,00", Donem, "0015 KDV 0,00 0,00 462.000,24 0,00 28/12/2026", "1048 5035 0,00 791,00 0,00 791,00 28/12/2026"));
            Assert.Equal(new[] { 0m, 791m }, f.Satirlar.Select(s => s.Odenecek));
        }

        [Fact]
        public void Cok_aylik_donemde_son_ay_gecerlidir() =>
            Assert.Equal("2026-12", TahakkukOkuyucu.Coz(Fis(Vkn, "0033", "1,00", "10/2026-12/2026", Satir("0033", "GKV", "1,00"))).Donem);

        [Theory]
        [InlineData("5,00", "0015 KDV 1,00 5,00 0,00 4,00 28/12/2026", "toplamla tutmuyor")]
        [InlineData("4,00", "0015 KDV 1,00 5,00 4,00 28/12/2026", "bulunamadı")]                                       // sütun eksik
        [InlineData("4,00", "0015 KDV 1,00 4,00 0,00 4,00 31/02/2026", "okunamadı")]                                    // olmayan tarih
        public void Guvenilmeyen_tabloda_hicbir_tutar_verilmez(string toplam, string satir, string neden)
        {
            var f = TahakkukOkuyucu.Coz(Fis(Vkn, "0015", toplam, Donem, satir));
            Assert.Contains(neden, f.Neden);
            Assert.Empty(f.Satirlar);
        }

        [Fact]
        public void Kaliba_uymayan_tek_satir_butun_tabloyu_dusurur()
        {
            var iyi = Satir("0003", "STPJ", "10,00");
            foreach (var satirlar in new[] { new[] { iyi, "0095 UCRET 10,00 28/12/2026" }, new[] { "0095 UCRET 10,00 28/12/2026", iyi } })
                Assert.Contains("okunamadı", TahakkukOkuyucu.Coz(Fis(Vkn, "0003", "10,00", Donem, satirlar)).Neden);
        }

        [Fact]
        public void Bozuk_bos_ve_baska_belge_nedenini_soyler()
        {
            Assert.Equal("PDF açılamadı", TahakkukOkuyucu.Oku("%PDF-1.4 uydurma"u8.ToArray()).Neden);
            Assert.Equal("PDF'te okunabilir metin yok", TahakkukOkuyucu.Oku(Pdf(Array.Empty<string>())).Neden);
            Assert.Equal("belge tahakkuk fişi değil", TahakkukOkuyucu.Coz(new[] { "KATMA DEĞER VERGİSİ BEYANNAMESİ" }).Neden);
        }
    }
}
