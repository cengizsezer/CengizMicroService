using System.Text.Json;
using WebApp.Layout;
using WebApp.Shared.Dto.Musavir;

namespace WebApp.UnitTests.Musavir;

public class MusavirMetinTests
{
    private static MusavirDegerDto D(int yil, decimal? sayi, string? metin = null, MusavirDurum? durum = null) => new(yil, sayi, metin, durum, null);

    private static MusavirDto Veri()
    {
        var kira = new MusavirKalemDto(1, "İşyeri kirası", "VUK 313", null, null, new() { D(2026, 1000), D(2027, 1278.5m, null, MusavirDurum.Kesin) });
        var oran = new MusavirKalemDto(2, "Ilık su", "GVK 23/8", null, null, new() { D(2026, null), D(2027, null, "Binde 20", MusavirDurum.TeyitEt), D(2028, null, null, MusavirDurum.Bekleniyor) });
        var kart = new MusavirKartDto(1, "Uydurma kart", false, 2027, MusavirKartTuru.Kalem, new(), new() { kira, oran });
        return new(new(), new() { new(1, "x", "Deneme bölümü", true, new() { kart }) }, new(), new());
    }

    [Theory]
    [InlineData("313", 1)]
    [InlineData("işyeri", 1)]
    [InlineData("İŞYERİ KİRASI", 1)]
    [InlineData("ILIK", 1)]
    [InlineData("deneme", 2)]
    [InlineData("kart su", 1)]
    [InlineData("yok", 0)]
    public void Arama_ad_madde_bolum_ve_kartta_bulur(string soru, int adet) => Assert.Equal(adet, MusavirMetin.Ara(Veri(), soru).Count);

    [Fact]
    public void Yil_gecisi_tutar_artis_ve_bekleyen_sayisini_degistirir()
    {
        var b = Veri().Bolumler[0];
        var k = b.Kartlar[0].Kalemler;
        Assert.Equal("1.278,50", MusavirMetin.Bicim(k[0].Deger(2027)));
        Assert.Equal("1.000", MusavirMetin.Bicim(k[0].Deger(2026)));
        Assert.Equal("—", MusavirMetin.Bicim(k[0].Deger(2028)));
        Assert.Equal("Binde 20", MusavirMetin.Bicim(k[1].Deger(2027)));
        Assert.Equal("+%27,9", MusavirMetin.Artis(k[0].Deger(2026), k[0].Deger(2027)));
        Assert.Equal("değişmedi", MusavirMetin.Artis(D(2026, 5), D(2027, 5)));
        Assert.Equal("", MusavirMetin.Artis(k[1].Deger(2026), k[1].Deger(2027)));
        Assert.Equal(new[] { 0, 1, 1 }, new[] { 2026, 2027, 2028 }.Select(y => MusavirMetin.Bekleyen(b, y)));
        Assert.False(MusavirMetin.Gorunur(b.Kartlar[0], 2026));
        Assert.True(MusavirMetin.Gorunur(b.Kartlar[0], 2028));
    }

    [Fact]
    public void Menudeki_bolumler_baslangic_verisiyle_ayni()
    {
        var kok = new DirectoryInfo(AppContext.BaseDirectory);
        while (kok is not null && !Directory.Exists(Path.Combine(kok.FullName, "Services", "CatalogService"))) kok = kok.Parent;
        using var j = JsonDocument.Parse(File.ReadAllText(Path.Combine(kok!.FullName, "Services", "CatalogService", "CatalogService.Api",
            "Infrastructure", "Setup", "SeedFiles", "musavir-hadleri.json")));
        var bolumler = j.RootElement.GetProperty("bolumler").EnumerateArray().Select(b => (b.GetProperty("ad").GetString()!, "/musavir/" + b.GetProperty("kod").GetString()));
        var menu = MenuAlanlari.Hepsi.Single(a => a.Ad == "Müşavir").Sayfalar.Select(s => (s.Ad, s.Yol!)).ToList();
        Assert.Equal(bolumler, menu.Skip(1).SkipLast(1));
    }
}
