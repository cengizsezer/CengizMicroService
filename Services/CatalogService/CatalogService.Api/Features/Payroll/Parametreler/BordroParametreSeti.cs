using System.Globalization;

namespace CatalogService.Api.Features.Payroll.Parametreler
{
    /// <summary>
    /// Bir yılın bordro parametreleri — hesabın ve parametre ekranının okuduğu tek kaynak. Değerler ekranda
    /// yazıldığı gibidir: %14 için 14 (<see cref="Oran"/> 0,14 verir). Değişmez; farklı değer
    /// <see cref="Ile"/> ile yeni set üretir.
    /// </summary>
    public sealed class BordroParametreSeti
    {
        private readonly IReadOnlyDictionary<string, decimal> _degerler;

        public BordroParametreSeti(int yil, IReadOnlyDictionary<string, decimal> degerler)
        {
            var yabanci = degerler.Keys.Where(k => BordroParametreAlanlari.Bul(k) is null).ToList();
            if (yabanci.Count > 0)
                throw new ArgumentException("Tanımsız bordro parametresi: " + string.Join(", ", yabanci), nameof(degerler));
            Yil = yil;
            _degerler = degerler;
        }

        public int Yil { get; }
        public IReadOnlyDictionary<string, decimal> Degerler => _degerler;

        /// <summary>Bordro hesaplanabilir mi (2023'te yalnız kâr dağıtımı değerleri var).</summary>
        public bool BordroVar => _degerler.ContainsKey("au");

        public decimal? Bul(string anahtar) => _degerler.TryGetValue(anahtar, out var v) ? v : null;

        public decimal this[string anahtar] =>
            Bul(anahtar) ?? throw new InvalidOperationException($"{Yil} bordro parametresi eksik: {anahtar}");

        /// <summary>Yüzde ya da puanı çarpana çevirir: 14 → 0,14.</summary>
        public decimal Oran(string anahtar) => this[anahtar] / 100m;

        public decimal? OranBul(string anahtar) => Bul(anahtar) / 100m;

        /// <summary>"%50" gibi ekran/çıktı yazısı.</summary>
        public string Yuzde(string anahtar) => "%" + this[anahtar].ToString("0.####", Tr);

        public BordroParametreSeti Ile(string anahtar, decimal deger) =>
            new(Yil, new Dictionary<string, decimal>(_degerler) { [anahtar] = deger });

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    }

    /// <summary>Hesabın parametreyi aldığı kapı. Taslak değerler buradan ASLA geçmez.</summary>
    public interface IBordroParametreKaynagi
    {
        /// <summary>Yıl hesaba açık değilse null.</summary>
        BordroParametreSeti? Bul(int yil);
        IReadOnlyList<int> Yillar { get; }
    }

    /// <summary>Koddaki, onaylı değerler. Şimdilik tek kaynak.</summary>
    public sealed class KodBordroParametreKaynagi : IBordroParametreKaynagi
    {
        public static readonly KodBordroParametreKaynagi Ornek = new();
        public BordroParametreSeti? Bul(int yil) => KodBordroParametreleri.Tumu.GetValueOrDefault(yil);
        public IReadOnlyList<int> Yillar { get; } = KodBordroParametreleri.Tumu.Keys.OrderBy(x => x).ToList();
    }

    public static class BordroYilMesaji
    {
        public static string HesapYok(int yil) =>
            $"{yil} yılının bordro değerleri henüz onaylanmadı. Bu yıl için hesap yapılmıyor; lütfen başka bir yıl seçin.";
    }
}
