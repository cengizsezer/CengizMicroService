using WebApp.Application.Services.Interfaces;
using WebApp.Domain.Models.FirmaKontrol;

namespace WebApp.Application.Services.Analiz
{
    /// <summary>
    /// Analiz sayfalarının ortak girdisi: Raporlar'da yüklü mizanın kendisi. Analiz ayrı veri tutmaz.
    /// </summary>
    public sealed class AnalizVerisi
    {
        private static readonly IReadOnlyDictionary<string, decimal?> Bos =
            new Dictionary<string, decimal?>(StringComparer.OrdinalIgnoreCase);

        public required HesapPlani Mizan { get; init; }
        public IReadOnlyDictionary<string, decimal?> HamCari { get; init; } = Bos;
        public IReadOnlyDictionary<string, decimal?> HamOnceki { get; init; } = Bos;
        public IReadOnlyDictionary<string, string> Adlar { get; init; } = new Dictionary<string, string>();
        public IReadOnlyList<HesapDugumu> AgacCari { get; init; } = Array.Empty<HesapDugumu>();
        public IReadOnlyList<HesapDugumu> AgacOnceki { get; init; } = Array.Empty<HesapDugumu>();

        /// <summary>Mizanda 691 yokken gelir tablosuna yazılan vergi (Raporlar ile aynı hesap; yalnız cari dönem).</summary>
        public decimal? HesaplananVergi691 { get; init; }

        public DateTime? CariYuklenme { get; init; }
        public DateTime? OncekiYuklenme { get; init; }

        /// <summary>Servise ulaşılamadı; "mizan yok" ile karıştırılmaz.</summary>
        public bool Ulasilamadi { get; init; }

        public bool CariVar => HamCari.Count > 0;
        public bool OncekiVar => HamOnceki.Count > 0;

        public IReadOnlyDictionary<string, decimal?> Ham(Donem donem) => donem == Donem.Cari ? HamCari : HamOnceki;
        public IReadOnlyList<HesapDugumu> Agac(Donem donem) => donem == Donem.Cari ? AgacCari : AgacOnceki;

        /// <summary>
        /// Tutarın mizanda gerçekten durduğu hesap: 6'lı gider boşken 7'li karşılığı ("632" → "770").
        /// Kural <see cref="GelirTablosuCalculator"/>'daki ile aynıdır.
        /// </summary>
        public string KaynakKod(string kod, Donem donem)
        {
            var ham = Ham(donem);
            return !(ham.TryGetValue(kod, out var v) && v.HasValue)
                   && GelirTablosuCalculator.YansitmaMap.TryGetValue(kod, out var yansitma)
                   && ham.TryGetValue(yansitma, out var y) && y.HasValue
                ? yansitma
                : kod;
        }

        /// <summary>Firmanın aktif dönemdeki mizanını, Raporlar'ın okuduğu servisten okur.</summary>
        public static async Task<AnalizVerisi> YukleAsync(IFirmaKontrolService servis, int firmaId)
        {
            var mizan = await servis.GetMizanAsync(firmaId);

            // Yükleme hatasını "mizan yok"tan yalnız bu çağrı ayırır.
            var agacCari = await servis.GetHesapAgaciSonucuAsync(firmaId, Donem.Cari);
            if (agacCari.Durum == HesapAgaciDurumu.Ulasilamadi)
                return new AnalizVerisi { Mizan = mizan, Ulasilamadi = true };

            var hamCari = await servis.GetRawMizanValuesAsync(firmaId, Donem.Cari);
            var hamOnceki = await servis.GetRawMizanValuesAsync(firmaId, Donem.Onceki);
            var vergi = await servis.GetVergiBilgisiAsync(firmaId);
            var (_, donemKari) = GelirTablosuCalculator.GetDonemKari(
                GelirTablosuCalculator.Compute(mizan.GelirTablosu, hamCari, hamOnceki));
            var (onceki, cari) = await servis.GetMizanYuklenmeTarihleriAsync(firmaId);

            return new AnalizVerisi
            {
                Mizan = mizan,
                HamCari = hamCari,
                HamOnceki = hamOnceki,
                Adlar = await servis.GetRawMizanAdlarAsync(firmaId),
                AgacCari = agacCari.Dugumler,
                AgacOnceki = await servis.GetHesapAgaciAsync(firmaId, Donem.Onceki),
                HesaplananVergi691 = VergiHesabiHelper.HesaplananVergi691Kardan(donemKari, vergi),
                CariYuklenme = cari,
                OncekiYuklenme = onceki
            };
        }
    }
}
