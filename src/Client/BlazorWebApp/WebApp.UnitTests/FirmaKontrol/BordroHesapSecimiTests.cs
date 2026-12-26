using WebApp.Application.Services.FirmaKontrol;
using WebApp.Domain.Models.FirmaKontrol;

namespace WebApp.UnitTests.FirmaKontrol;

public class BordroHesapSecimiTests
{
    [Theory]
    // mevcut; eklenen; sonuç; kalkan
    [InlineData("770", "770.01", "770 01", "770")]                        // alt eklenince ana kalkar
    [InlineData("770 01|770 02 5|760", "770", "760|770", "770 01|770 02 5")] // ana eklenince altındakiler kalkar
    [InlineData("770 01", "770 01 003", "770 01 003", "770 01")]          // her seviyede
    [InlineData("770 01", "770 02", "770 01|770 02", "")]                 // kardeşler birlikte durur
    [InlineData("770 1", "770 10", "770 1|770 10", "")]                   // kod başı benzer ama alt değil
    [InlineData("360 01", "360-01", "360 01", "")]                        // aynı kod ikinci kez eklenmez
    [InlineData("360.01", "360", "360", "360.01")]                        // eski yazımlı kayıt da tanınır
    [InlineData("770", "  ", "770", "")]
    public void Ekle(string mevcut, string kod, string beklenen, string kalkan)
    {
        var liste = mevcut.Split('|').ToList();
        var kalkanlar = BordroHesapSecimi.Ekle(liste, kod);
        Assert.Equal(beklenen, string.Join('|', liste));
        Assert.Equal(kalkan, string.Join('|', kalkanlar));
    }

    [Fact]
    public void Kayitli_cakisma_bulunur()
    {
        Assert.Equal(("770", "770 01"), Assert.Single(BordroHesapSecimi.Cakismalar(new[] { "770", "770 01", "760 01" })));
        Assert.Empty(BordroHesapSecimi.Cakismalar(new[] { "770 01", "770 02" }));
    }

    [Fact]
    public void Ana_hesap_mizan_satirindan_alt_hesap_agactan_okunur()
    {
        var dizin = BordroHesapSecimi.HesapDizini(
            new Dictionary<string, decimal?> { ["770"] = 100m, ["360"] = null },
            new Dictionary<string, string> { ["770"] = "GENEL YÖNETİM" },
            new[]
            {
                HesapDugumu.Olustur("770", "kök", 0, 0, 999m)!,
                HesapDugumu.Olustur("770 01", "Ücretler", 60, 0, null)!
            });

        Assert.Equal(("GENEL YÖNETİM", 100m), dizin["770"]);
        Assert.Equal(("Ücretler", 60m), dizin["770 01"]);
        Assert.False(dizin.ContainsKey("360"));
    }
}
