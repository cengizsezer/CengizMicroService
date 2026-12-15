using CatalogService.Api.Features.FirmaKontrol.Domain;
using CatalogService.Api.Features.FirmaKontrol.Dtos;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    /// <summary>
    /// Kayıtlı mizandan kodla bakiye okur. Saf; DB'ye bağlı değildir, satırları ve ağaç
    /// düğümlerini çağıran verir (TEK bir dönemin, ör. Cari).
    ///
    /// Üç haneli ana hesap <see cref="FirmaKontrolMizanSatir"/>'dan, alt kırılım
    /// <see cref="MizanHamDugumDto"/> ağacından okunur (ağaçtaki üç haneli kökler kullanılmaz).
    /// Bakiye mizandaki gibi döner: borç − alacak. Bulunamayan kod null'dur, 0 değil.
    /// </summary>
    public static class MizanBakiyeOkuyucu
    {
        private static readonly char[] Ayiricilar = { '.', ' ', '-', '\t' };

        /// <summary>"360.01" / "360 01" / "360-01" → "360 01". Harfler büyük harfe çevrilir.</summary>
        public static string Normalize(string? kod)
        {
            if (string.IsNullOrWhiteSpace(kod)) return string.Empty;
            var parcalar = kod.Split(Ayiricilar, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return string.Join(' ', parcalar).ToUpperInvariant();
        }

        /// <summary>Normalize edilmiş kod üç haneli ana hesap mı ("361" evet, "360 01" hayır).</summary>
        public static bool AnaHesapMi(string normalKod) =>
            normalKod.Length == 3 && normalKod.All(char.IsAsciiDigit);

        /// <summary>
        /// Mizanı bir kez indeksler, kodla bakiye döndüren bir okuma işlevi verir.
        /// Aynı (normalize) kod iki kez geçiyorsa hata fırlatır: büyük ihtimalle iki dönem
        /// birlikte verilmiştir; sessizce birini seçmek yanlış bakiye okutur.
        /// </summary>
        public static Func<string, decimal?> Olustur(
            IEnumerable<FirmaKontrolMizanSatir> satirlar,
            IEnumerable<MizanHamDugumDto> dugumler)
        {
            ArgumentNullException.ThrowIfNull(satirlar);
            ArgumentNullException.ThrowIfNull(dugumler);

            var anaHesaplar = new Dictionary<string, decimal?>(StringComparer.Ordinal);
            foreach (var s in satirlar)
            {
                var kod = Normalize(s.Kod);
                if (!AnaHesapMi(kod)) continue;
                if (!anaHesaplar.TryAdd(kod, s.Bakiye))
                    throw new InvalidOperationException(
                        $"Mizan satırlarında '{kod}' birden fazla kez var; tek bir dönemin satırları verilmeli.");
            }

            var altKirilimlar = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var d in dugumler)
            {
                var kod = Normalize(d.Kod);
                if (kod.Length == 0 || AnaHesapMi(kod)) continue;
                if (!altKirilimlar.TryAdd(kod, d.Bakiye))
                    throw new InvalidOperationException(
                        $"Mizan ağacında '{kod}' birden fazla kez var; tek bir dönemin ağacı verilmeli.");
            }

            return kod =>
            {
                var n = Normalize(kod);
                if (AnaHesapMi(n))
                    return anaHesaplar.TryGetValue(n, out var b) ? b : null;
                return altKirilimlar.TryGetValue(n, out var a) ? a : null;
            };
        }

        /// <summary>Tek kod için kısayol; çok kod okunacaksa <see cref="Olustur"/> kullanın.</summary>
        public static decimal? Oku(
            IEnumerable<FirmaKontrolMizanSatir> satirlar,
            IEnumerable<MizanHamDugumDto> dugumler,
            string kod) => Olustur(satirlar, dugumler)(kod);
    }
}
