using CatalogService.Api.Features.Kur.Services;
using static CatalogService.UnitTests.Kur.KurTestOrtami;

namespace CatalogService.UnitTests.Kur
{
    public class KurTakvimiTests
    {
        [Fact]
        public void Cuma_bulteninin_fatura_tarihi_pazartesidir()
            => Assert.Equal(G(2026, 12, 14), KurTakvimi.FaturaTarihi(G(2026, 12, 11)));

        [Theory]
        [InlineData(2026, 12, 14, 2026, 12, 15)] // Pazartesi → Salı
        [InlineData(2026, 5, 25, 2026, 5, 26)]   // tatiller dikkate alınmaz (26.05 arife)
        public void Fatura_tarihi_sonraki_ilk_hafta_ici_gundur(int y, int m, int d, int ey, int em, int ed)
            => Assert.Equal(G(ey, em, ed), KurTakvimi.FaturaTarihi(G(y, m, d)));

        [Theory]
        [InlineData(2026, 1, 30)]   // 31.01 Cumartesi
        [InlineData(2026, 4, 29)]   // 30.04 Perşembe → bir önceki gün
        [InlineData(2026, 5, 29)]   // 31.05 Pazar, 30.05 Cumartesi
        [InlineData(2026, 11, 27)]  // 30.11 Pazartesi → önceki Cuma
        [InlineData(2026, 12, 30)]  // 31.12 Perşembe
        public void Ay_sonundan_onceki_son_hafta_ici_gun(int y, int m, int beklenenGun)
            => Assert.Equal(G(y, m, beklenenGun), KurTakvimi.AySonuOncesiSonHaftaIci(y, m));

        [Fact]
        public void Arsiv_yolu_YYYYAA_GGAAYYYY_bicimindedir()
            => Assert.Equal("202612/11122026.xml", TcmbKurClient.ArsivYolu(G(2026, 12, 11)));
    }
}
