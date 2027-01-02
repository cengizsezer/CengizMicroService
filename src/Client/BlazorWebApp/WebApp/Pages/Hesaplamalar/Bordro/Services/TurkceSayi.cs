using System.Globalization;
using System.Text.RegularExpressions;
using WebApp.Pages.Hesaplamalar.Bordro.Model;

namespace WebApp.Pages.Hesaplamalar.Bordro.Services
{
    /// <summary>
    /// Elle yazılan değeri okur: nokta binlik, virgül ondalık. "42.966,00", "42966", "%14", "14,5". "14.5" ya da
    /// "42,966.00" gibi iki türlü okunabilecek yazım tahmin edilmez, reddedilir.
    /// </summary>
    public static partial class TurkceSayi
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        [GeneratedRegex(@"^(\d+|[1-9]\d{0,2}(\.\d{3})+)(,\d+)?$")]
        private static partial Regex Bicim();

        /// <returns>Boş metinde ikisi de null.</returns>
        public static (decimal? Deger, string? Hata) Oku(string? metin, BordroParametreBirimi birim)
        {
            var s = Regex.Replace(metin ?? "", @"\s", "");
            if (s.Length == 0) return (null, null);

            if (birim == BordroParametreBirimi.Tutar)
                s = Regex.Replace(s, "^₺|(₺|TL)$", "", RegexOptions.IgnoreCase);
            else if (birim == BordroParametreBirimi.Oran && s.Count(c => c == '%') == 1)
                s = s.Trim('%');

            if (birim != BordroParametreBirimi.Tutar && s.Contains('.'))
                return (null, "Ondalık için virgül kullanın (14,5).");
            if (!Bicim().IsMatch(s))
                return (null, birim == BordroParametreBirimi.Tutar ? "Tutarı 42.966,00 biçiminde yazın." : "Sayıyı 14 ya da 14,5 biçiminde yazın.");
            return decimal.TryParse(s.Replace(".", ""), NumberStyles.AllowDecimalPoint, Tr, out var v) ? (v, null) : (null, "Sayı çok uzun.");
        }

        public static string Yaz(decimal v, BordroParametreBirimi birim) => birim switch
        {
            BordroParametreBirimi.Tutar => v.ToString("N2", Tr),
            BordroParametreBirimi.VarYok => v == 1 ? "Var" : "Yok",
            BordroParametreBirimi.Ay when v is >= 1 and <= 12 => Tr.DateTimeFormat.GetMonthName((int)v),
            _ => v.ToString("0.####", Tr)
        };

        /// <summary>Birimiyle: "42.966,00 TL", "%14", "2 puan", "9 kat".</summary>
        public static string YazBirimli(decimal v, BordroParametreBirimi birim) => birim switch
        {
            BordroParametreBirimi.Tutar => Yaz(v, birim) + " TL",
            BordroParametreBirimi.Oran => "%" + Yaz(v, birim),
            BordroParametreBirimi.Puan => Yaz(v, birim) + " puan",
            BordroParametreBirimi.Kat => Yaz(v, birim) + " kat",
            _ => Yaz(v, birim)
        };
    }
}
