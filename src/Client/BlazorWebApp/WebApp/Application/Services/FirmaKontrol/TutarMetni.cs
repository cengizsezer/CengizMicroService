using System.Globalization;
using System.Text.RegularExpressions;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>Elle yazılan Türkçe tutar: "1.234.567,89", "1234567,89", "-50".</summary>
    public static class TutarMetni
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        // "1305.94" bilerek reddedilir: tr-TR ayrıştırıcısı onu sessizce 130594 okurdu.
        private static readonly Regex Bicim = new(@"^-?(\d{1,3}(\.\d{3})+|\d+)(,\d{1,2})?$");

        public static string Yaz(decimal? tutar) => tutar is { } t ? t.ToString("N2", Tr) : string.Empty;

        /// <summary>Boş metin geçerlidir ve null verir (giriş silinir).</summary>
        public static bool Coz(string? metin, out decimal? tutar)
        {
            tutar = null;
            var m = (metin ?? string.Empty).Trim().Replace('−', '-');
            if (m.Length == 0) return true;
            if (!Bicim.IsMatch(m) || !decimal.TryParse(m, NumberStyles.Number, Tr, out var t)) return false;
            tutar = t;
            return true;
        }
    }
}
