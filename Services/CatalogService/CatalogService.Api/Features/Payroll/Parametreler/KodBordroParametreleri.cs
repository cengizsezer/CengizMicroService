namespace CatalogService.Api.Features.Payroll.Parametreler
{
    /// <summary>
    /// Hesapta kullanılan onaylı değerler. 2024 ve 2025 dondurulmuş: 2026'da gelen kurallara (SGDP işveren,
    /// yol/yemek, teşvik ücret sınırı) ait anahtarlar bilerek yok, teşvik oranları eski strateji sınıflarında.
    /// 2023'te yalnız kâr dağıtımı karşılaştırması var.
    /// </summary>
    public static class KodBordroParametreleri
    {
        private static readonly Dictionary<string, decimal> Yil2026 = new()
        {
            ["au"] = 33030m, ["kat"] = 9m, // 33.030 × 9 = 297.270

            ["sgkI"] = 14m, ["ispI"] = 1m, ["sgdpI"] = 7.5m, ["sgdpIsp"] = 0m, ["bes"] = 3m, ["dv"] = 0.759m,

            ["d1"] = 190000m, ["o1"] = 15m, ["d2"] = 400000m, ["o2"] = 20m, ["d3"] = 1500000m, ["o3"] = 27m,
            ["d4"] = 5300000m, ["o4"] = 35m, ["o5"] = 40m,

            // 7566 sayılı Kanun: MYÖ %11→%12, KVSK %2→%2,25. SGDP %22,5 (+ KVSK = %24,75).
            ["myo"] = 12m, ["gss"] = 7.5m, ["kvsk"] = 2.25m, ["ispV"] = 2m, ["sgdpV"] = 22.5m,

            ["e1"] = 12000m, ["e2"] = 7000m, ["e3"] = 3000m,

            // Yemek GV/DV: kart/çek 330 (KDV dahil), nakit 300. SGK: 300 (7577 s. Kanun, SGK Genelgesi 2026/12).
            // Yol: kart/bilet/akbil 158; nakitte istisna yok.
            ["ykg"] = 330m, ["yks"] = 300m, ["yng"] = 300m, ["yns"] = 300m,
            ["lkg"] = 158m, ["lks"] = 158m, ["lng"] = 0m, ["lns"] = 0m,

            ["a05510"] = 1m, ["tes"] = 2m, ["tesI"] = 5m,
            ["a04691"] = 1m, ["s04691"] = 50m,
            ["a05746"] = 1m, ["s05746"] = 50m,
            ["aTEKMER"] = 1m, ["sTEKMER"] = 50m,
            ["a14857"] = 1m, ["s14857"] = 100m,
            ["a06111"] = 1m, ["s06111"] = 100m,
            ["a15921"] = 1m, ["s15921"] = 100m, ["kv1"] = 1m,
            ["aYATIRIM"] = 1m, ["s16322"] = 100m, ["s26322"] = 100m,
            ["a03294"] = 1m, ["s03294"] = 100m,
            ["a02828"] = 1m, ["s02828"] = 100m,
            ["a05225"] = 1m, ["k50"] = 50m, ["k25"] = 25m,
            ["aTURIZM"] = 1m, ["tur"] = 116.67m, ["turB"] = 5m, ["turS"] = 12m,
            ["aISG"] = 1m, ["aMANUEL"] = 1m,

            // 7555 s. Kanun: teşvik, asgari ücret × 40'a kadar olan ücrete.
            ["g4691"] = 100m, ["gDok"] = 95m, ["gYl"] = 90m, ["gDig"] = 80m, ["kat40"] = 40m,
        };

        private static readonly Dictionary<string, decimal> Yil2025 = new()
        {
            ["au"] = 26005.50m, ["kat"] = 7.5m, // ≈ 195.041,25 (resmî tavan 195.041,40)
            ["sgkI"] = 14m, ["ispI"] = 1m, ["sgdpI"] = 7.5m, ["sgdpIsp"] = 0m, ["bes"] = 3m, ["dv"] = 0.759m,
            ["d1"] = 158000m, ["o1"] = 15m, ["d2"] = 330000m, ["o2"] = 20m, ["d3"] = 1200000m, ["o3"] = 27m,
            ["d4"] = 4300000m, ["o4"] = 35m, ["o5"] = 40m,
            ["myo"] = 11m, ["gss"] = 7.5m, ["kvsk"] = 2m, ["ispV"] = 2m,
            ["e1"] = 9900m, ["e2"] = 5700m, ["e3"] = 2400m,
            ["tes"] = 2m, ["tesI"] = 5m,
            ["g4691"] = 100m, ["gDok"] = 95m, ["gYl"] = 90m, ["gDig"] = 80m,
        };

        private static readonly Dictionary<string, decimal> Yil2024 = new()
        {
            ["au"] = 20002.50m, ["kat"] = 7.5m, // ≈ 150.018,75 (resmî tavan 150.018,90)
            ["sgkI"] = 14m, ["ispI"] = 1m, ["sgdpI"] = 7.5m, ["sgdpIsp"] = 0m, ["bes"] = 3m, ["dv"] = 0.759m,
            ["d1"] = 110000m, ["o1"] = 15m, ["d2"] = 230000m, ["o2"] = 20m, ["d3"] = 870000m, ["o3"] = 27m,
            ["d4"] = 3000000m, ["o4"] = 35m, ["o5"] = 40m,
            ["myo"] = 11m, ["gss"] = 7.5m, ["kvsk"] = 2m, ["ispV"] = 2m,
            ["e1"] = 6900m, ["e2"] = 4000m, ["e3"] = 1700m,
            ["tes"] = 2m, ["tesI"] = 5m,
            ["g4691"] = 100m, ["gDok"] = 95m, ["gYl"] = 90m, ["gDig"] = 80m,
        };

        public static readonly IReadOnlyDictionary<int, BordroParametreSeti> Tumu = new Dictionary<int, BordroParametreSeti>
        {
            [2023] = new(2023, KarDagitimi(new(), beyanSiniri: 1900000m)),
            [2024] = new(2024, KarDagitimi(Yil2024, beyanSiniri: 3000000m)),
            [2025] = new(2025, KarDagitimi(Yil2025, beyanSiniri: 4300000m)),
            [2026] = new(2026, KarDagitimi(Yil2026, beyanSiniri: 5300000m)),
        };

        /// <summary>
        /// Yıllara göre yalnız beyan sınırı değişiyor; 2023-2025 de 2026'nın ücret dışı tarifesiyle hesaplanır
        /// (bugünkü davranış, bilerek korunuyor).
        /// </summary>
        private static Dictionary<string, decimal> KarDagitimi(Dictionary<string, decimal> d, decimal beyanSiniri)
        {
            d["gec"] = 25m; d["ist"] = 50m; d["bey"] = beyanSiniri;
            d["x1"] = 190000m; d["w1"] = 15m; d["x2"] = 400000m; d["w2"] = 20m; d["x3"] = 1000000m; d["w3"] = 27m;
            d["x4"] = 5300000m; d["w4"] = 35m; d["w5"] = 40m;
            d["st1"] = 5m; d["st2"] = 10m; d["st3"] = 15m;
            return d;
        }
    }
}
