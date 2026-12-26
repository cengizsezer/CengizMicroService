using WebApp.Application.Services.Analiz;
using WebApp.Domain.Models.FirmaKontrol;
using static WebApp.UnitTests.FirmaKontrol.AnalizTestVerisi;

namespace WebApp.UnitTests.FirmaKontrol;

public class OranHesaplayiciTests
{
    /// <summary>31 oranın tamamı: ad, pay, payda, referans, düşük iyi mi. Pay/payda elle hesaplanmış tutarlardır.</summary>
    public static TheoryData<string, double, double, double?, bool> Hepsi => new()
    {
        { "Cari Oran", 1400, 850, 1.5, false },
        { "Asit-Test Oranı", 1400 - 400, 850, 1.0, false },
        { "Stok Bağımlılık Oranı", 850 - (300 + 100), 400, null, false },
        { "Nakit Oran", 300 + 100, 850, 0.2, false },
        { "Çabuk Oran", 550, 500, 1.0, false },
        { "Faiz Karşılama Oranı", 500, 80, 8.0, false },
        { "Stok Devir Hızı", 1100, (200 + 400) / 2d, null, false },
        { "Stok Devir Süresi", 365 * 300, 1100, null, false },
        { "Alacak Devir Hızı", 1900, (350 + 550) / 2d, null, false },
        { "Alacak Tahsil Süresi", 365 * 450, 1900, null, false },
        { "Borç Devir Hızı", 1100, (300 + 500) / 2d, null, false },
        { "Borç Ödeme Süresi", 365 * 400, 1100, null, false },
        { "Dönen Varlık Devir Hızı", 1900, (1000 + 1400) / 2d, null, false },
        { "Duran Varlık Devir Hızı", 1900, (300 + 700) / 2d, null, false },
        { "Aktif Devir Hızı", 1900, 1200 + 500, null, false },
        { "Finansal Kaldıraç (Borç) Oranı", 850 + 400, 2260, 0.5, true },
        { "Özkaynak Oranı", 1010, 2260, 0.5, false },
        { "Devamlı Sermaye Oranı", 400 + 1010, 2260, null, false },
        { "Finansman Oranı", 1010, 1250, 1.0, false },
        { "Brüt Satış Karlılığı", 800, 1900, null, false },
        { "Faaliyet Karlılığı", 500, 1900, null, false },
        { "Olağan Karlılık", 440, 1900, null, false },
        { "Ticari Karlılık", 440, 1900, null, false },
        { "Net Kar Marjı", 440, 1900, null, false },
        { "Dönem Net Karı / Dönen Varlıklar", 440, 1400, null, false },
        { "Dönem Net Karı / Duran Varlıklar", 440, 700, null, false },
        { "Aktif Karlılığı (ROA)", 440, 2100, null, false },
        { "Dönem Net Karı / KVYK", 440, 850, null, false },
        { "Dönem Net Karı / UVYK", 440, 400, null, false },
        { "Özkaynak Karlılığı (ROE)", 440, 1010, null, false },
        { "Dönem Net Karı / Pasif Toplam", 440, 2260, null, false },
    };

    [Theory, MemberData(nameof(Hepsi))]
    public void Formul_ve_referans(string ad, double pay, double payda, double? referans, bool dusukIyi)
    {
        var o = Oranlar(Veri(Mizan(), OncekiMizan()))[ad];
        Assert.Equal(pay / payda, (double)o.Deger!.Value, 9);
        Assert.Equal((decimal?)referans, o.Tanim.Referans);
        Assert.Equal(dusukIyi, o.Tanim.DusukIyi);
        Assert.Empty(o.TersHesaplar);   // 257, 122, 129, 371, 501, 580 düzenleyici: ters sayılmaz
        Assert.NotEmpty(o.Kaynaklar);
    }

    [Fact]
    public void Otuz_bir_oranin_hepsi_test_edilir()
        => Assert.Equal(OranHesaplayici.Tanimlar.Select(t => t.Ad), Hepsi.Select(x => (string)x[0]));

    [Fact]
    public void Kalem_tutari_hesaplarinin_toplamidir()
    {
        foreach (var k in Oranlar(Veri(Mizan(), OncekiMizan())).Values.Where(o => !o.Tanim.IkiDonem).SelectMany(o => o.Kaynaklar))
            Assert.Equal(k.Tutar, k.Hesaplar.Sum(h => h.Tutar));
    }

    [Fact]
    public void Tek_hesabin_ters_bakiyesi_sonucu_gizlemez_ama_olumlu_yazdirmaz()
    {
        // 120 alacak bakiyeli, 12 grubu yine artı: -100 + 700 - 50 = 550. Cari Oran referansın üstünde.
        var o = Oranlar(Veri(Mizan(("120", -100), ("121", 700)), OncekiMizan()));
        var cabuk = o["Çabuk Oran"];

        Assert.Equal(1.1m, cabuk.Deger);
        Assert.Equal("120", Assert.Single(cabuk.TersHesaplar).Kod);
        Assert.Equal(OranDurumu.TersBakiye, cabuk.Durum);
        Assert.DoesNotContain("olumlu", cabuk.Yorum);
        Assert.Contains("100,00 alacak bakiyesi", AnalizMetni.Ters(cabuk.TersHesaplar[0]));
        Assert.Equal(OranDurumu.TersBakiye, o["Cari Oran"].Durum);
        Assert.Empty(o["Nakit Oran"].TersHesaplar);
    }

    [Fact]
    public void Kalemin_toplami_tersse_sonuc_gizlenir()
    {
        var o = Oranlar(Veri(Mizan(("120", -500)), OncekiMizan()));
        Assert.Null(o["Çabuk Oran"].Deger);
        Assert.Contains("Ticari Alacaklar", o["Çabuk Oran"].Sebep);
        Assert.Null(o["Alacak Devir Hızı"].Deger);
        Assert.Null(o["Alacak Tahsil Süresi"].Deger);
        Assert.NotNull(o["Cari Oran"].Deger);

        Assert.Contains("Stoklar", Oranlar(Veri(Mizan(("153", -100))))["Asit-Test Oranı"].Sebep);
    }

    [Fact]
    public void Payda_sifirsa_hesaplanmaz()
    {
        var o = Oranlar(Veri(Mizan(("660", 0), ("153", 0)), OncekiMizan(("153", 0))));
        Assert.Null(o["Faiz Karşılama Oranı"].Deger);
        Assert.Equal("Finansman Gideri sıfır", o["Faiz Karşılama Oranı"].Sebep);
        Assert.Equal("—", o["Faiz Karşılama Oranı"].Tanim.Bicim(null));
        Assert.Null(o["Stok Devir Hızı"].Deger);
        Assert.Null(o["Stok Devir Süresi"].Deger);
    }

    [Fact]
    public void Onceki_mizan_yoksa_yalniz_faaliyet_oranlari_hesaplanmaz()
    {
        foreach (var x in Oranlar(Veri(Mizan())).Values)
        {
            Assert.Equal(x.Tanim.Alan == OranHesaplayici.Faaliyet, x.Deger is null);
            if (x.Deger is null) Assert.Contains("önceki dönem mizanı yüklü değil", x.Yorum);
            Assert.Null(x.Onceki);
        }
    }

    [Fact]
    public void Zarar_eksi_oran_olarak_gorunur()
    {
        var o = Oranlar(Veri(Mizan(("621", 2000))));   // 690 = -460
        Assert.Equal(-460m / 1900m, o["Net Kar Marjı"].Deger);
        Assert.Equal(-400m / 80m, o["Faiz Karşılama Oranı"].Deger);
        Assert.Equal(OranDurumu.Olumsuz, o["Faiz Karşılama Oranı"].Durum);
        Assert.Contains("eksi", o["Net Kar Marjı"].Yorum);
    }

    [Theory]
    [InlineData(1500)]   // kâr + eksi özkaynak
    [InlineData(3000)]
    public void Eksi_ozkaynakta_ozkaynak_karliligi_gizlenir(int gecmisZarar)
    {
        var o = Oranlar(Veri(Mizan(("580", gecmisZarar), ("621", gecmisZarar == 3000 ? 2000 : 1100))));
        Assert.Null(o["Özkaynak Karlılığı (ROE)"].Deger);
        Assert.Equal("Özkaynaklar eksi", o["Özkaynak Karlılığı (ROE)"].Sebep);
        if (gecmisZarar == 1500) Assert.True(o["Özkaynak Oranı"].Deger < 0m);
    }

    [Fact]
    public void Net_kar_hesaplanan_vergiyi_duser_ve_onceki_vergi_oncesi_notu_cikar()
    {
        var o = Oranlar(Veri(Mizan(), OncekiMizan(), vergi691: 110m))["Net Kar Marjı"];
        Assert.Equal(330m / 1900m, o.Deger);
        Assert.Equal(440m / 1900m, o.Onceki);
        Assert.Contains("Önceki dönemin net kârı vergi öncesi", o.Not);
    }

    [Fact]
    public void Kapanis_atilmissa_donem_kari_ozkaynaga_ikinci_kez_eklenmez()
        => Assert.Equal(570m + 440m, new DonemKalemleri(Veri(Mizan(("590", -440))), Donem.Cari).Ozkaynak.Tutar);

    [Fact]
    public void Kontrol_seridi_butun_ters_hesaplari_gorur()
    {
        var d = new DonemKalemleri(Veri(Mizan(("100", -5), ("320", 20), ("600", 30), ("632", -7))), Donem.Cari);
        Assert.Equal(new[] { "100", "320", "600", "632" }, d.TersHesaplar.Select(h => h.Kod));
    }

    [Fact]
    public void Yedili_giderden_gelen_tutar_kendi_koduyla_gorunur()
    {
        var m = Mizan(("770", 300));
        m.Remove("632");
        Assert.Contains(new DonemKalemleri(Veri(m), Donem.Cari).FaaliyetKar.Hesaplar, h => h.Kod == "770" && h.Tutar == -300m);
    }
}
