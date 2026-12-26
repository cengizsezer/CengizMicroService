using System.Globalization;

namespace WebApp.Application.Services.Analiz
{
    /// <summary>Analiz ekranlarının ortak yazım biçimi ve satır formülleri.</summary>
    public static class AnalizMetni
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public static string Tutar(decimal? d) => d is { } v ? v.ToString("N2", Tr).Replace("-", "−") : "—";

        public static string Yuzde(decimal? y) => y is not { } v ? "—"
            : (v < 0m ? "−%" : "%") + Math.Abs(v).ToString("N2", Tr);

        public static string Tarih(DateTime? utc) => utc is { } t
            ? DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm", Tr)
            : "tarih yok";

        /// <summary>"Ters bakiye: 120 Alıcılar, 500,00 alacak bakiyesi" (önceki dönemse belirtilir).</summary>
        public static string Ters(KalemHesabi h) =>
            $"{h.Kod} {h.Ad}, {Math.Abs(h.Ham).ToString("N2", Tr)} {(h.Ham < 0m ? "alacak" : "borç")} bakiyesi"
            + (h.Donem == Domain.Models.FirmaKontrol.Donem.Onceki ? " (önceki dönem)" : "");

        /// <summary>"3.400.000 ÷ 12.000.000 × 100 = %28,33"</summary>
        public static string DikeyFormul(decimal? tutar, decimal? payda) =>
            tutar is not { } t ? "Bu dönemde tutar yok."
            : payda is not { } p || p == 0m ? "Payda sıfır; yüzde hesaplanmadı."
            : $"{Sayi(t)} ÷ {Sayi(p)} × 100 = {YuzdeKisa(t / p * 100m)}";

        /// <summary>Yatay gelir tablosunda ters bakiyeli (eksi görünen) giderin uyarısı; ters değilse null.</summary>
        public static string? GiderTersUyarisi(DikeyYuzdeSunumu.Satir s)
        {
            var parca = new[] { (Ad: "cari", s.Cari), (Ad: "önceki", Cari: s.Onceki) }
                .Where(x => s.Gider && x.Cari < 0m)
                .Select(x => $"{x.Ad} dönem {Math.Abs(x.Cari!.Value).ToString("N2", Tr)} alacak bakiyesi").ToList();
            return parca.Count == 0 ? null : $"Ters bakiye: {$"{s.Kod} {s.Ad}".Trim()}, {string.Join("; ", parca)}";
        }

        /// <summary>"(120 − 100) ÷ |100| × 100 = %20"</summary>
        public static string YatayFormul(decimal? cari, decimal? onceki) =>
            YatayYuzde.Hesapla(cari, onceki) is { Yuzde: { } y }
                ? $"({Sayi(cari ?? 0m)} − {Sayi(onceki!.Value)}) ÷ |{Sayi(onceki.Value)}| × 100 = {YuzdeKisa(y)}"
                : (cari ?? 0m) != 0m ? "Önceki dönem 0; yüzde hesaplanmaz, kalem yeni." : "İki dönemde de tutar yok.";

        private static string Sayi(decimal d) =>
            d < 0m ? $"(−{Math.Abs(d).ToString("#,##0.##", Tr)})" : d.ToString("#,##0.##", Tr);

        private static string YuzdeKisa(decimal y) => (y < 0m ? "−%" : "%") + Math.Abs(y).ToString("#,##0.##", Tr);
    }

    /// <summary>Yatay yüzde: (Cari − Önceki) ÷ |Önceki| × 100; önceki 0 ya da boşken cari varsa "Yeni".</summary>
    public readonly record struct YatayYuzde(decimal? Yuzde, bool Yeni)
    {
        public static YatayYuzde Hesapla(decimal? cari, decimal? onceki)
        {
            var c = cari ?? 0m;
            var o = onceki ?? 0m;
            return o == 0m ? new(null, c != 0m) : new((c - o) / Math.Abs(o) * 100m, false);
        }

        public string Metin => Yeni ? "Yeni" : AnalizMetni.Yuzde(Yuzde);
    }
}
