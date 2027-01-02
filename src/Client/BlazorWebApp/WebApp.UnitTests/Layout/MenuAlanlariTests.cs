using Microsoft.AspNetCore.Components;
using WebApp.Layout;

namespace WebApp.UnitTests.Layout;

public class MenuAlanlariTests
{
    [Theory]
    [InlineData("/anasayfa", "Anasayfa", "Anasayfa")]
    [InlineData("/anasayfa?firmaId=3&kart=isler", "Anasayfa", "Anasayfa")]
    [InlineData("/donem-klasorleri", "Firma Panosu", "Dönem Klasörleri")]
    [InlineData("/kapanis-kontrol?sekme=firma&yil=2026&ay=11", "Firma Panosu", "Kapanış Kontrolü")]
    [InlineData("/calendarpage", "Takvim", "Takvim")]
    [InlineData("/musavir?yil=2026", "Müşavir", "Genel bakış")]
    [InlineData("/musavir/gv?yil=2026", "Müşavir", "Gelir vergisi")]
    [InlineData("/musavir/arsiv", "Müşavir", "Tebliğ PDF arşivi")]
    [InlineData("/yonetim/gerekli-programlar", "Ayarlar", "Gerekli Programlar")]
    [InlineData("/assignedtaskpage", "Firma Panosu", "Görevlerim")]
    [InlineData("/beyannameler", "Beyanname", null)]
    [InlineData("/beyannameler/ozet", "Beyanname", "Özet")]
    [InlineData("/beyannameler/toplu-indir", "Beyanname", "Toplu Beyanname İndir")]
    [InlineData("/hesaplamalar/ortulu-sermaye", "Hesaplamalar", "Örtülü Sermaye")]
    [InlineData("/hesaplamalar/finansman-gider-kisitlamasi", "Hesaplamalar", "Finansman Gider Kısıtlaması")]
    [InlineData("/hesaplamalar", "Hesaplamalar", null)]
    [InlineData("/hesaplamalar/bordro", "Hesaplamalar", "Bordro Hesaplaması")]
    [InlineData("/aylik-mutabakat?firma=5&yil=2025", "Mutabakat", "Aylık Mutabakat")]
    [InlineData("/bordro-mutabakati", "Mutabakat", "Bordro Mutabakatı")]
    [InlineData("/bordro-mutabakati?firma=5&yil=2025", "Mutabakat", "Bordro Mutabakatı")]
    [InlineData("/firmakontrol", "Raporlar", "Firma Kontrol")]
    [InlineData("/firmakontrol/5?sekme=vergi&katalog=1", "Raporlar", "Firma Kontrol")]
    [InlineData("/firmakontrol/5?sekme=mizan", "Raporlar", "Firma Kontrol")]
    [InlineData("/firma-kontrol/vergi-kalemleri?firmaId=5", "Raporlar", "Firma Kontrol")]
    [InlineData("/analiz/dikey-yuzdeler?firma=5&yil=2025", "Analiz", "Dikey Yüzdeler")]
    [InlineData("/analiz/yatay-yuzdeler", "Analiz", "Yatay Yüzdeler")]
    [InlineData("/analiz/finansal-oranlar", "Analiz", "Finansal Oranlar")]
    [InlineData("/banka-otomasyon/onay/12", "Finans", "Aktar")]
    [InlineData("/finans/banka-tanimlari", "Finans", "Banka Tanımları")]
    [InlineData("/ticaret-sicil/duzenle/4", "Bilgi", "Ticaret Sicil İşlemleri")]
    [InlineData("/yonetim/firmalar/1/bilgiler?odak=vkn", "Ayarlar", "Firmalarım")]
    [InlineData("/personel", "Ayarlar", "Personel (eski)")]
    [InlineData("/admin/users/", "Ayarlar", "Admin")]
    public void Adres_dogru_alani_ve_satiri_secer(string adres, string alan, string? satir)
    {
        var s = MenuAlanlari.Bul(adres);
        Assert.Equal(alan, s?.Alan.Ad);
        Assert.Equal(satir, s?.Satir?.Ad);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/ocrtest")]
    [InlineData("/hesap-plani")]
    [InlineData("/firmakontrolx")]
    [InlineData("/kdv-beyanname/7")]   // KDV Beyannamesi kaldırıldı
    [InlineData("/taxpayments")]       // Mükellef Vergi Ödemeleri kaldırıldı
    [InlineData("/faturakontrol")]     // Onay Bekleyen Faturalar kaldırıldı (Sovos)
    [InlineData("/fatura/gelen-faturalar")]
    [InlineData("/yonetim/duzenleyen")]
    [InlineData("/finans/firma-gruplama")]  // Firma Gruplama kaldırıldı
    public void Menude_olmayan_adres_alan_secmez(string adres) => Assert.Null(MenuAlanlari.Bul(adres));

    [Fact]
    public void Ust_bant_sirasi_Hesaplamalar_Finans_ile_Bilgi_arasinda()
        => Assert.Equal(
            new[] { "Anasayfa", "Takvim", "Müşavir", "Firma Panosu", "Beyanname", "Mutabakat", "Raporlar", "Analiz", "Finans", "Hesaplamalar", "Bilgi", "Ayarlar" },
            MenuAlanlari.Hepsi.Select(a => a.Ad));

    [Fact]
    public void Her_satirin_gercek_bir_sayfasi_var_ve_kendi_alanini_secer()
    {
        var rotalar = typeof(MenuAlanlari).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes(typeof(RouteAttribute), false).Cast<RouteAttribute>())
            .Select(r => r.Template).ToList();

        foreach (var alan in MenuAlanlari.Hepsi)
            foreach (var satir in alan.Sayfalar)
            {
                var yol = satir.Yol!;
                Assert.Contains(rotalar, r => string.Equals(r, yol, StringComparison.OrdinalIgnoreCase)
                    || (r.EndsWith("/{Slug}") && r[..r.LastIndexOf('/')] == yol[..yol.LastIndexOf('/')] && yol.Count(c => c == '/') > 1));
                Assert.Equal((alan, satir), MenuAlanlari.Bul(satir.Yol!));
            }
    }

    [Fact]
    public void Yetkisiz_kullanicida_gizli_satirlar()
    {
        var gizli = MenuAlanlari.Hepsi.SelectMany(a => a.Sayfalar).Where(s => !s.Gorunur(_ => false, _ => false)).Select(s => s.Ad);
        Assert.Equal(new[] { "Takvim", "Görevlerim", "Takip", "Beyanname Arşivi",
            "Ajanlar", "Admin", "Şirket Evrakları", "Personel (eski)" }, gizli);
        // Takvim alanının tek sayfası izinli: izinsiz kullanıcıda sekme hiç görünmez. Öteki alanlar görünür kalır.
        Assert.Null(MenuAlanlari.Hepsi.Single(a => a.Ad == "Takvim").IlkGorunenYol(_ => false, _ => false));
        Assert.All(MenuAlanlari.Hepsi.Where(a => a.Ad != "Takvim"), a => Assert.NotNull(a.IlkGorunenYol(_ => false, _ => false)));
    }

    [Fact]
    public void Sekme_ilk_gorunen_sayfayi_acar()
    {
        var b = MenuAlanlari.Hepsi.Single(a => a.Ad == "Beyanname");
        Assert.Equal("/beyannameler/ozet", b.IlkGorunenYol(_ => false, _ => false));
        Assert.Equal("/beyannameler/takip", b.IlkGorunenYol(i => i == "BeyannameTakip.View", _ => false));
        Assert.Equal("/yonetim/firmalar", MenuAlanlari.Hepsi.Single(a => a.Ad == "Ayarlar").IlkGorunenYol(_ => true, _ => true));
    }

    [Fact]
    public void Analiz_menusu_firma_ve_yili_tasir()
    {
        var analiz = MenuAlanlari.Hepsi.Single(a => a.Ad == "Analiz");
        var oranlar = analiz.Sayfalar.Single(s => s.Ad == "Finansal Oranlar");
        Assert.Equal("/analiz/finansal-oranlar?firma=5&yil=2025", analiz.Baglanti(oranlar, "/analiz/dikey-yuzdeler?firma=5&yil=2025"));
        Assert.Equal("/analiz/finansal-oranlar", analiz.Baglanti(oranlar, "/analiz/dikey-yuzdeler"));
        Assert.Equal("/analiz/finansal-oranlar", analiz.Baglanti(oranlar, "/bordro-mutabakati?firma=5&yil=2025"));

        var mutabakat = MenuAlanlari.Hepsi.Single(a => a.Ad == "Mutabakat");
        Assert.Equal("/aylik-mutabakat", mutabakat.IlkGorunenYol(_ => false, _ => false));
        Assert.Equal("/bordro-mutabakati?firma=5&yil=2025", mutabakat.Baglanti(mutabakat.Satirlar[1], "/aylik-mutabakat?firma=5&yil=2025"));

        var hesaplamalar = MenuAlanlari.Hepsi.Single(a => a.Ad == "Hesaplamalar");
        Assert.Equal("/hesaplamalar/bordro", hesaplamalar.Baglanti(hesaplamalar.Satirlar[0], "/bordro-mutabakati?firma=5"));
    }

    [Fact]
    public void Tek_sayfali_alanlar()
        => Assert.Equal(new[] { "Anasayfa", "Takvim", "Raporlar" }, MenuAlanlari.Hepsi.Where(a => a.TekSayfali(_ => true, _ => true)).Select(a => a.Ad));

    [Fact]
    public void Bordro_Hesaplamasi_menude_bir_kez_ve_Hesaplamalar_altinda()
    {
        var alan = Assert.Single(MenuAlanlari.Hepsi, a => a.Sayfalar.Any(s => s.Yol == "/hesaplamalar/bordro"));
        Assert.Equal("Hesaplamalar", alan.Ad);
        Assert.Single(alan.Sayfalar, s => s.Yol == "/hesaplamalar/bordro");
    }

    [Fact]
    public void Butun_sayfalari_gizli_alan_ve_grup_gizlenir()
    {
        var grup = new MenuSatiri("G", "x", Alt: new MenuSatiri[] { new("A", "x", "/a", Izin: "A.View"), new("B", "x", "/b", Rol: "Admin") });
        var alan = new MenuAlani("X", new[] { grup });
        Assert.False(grup.Gorunur(_ => false, _ => false));
        Assert.Null(alan.IlkGorunenYol(_ => false, _ => false));
        Assert.Equal("/b", alan.IlkGorunenYol(_ => false, r => r == "Admin"));
    }
}
