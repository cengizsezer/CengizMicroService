using WebApp.Application.Services.Analiz;
using WebApp.Domain.Models.FirmaKontrol;

namespace WebApp.UnitTests.FirmaKontrol;

/// <summary>
/// Analiz testlerinin mizanı (ham, borç-pozitif). Cari özet: Dönen 1.400 · Duran 700 · Hazır 300 · Menkul 100 · Stok 400 ·
/// 12 grubu 550 · KVYK 850 · UVYK 400 · 32 grubu 500 · Özkaynak 570 + kâr 440 · Net satış 1.900 · SMM 1.100 ·
/// Brüt kâr 800 · Faaliyet kârı 500 · Finansman 80 · 690 = 440.
/// </summary>
internal static class AnalizTestVerisi
{
    public static Dictionary<string, decimal?> Mizan(params (string Kod, decimal Ham)[] degisen)
    {
        var m = new Dictionary<string, decimal?>(StringComparer.OrdinalIgnoreCase)
        {
            ["100"] = 50, ["102"] = 250, ["110"] = 100, ["120"] = 600, ["122"] = -20, ["129"] = -30, ["153"] = 400, ["191"] = 50,
            ["252"] = 900, ["257"] = -200,
            ["300"] = -300, ["320"] = -500, ["360"] = -60, ["371"] = 10, ["400"] = -400,
            ["500"] = -600, ["501"] = 50, ["570"] = -50, ["580"] = 30,
            ["600"] = -2000, ["610"] = 100, ["621"] = 1100, ["632"] = 300, ["642"] = -20, ["660"] = 80
        };
        foreach (var (kod, ham) in degisen) m[kod] = ham;
        return m;
    }

    /// <summary>Önceki dönem: Dönen 1.000 · Duran 300 · Stok 200 · 12 grubu 350 · 32 grubu 300.</summary>
    public static Dictionary<string, decimal?> OncekiMizan(params (string Kod, decimal Ham)[] degisen) =>
        Mizan(new (string, decimal)[] { ("153", 200), ("120", 400), ("252", 500), ("320", -300) }.Concat(degisen).ToArray());

    public static AnalizVerisi Veri(Dictionary<string, decimal?> cari, Dictionary<string, decimal?>? onceki = null, decimal? vergi691 = 0m)
    {
        onceki ??= new(StringComparer.OrdinalIgnoreCase);
        var plan = HesapPlaniTestVerisi.Yukle();
        HesapPlaniTestVerisi.MizanUygula(plan, cari);
        foreach (var s in plan.Aktif.Concat(plan.Pasif).Concat(plan.GelirTablosu))
            if (s.Tip == SatirTipi.Account && onceki.TryGetValue(s.Kod, out var o)) s.OncekiDonem = o;
        return new AnalizVerisi { Mizan = plan, HamCari = cari, HamOnceki = onceki, HesaplananVergi691 = vergi691 };
    }

    public static Dictionary<string, OranSonucu> Oranlar(AnalizVerisi v) => OranHesaplayici.Hesapla(
        new DonemKalemleri(v, Donem.Cari), v.OncekiVar ? new DonemKalemleri(v, Donem.Onceki) : null).ToDictionary(o => o.Tanim.Ad);
}
