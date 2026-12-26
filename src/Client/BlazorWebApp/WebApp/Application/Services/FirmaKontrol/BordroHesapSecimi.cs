using WebApp.Domain.Models.FirmaKontrol;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>
    /// Bordro hesap eşleştirmesinde bir bölümün kodları. Ana hesap ile alt hesabı birlikte tutulmaz:
    /// 770, 770 01'i zaten içerir; ikisi birlikte seçilirse aynı tutar iki kez toplanır.
    /// </summary>
    public static class BordroHesapSecimi
    {
        /// <summary>Sunucudaki MizanBakiyeOkuyucu.Normalize ile aynı: ".", "-", boşluk eşdeğer ("360.01" → "360 01").</summary>
        public static string Normalize(string? kod) =>
            string.Join(' ', (kod ?? string.Empty)
                .Split(new[] { '.', ' ', '-', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .ToUpperInvariant();

        /// <summary>
        /// Kodu ekler; aynı koldaki üst ve alt hesapları listeden çıkarıp döner. Kod boşsa ya da zaten varsa liste değişmez.
        /// </summary>
        public static IReadOnlyList<string> Ekle(List<string> kodlar, string? kod)
        {
            var yeni = Normalize(kod);
            if (yeni.Length == 0 || kodlar.Any(k => Normalize(k) == yeni)) return Array.Empty<string>();

            var kalkan = kodlar.Where(k => AyniKolda(Normalize(k), yeni)).ToList();
            kodlar.RemoveAll(kalkan.Contains);
            kodlar.Add(yeni);
            return kalkan;
        }

        /// <summary>Birlikte duran üst-alt çiftleri (kural gelmeden önce kaydedilmiş eşlemelerde olabilir).</summary>
        public static IReadOnlyList<(string Ust, string Alt)> Cakismalar(IReadOnlyList<string> kodlar) =>
            (from ust in kodlar
             from alt in kodlar
             where AltindaMi(Normalize(alt), Normalize(ust))
             select (ust, alt)).ToList();

        private static bool AyniKolda(string a, string b) => AltindaMi(a, b) || AltindaMi(b, a);

        private static bool AltindaMi(string alt, string ust) => ust.Length > 0 && alt.StartsWith(ust + " ", StringComparison.Ordinal);

        /// <summary>
        /// Normalize kod → ad ve bakiye (borç − alacak). Mutabakatın sunucuda okuduğu yerlerle aynı:
        /// üç haneli hesap mizan satırından, alt hesap kırılım ağacından.
        /// </summary>
        public static IReadOnlyDictionary<string, (string Ad, decimal Bakiye)> HesapDizini(
            IReadOnlyDictionary<string, decimal?> ham,
            IReadOnlyDictionary<string, string> adlar,
            IEnumerable<HesapDugumu> agac)
        {
            var dizin = new Dictionary<string, (string, decimal)>(StringComparer.Ordinal);
            foreach (var (kod, bakiye) in ham)
                if (bakiye is { } b)
                    dizin[Normalize(kod)] = (adlar.TryGetValue(kod, out var ad) ? ad : string.Empty, b);

            foreach (var d in agac.Where(d => d.Seviye > 1))
                dizin.TryAdd(Normalize(d.Kod), (d.Ad, d.Bakiye));

            return dizin;
        }
    }
}
