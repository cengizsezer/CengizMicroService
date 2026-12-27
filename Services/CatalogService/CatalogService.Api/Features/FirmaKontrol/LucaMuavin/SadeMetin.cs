using System.Globalization;
using System.Text;

namespace CatalogService.Api.Features.FirmaKontrol.LucaMuavin
{
    /// <summary>Türkçe harf ve büyük/küçük farkını kaldıran karşılaştırma metni; unvan benzerliği de burada.</summary>
    public static class SadeMetin
    {
        /// <summary>"Açılış Fişi" → "ACILIS FISI".</summary>
        public static string Yap(string? metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return string.Empty;
            var sb = new StringBuilder(metin.Length);
            foreach (var c in metin.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c == 'ı' ? 'I' : char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }

        public static bool Gecer(string? metin, params string[] sadeParcalar)
        {
            var s = Yap(metin);
            return sadeParcalar.Any(p => s.Contains(p, StringComparison.Ordinal));
        }

        private static readonly HashSet<string> GenelSozcukler = new(StringComparer.Ordinal)
        {
            "A", "S", "AS", "ANONIM", "SIRKETI", "SIRKET", "SIR", "STI", "LTD", "LIMITED", "VE", "SAN", "SANAYI", "SANAYII", "TIC", "TICARET"
        };

        /// <summary>
        /// Dosyadaki unvan firmanınkine benziyor mu. Şirket türü sözcükleri sayılmaz. İlk ayırt edici sözcük aynı
        /// olmalı ve kısa olanın sözcüklerinin en az yarısı ötekinde geçmeli. Boş unvan benzemez (onay istenir).
        /// </summary>
        public static bool UnvanBenzer(string? dosyaUnvani, params string?[] firmaAdlari)
        {
            var dosya = Sozcukler(dosyaUnvani);
            return dosya.Count > 0 && firmaAdlari.Any(a =>
            {
                var firma = Sozcukler(a);
                if (firma.Count == 0 || firma[0] != dosya[0]) return false;
                var ortak = firma.Intersect(dosya, StringComparer.Ordinal).Count();
                return ortak * 2 >= Math.Min(firma.Count, dosya.Count);
            });
        }

        private static List<string> Sozcukler(string? unvan) =>
            new string(Yap(unvan).Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(s => !GenelSozcukler.Contains(s))
                .Distinct(StringComparer.Ordinal)
                .ToList();
    }
}
