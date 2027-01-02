using WebApp.Pages.Hesaplamalar.Bordro.Model;
using WebApp.Pages.Hesaplamalar.Bordro.Services;
using static WebApp.Pages.Hesaplamalar.Bordro.Model.BordroParametreBirimi;

namespace WebApp.UnitTests.Hesaplamalar
{
    public class TurkceSayiTests
    {
        [Theory]
        [InlineData("42.966,00", Tutar, 42966)]
        [InlineData("42966", Tutar, 42966)]
        [InlineData("42.966", Tutar, 42966)]
        [InlineData(" 5.300.000,50 TL", Tutar, 5300000.5)]
        [InlineData("₺116,67", Tutar, 116.67)]
        [InlineData("0", Tutar, 0)]
        [InlineData("%14", Oran, 14)]
        [InlineData("% 0,759", Oran, 0.759)]
        [InlineData("2,25", Oran, 2.25)]
        [InlineData("22,5%", Oran, 22.5)]
        [InlineData("9", Kat, 9)]
        public void Okunur(string metin, BordroParametreBirimi birim, double beklenen) =>
            Assert.Equal(((decimal?)beklenen, null), TurkceSayi.Oku(metin, birim));

        [Theory]
        [InlineData("42966.00", Tutar)]
        [InlineData("42,966.00", Tutar)]
        [InlineData("4.29.66", Tutar)]
        [InlineData("0.759", Oran)]
        [InlineData("14.5", Oran)]
        [InlineData("%%14", Oran)]
        [InlineData("%14", Tutar)]
        [InlineData("-5", Tutar)]
        [InlineData("on dört", Oran)]
        [InlineData("99999999999999999999999999999999", Tutar)]
        public void Belirsiz_ya_da_hatali_yazim_reddedilir(string metin, BordroParametreBirimi birim)
        {
            var (deger, hata) = TurkceSayi.Oku(metin, birim);
            Assert.Null(deger);
            Assert.NotNull(hata);
        }

        [Fact]
        public void Bos_bostur_ve_yazilan_geri_okunur()
        {
            Assert.Equal((null, null), TurkceSayi.Oku("  ", Tutar));
            foreach (var v in new[] { 33030m, 116.67m, 5300000m, 0m })
                Assert.Equal(v, TurkceSayi.Oku(TurkceSayi.Yaz(v, Tutar), Tutar).Deger);
            Assert.Equal(0.759m, TurkceSayi.Oku(TurkceSayi.Yaz(0.759m, Oran), Oran).Deger);
        }
    }
}
