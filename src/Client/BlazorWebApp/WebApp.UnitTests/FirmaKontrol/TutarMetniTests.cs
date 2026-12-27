using WebApp.Application.Services.FirmaKontrol;

namespace WebApp.UnitTests.FirmaKontrol;

public class TutarMetniTests
{
    [Theory]
    [InlineData("1.234.567,89", true, 1234567.89)]
    [InlineData(" 1234567,9 ", true, 1234567.9)]
    [InlineData("-50", true, -50.0)]
    [InlineData("", true, null)]
    [InlineData("1305.94", false, null)]   // sessizce 130594 okunmasın
    [InlineData("1,234", false, null)]
    [InlineData("abc", false, null)]
    public void Turkce_tutar(string metin, bool gecerli, double? beklenen)
    {
        Assert.Equal(gecerli, TutarMetni.Coz(metin, out var tutar));
        Assert.Equal((decimal?)beklenen, tutar);
    }
}
