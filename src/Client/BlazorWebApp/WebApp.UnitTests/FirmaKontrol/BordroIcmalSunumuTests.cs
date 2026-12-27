using WebApp.Application.Services.FirmaKontrol;
using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.UnitTests.FirmaKontrol;

public class BordroIcmalSunumuTests
{
    [Theory]
    // yüklü aylar; "bordro yok" aylar; seçilen ay; kart yazısı
    [InlineData("11", "", 11, "Yalnız Kasım")]
    [InlineData("1,5,11", "", 11, "3 ay yüklü, 8 ay eksik")]
    [InlineData("1,5,11", "2,3", 11, "3 ay yüklü, 2 ay bordro yok, 6 ay eksik")]
    [InlineData("1,2,3,4", "", 3, "Ocak–Mart kümülatif")]           // seçilenden sonraki ay sayılmaz
    [InlineData("11", "1,2,3,4,5,6,7,8,9,10", 11, "Ocak–Kasım kümülatif")] // bordro yok = eksik değil
    [InlineData("1", "", 1, "Ocak")]
    [InlineData("", "11", 11, "0 ay yüklü, 1 ay bordro yok, 10 ay eksik")]
    public void DonemMetni(string yuklu, string bordroYok, int ay, string beklenen)
    {
        var aylar = Aylar(yuklu, false).Concat(Aylar(bordroYok, true)).ToList();
        Assert.Equal(beklenen, BordroIcmalSunumu.DonemMetni(aylar, ay));
    }

    private static IEnumerable<BordroIcmalAyDto> Aylar(string liste, bool bordroYok) =>
        liste.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(a => new BordroIcmalAyDto { Ay = int.Parse(a), BordroYok = bordroYok });

    [Theory]
    // t: tutuyor, f: fark, e: eksik ay, y: mizanda yok, s: mizanda yok ama beklenen 0
    [InlineData("tttt", "Tüm hesaplar tutuyor", MutabakatDurumu.Iyi)]
    [InlineData("tstt", "Tüm hesaplar tutuyor", MutabakatDurumu.Iyi)]
    [InlineData("ettt", "Hesaplanan 3 hesap tutuyor · 1 hesap eksik ay bekliyor", MutabakatDurumu.Uyari)]
    [InlineData("eetft", "1 hesapta fark · 2 hesap eksik ay bekliyor", MutabakatDurumu.Fark)]
    [InlineData("tytt", "1 hesap mizanda yok, eşleştirmeyi kontrol edin", MutabakatDurumu.Uyari)]
    [InlineData("eyft", "1 hesapta fark · 1 hesap mizanda yok, eşleştirmeyi kontrol edin · 1 hesap eksik ay bekliyor", MutabakatDurumu.Fark)]
    public void GenelDurum(string satirlar, string metin, MutabakatDurumu durum)
    {
        var liste = satirlar.Select(c => new MutabakatSatiriDto
        {
            Beklenen = c is 's' or 'e' ? 0m : 100m,
            MizanBakiyesi = c is 'y' or 's' ? null : 100m,
            Tutuyor = c == 't',
            EksikAyVar = c == 'e',
        }).ToList();

        Assert.Equal((metin, durum), BordroIcmalSunumu.GenelDurum(liste));
    }

    [Theory]
    // t: tutuyor, f: fark, y: fiş yok, b: bordro yok, k: kayıt yok
    [InlineData("tttftt", "5 ay tutuyor · fark: Nisan", 4)]
    [InlineData("tyfb", "1 ay tutuyor · fark: Mart · fiş yok: Şubat · bordro yok: Nisan", 2)]
    [InlineData("ttkk", "2 ay tutuyor", 2)]
    [InlineData("yykk", "Fiş yok: Ocak, Şubat", 1)]
    [InlineData("kkkk", "Karşılaştırılacak ay yok", null)]
    public void Ay_ay_basligi_ve_acilista_secili_ay(string aylar, string baslik, int? secili)
    {
        var liste = aylar.Select((c, i) => new BordroAyDto
        {
            Ay = i + 1,
            Durum = c switch { 't' => BordroAyDurumu.Tutuyor, 'f' => BordroAyDurumu.Fark, 'y' => BordroAyDurumu.FisYok, 'b' => BordroAyDurumu.BordroYok, _ => BordroAyDurumu.KayitYok }
        }).ToList();
        Assert.Equal(baslik, BordroIcmalSunumu.AyAyBaslik(liste));
        Assert.Equal(secili, BordroIcmalSunumu.VarsayilanFisAyi(liste));
    }
}
