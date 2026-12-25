using WebApp.Application.Services;
using WebApp.Application.Services.FirmaKontrol;
using WebApp.Pages.BordroMutabakati;

namespace WebApp.UnitTests.FirmaKontrol;

public class BordroMutabakatiAdresiTests
{
    private static readonly int BuYil = HesapDonemleri.Yillar[1];
    private static readonly FirmaSecenegi[] Aktifler = { new(5, "A", null), new(8, "B", null) };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-2025")]
    [InlineData("1900")]
    [InlineData("99999999999999")]
    public void Yil_yok_ya_da_gecersizse_aktif_yil(string? yil)
        => Assert.Equal(BuYil - 1, BordroMutabakatiAdresi.YilCoz(yil, BuYil - 1));

    [Fact]
    public void Gecerli_yil_aktif_yilin_onune_gecer()
        => Assert.Equal(BuYil - 2, BordroMutabakatiAdresi.YilCoz((BuYil - 2).ToString(), BuYil));

    [Theory]
    [InlineData("5", 5)]
    [InlineData("6", 0)]      // pasif ya da yok
    [InlineData("abc", 0)]
    [InlineData("0", 0)]
    [InlineData(null, 0)]
    public void Firma_yalniz_aktif_firmalardansa_secilir(string? firma, int beklenen)
        => Assert.Equal(beklenen, BordroMutabakatiAdresi.FirmaCoz(firma, Aktifler));

    [Fact]
    public void Adres_firma_secilmemisse_firma_tasimaz()
    {
        Assert.Equal("/bordro-mutabakati?firma=5&yil=2025", BordroMutabakatiAdresi.Kur(5, 2025));
        Assert.Equal("/bordro-mutabakati?yil=2025", BordroMutabakatiAdresi.Kur(0, 2025));
    }
}
