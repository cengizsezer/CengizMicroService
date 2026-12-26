using WebApp.Application.Services;
using WebApp.Application.Services.Analiz;
using WebApp.Domain.Models.FirmaKontrol;
using static WebApp.UnitTests.FirmaKontrol.AnalizTestVerisi;

namespace WebApp.UnitTests.FirmaKontrol;

public class AnalizYuzdeTests
{
    [Fact]
    public void Dikey_formul() => Assert.Equal("3.400.000 ÷ 12.000.000 × 100 = %28,33", AnalizMetni.DikeyFormul(3_400_000m, 12_000_000m));

    [Fact]
    public void Dikey_payda_sifir() => Assert.Contains("Payda sıfır", AnalizMetni.DikeyFormul(5m, 0m));

    [Theory]
    [InlineData(120, 100, 20)]
    [InlineData(-120, -100, -20)]
    [InlineData(50, -100, 150)]
    public void Yatay_payda_oncekinin_mutlak_degeridir(int cari, int onceki, int beklenen)
        => Assert.Equal(beklenen, YatayYuzde.Hesapla(cari, onceki).Yuzde);

    [Fact]
    public void Yatay_formul_ve_yeni()
    {
        Assert.Equal("(50 − (−100)) ÷ |(−100)| × 100 = %150", AnalizMetni.YatayFormul(50m, -100m));
        Assert.Equal("Yeni", YatayYuzde.Hesapla(5m, 0m).Metin);
        Assert.Equal("Yeni", YatayYuzde.Hesapla(5m, null).Metin);
        Assert.Equal("—", YatayYuzde.Hesapla(null, null).Metin);
        Assert.Equal(-100m, YatayYuzde.Hesapla(null, 5m).Yuzde);
    }

    /// <summary>Önceki dönem standart mizan (632 = 300 gider, 621 = 1.100, 690 = 440 kâr); cari değişiklikle.</summary>
    private static DikeyYuzdeSunumu.Satir GelirSatiri(string kodVeyaAd, params (string, decimal)[] cari)
    {
        var v = Veri(Mizan(cari), Mizan(), vergi691: 110m);
        return DikeyYuzdeSunumu.YatayGelirTablosu(v.Mizan.GelirTablosu, v.HamCari, v.HamOnceki, v.HesaplananVergi691)
            .First(s => s.Kod == kodVeyaAd || s.Ad == kodVeyaAd);
    }

    [Theory]
    [InlineData("632")]
    [InlineData("E-FAALİYET GİDERLERİ (-)")]
    public void Yatay_gider_artisi_arti(string satir)
    {
        var s = GelirSatiri(satir, ("632", 360));
        Assert.Equal(20m, YatayYuzde.Hesapla(s.Cari, s.Onceki).Yuzde);
        Assert.Equal("(360 − 300) ÷ |300| × 100 = %20", AnalizMetni.YatayFormul(s.Cari, s.Onceki));
        Assert.Null(AnalizMetni.GiderTersUyarisi(s));
    }

    [Fact]
    public void Yatay_gider_azalisi_eksi()
    {
        var s = GelirSatiri("632", ("632", 240));
        Assert.Equal(-20m, YatayYuzde.Hesapla(s.Cari, s.Onceki).Yuzde);
        Assert.Equal("(240 − 300) ÷ |300| × 100 = −%20", AnalizMetni.YatayFormul(s.Cari, s.Onceki));
    }

    [Fact]
    public void Yatay_kardan_zarara_gecis_eksi()
    {
        var s = GelirSatiri("690", ("621", 1980));   // 440 kâr → 440 zarar
        Assert.False(s.Gider);
        Assert.Equal(-200m, YatayYuzde.Hesapla(s.Cari, s.Onceki).Yuzde);
        Assert.Equal("((−440) − 440) ÷ |440| × 100 = −%200", AnalizMetni.YatayFormul(s.Cari, s.Onceki));
    }

    [Fact]
    public void Yatay_ters_bakiyeli_gider_gizlenmez_uyari_verir()
    {
        var s = GelirSatiri("632", ("632", -360));   // büyüklük alınsaydı +%20 görünürdü
        Assert.Equal(-220m, YatayYuzde.Hesapla(s.Cari, s.Onceki).Yuzde);
        Assert.Equal("((−360) − 300) ÷ |300| × 100 = −%220", AnalizMetni.YatayFormul(s.Cari, s.Onceki));
        Assert.Equal("Ters bakiye: 632 3.Genel Yönetim Giderleri (-), cari dönem 360,00 alacak bakiyesi", AnalizMetni.GiderTersUyarisi(s));
    }

    [Fact]
    public void Yatay_gider_satirlari_dogru_taninir()
    {
        foreach (var gider in new[] { "610", "621", "632", "653", "660", "689", "691", "770", "B-SATIŞ İNDİRİMLERİ (-)", "H-FİNANSMAN GİDERLERİ (-)" })
            Assert.True(GelirSatiri(gider).Gider, gider);
        foreach (var diger in new[] { "600", "642", "652", "679", "690", "692", "C-NET SATIŞLAR", "FAALİYET KARI VEYA ZARARI", "OLAĞAN KAR VEYA ZARAR" })
            Assert.False(GelirSatiri(diger).Gider, diger);
    }

    [Fact]
    public void Yatay_gelir_artisi_arti()
    {
        var s = GelirSatiri("600", ("600", -2200));
        Assert.Equal(10m, YatayYuzde.Hesapla(s.Cari, s.Onceki).Yuzde);
    }

    [Fact]
    public void Yatay_gosterim_fark_ve_yuzde_her_satirda_tutarli()
    {
        // Artan, azalan, yeni, ters bakiyeli giderler; 632 yalnız 770'te; zarar.
        var cari = Mizan(("600", -2100), ("610", 80), ("621", 1900), ("653", 15), ("654", -9), ("660", 95), ("689", 4), ("691", 20), ("770", 350));
        var onceki = Mizan(("653", 10), ("654", 6), ("689", 8), ("691", 30), ("770", 300));
        cari.Remove("632");
        onceki.Remove("632");
        var v = Veri(cari, onceki);
        var ham = DikeyYuzdeSunumu.GelirTablosu(v.Mizan.GelirTablosu, v.HamCari, v.HamOnceki, v.HesaplananVergi691).Satirlar;
        var yatay = DikeyYuzdeSunumu.YatayGelirTablosu(v.Mizan.GelirTablosu, v.HamCari, v.HamOnceki, v.HesaplananVergi691);

        Assert.Equal(ham.Count, yatay.Count);
        foreach (var (h, s) in ham.Zip(yatay))
        {
            if (s.HareketVar) Assert.Equal((s.Cari ?? 0m) - (s.Onceki ?? 0m), s.Fark);

            if (s.Gider)
            {
                Assert.Contains("(-)", s.Ad);
                Assert.Equal(-h.Cari, s.Cari);
                Assert.Equal(-h.Onceki, s.Onceki);
                if (s.Kod != "654") Assert.True((s.Cari ?? 0m) >= 0m && (s.Onceki ?? 0m) >= 0m, s.Ad);
            }
            else
            {
                Assert.Equal(h, s);   // gelir ve sonuç satırları birebir aynı
            }

            var ters = AnalizMetni.GiderTersUyarisi(s) is not null;
            if ((s.Onceki ?? 0m) != 0m && !ters)
                Assert.Equal(Math.Sign(s.Fark!.Value), Math.Sign(YatayYuzde.Hesapla(s.Cari, s.Onceki).Yuzde!.Value));
        }

        Assert.Equal(-9m, yatay.Single(s => s.Kod == "654").Cari);
        Assert.Equal("Genel Yönetim Giderleri (-)", yatay.Single(s => s.Kod == "770").Ad);
        Assert.EndsWith("(-)", yatay.Single(s => s.Ad.StartsWith("YANSITMA")).Ad);
        Assert.True(yatay.Single(s => s.Kod == "690").Cari < 0m);
    }

    [Fact]
    public void Cubuk_yalniz_yuzde_yuzu_asinca_tasar()
    {
        Assert.False(DikeyYuzdeSunumu.CubukTasti(100m));
        Assert.True(DikeyYuzdeSunumu.CubukTasti(100.01m));
        Assert.True(DikeyYuzdeSunumu.CubukTasti(-150m));
    }

    // ── MizanHesaplayici düzeltmesi: yalnız C, D, E, F duran varlık alt grupları değişti ──

    /// <summary>Düzeltmeden önceki kural: her MainGroup, üst düzey başlığa ya da Total'a kadar toplanıyordu.</summary>
    private static decimal? EskiGrupToplami(List<MizanSatir> rows, int i, MaliTabloBolumu bolum)
    {
        decimal? t = null;
        for (var j = i + 1; j < rows.Count; j++)
        {
            var tip = rows[j].Tip;
            if (tip == SatirTipi.Total) break;
            if (rows[i].Tip == SatirTipi.SubGroup && tip is (SatirTipi.SubGroup or SatirTipi.MainGroup)) break;
            if (tip == SatirTipi.MainGroup && MizanHesaplayici.UstDuzeyMainGroupMu(rows[j].Ad)) break;
            if (tip == SatirTipi.Account && rows[j].CariDonem is { } v) t = (t ?? 0m) + v * MaliTabloIsareti.Yon(bolum);
        }
        return t;
    }

    [Fact]
    public void Yalniz_C_D_E_F_duran_varlik_alt_gruplari_degisir()
    {
        // Her hesaba ayrı bir tutar: kayan tek hesap bile fark yaratır.
        var plan = HesapPlaniTestVerisi.Yukle();
        var tutar = 1m;
        foreach (var s in plan.Aktif.Concat(plan.Pasif).Concat(plan.GelirTablosu).Where(s => s.Tip == SatirTipi.Account))
            s.CariDonem = tutar *= 1.03m;

        var degisen = new List<string>();
        foreach (var (rows, bolum) in new[]
                 { (plan.Aktif, MaliTabloBolumu.Aktif), (plan.Pasif, MaliTabloBolumu.Pasif), (plan.GelirTablosu, MaliTabloBolumu.GelirTablosu) })
        {
            var yeni = MizanHesaplayici.Compute(rows, bolum);
            for (var i = 0; i < rows.Count; i++)
                if (rows[i].Tip is SatirTipi.SubGroup or SatirTipi.MainGroup && yeni[i].Cari != EskiGrupToplami(rows, i, bolum))
                    degisen.Add(rows[i].Ad.Trim());
        }

        Assert.Equal(new[] { "C-Mali Duran Varlıklar", "D-Maddi Duran Varlıklar", "E-Maddi Olmayan Duran Varlıklar", "F-Özel Tükenmeye Tabi Varlıklar" }, degisen);
    }

    [Fact]
    public void Ana_gruplar_genel_toplamlar_ve_vergi_matrahi_ayni_kalir()
    {
        var v = Veri(Mizan(("242", 70), ("260", 40), ("268", -10), ("271", 30), ("280", 5), ("295", 15)));
        var aktif = MizanHesaplayici.Compute(v.Mizan.Aktif, MaliTabloBolumu.Aktif);
        var pasif = MizanHesaplayici.Compute(v.Mizan.Pasif, MaliTabloBolumu.Pasif);
        decimal? A(string ad) => aktif.First(r => r.Source.Ad.Trim() == ad).Cari;
        decimal? P(string ad) => pasif.First(r => r.Source.Ad.Trim() == ad).Cari;

        Assert.Equal(70m, A("C-Mali Duran Varlıklar"));
        Assert.Equal(700m, A("D-Maddi Duran Varlıklar"));
        Assert.Equal(30m, A("E-Maddi Olmayan Duran Varlıklar"));
        Assert.Equal(30m, A("F-Özel Tükenmeye Tabi Varlıklar"));

        Assert.Equal(1400m, A("I -DÖNEN VARLIKLAR"));
        Assert.Equal(700m + 70 + 30 + 30 + 5 + 15, A("II -DURAN VARLIKLAR"));
        Assert.Equal(2250m, A("AKTİF (VARLIKLAR) TOPLAMI"));
        Assert.Equal(850m, P("III-KISA VADELİ YABANCI KAYNAKLAR"));
        Assert.Equal(400m, P("IV -UZUN VADELİ YABANCI KAYNAKLAR"));
        Assert.Equal(570m, P("V-ÖZ KAYNAKLAR"));
        Assert.Equal(1820m, P("PASİF(KAYNAKLAR) TOPLAMI"));

        var (_, kar) = GelirTablosuCalculator.GetDonemKari(GelirTablosuCalculator.Compute(v.Mizan.GelirTablosu, v.HamCari, v.HamOnceki));
        Assert.Equal(440m, kar);
        Assert.Equal(110m, VergiHesabiHelper.HesaplananVergi691Kardan(kar, new VergiHesaplama()));
    }
}
