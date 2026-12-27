namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler
{
    /// <summary>
    /// Beyannamenin kendi (maktu) damga vergisi. Belgede yazmaz. YENİ YIL GELİNCE YALNIZ <see cref="Tarife"/>'YE SATIR EKLENİR.
    /// Yıl, beyannamenin dönemi değil VERİLDİĞİ yıldır: Aralık 2026 beyanı Ocak 2027'de verilir, 2027 tutarını kullanır.
    /// </summary>
    public static class BeyannameDamgasi
    {
        private static readonly SortedDictionary<int, (decimal Muhsgk, decimal PrimsizMuhtasar)> Tarife = new()
        {
            [2026] = (939.70m, 791.00m),
        };

        /// <summary>null: o yılın tutarı tanımlı değil.</summary>
        public static decimal? Tutar(DateTime onayZamani, bool primBolumuVar) =>
            Tarife.TryGetValue(onayZamani.Year, out var t) ? primBolumuVar ? t.Muhsgk : t.PrimsizMuhtasar : null;

        /// <summary>
        /// Tutarı tanımsız yılda bir fazlalığın bu damga olabilmesi için üst sınır (bilinen en yüksek tutarın iki katı).
        /// Tutar tahmini DEĞİLDİR; yalnız bundan büyük farkların kırmızı kalmasını sağlar.
        /// </summary>
        public static decimal TanimsizYilSiniri => Tarife.Values.Max(t => t.Muhsgk) * 2;
    }
}
