using System.Globalization;
using System.Text.RegularExpressions;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler;

namespace CatalogService.Api.Features.BeyannameIndirme
{
    public sealed record SgkFisTutari(decimal? Tutar, DateOnly? Vade, string? Neden);

    /// <summary>
    /// SGK tahakkuk fişinin ödenecek tutarı ve varsa son ödeme tarihi. Fişte sırayla toplam prim, kanun indirimi, net prim,
    /// işsizlik ve "ÖDENECEK NET TUTAR" yazar; yalnız sonuncusu alınır. Birden çok farklı değer varsa tutar verilmez.
    /// 5510 fişinde son ödeme tarihi YAZMAZ; vade boş kalır, hesaplanmaz.
    /// </summary>
    public static class SgkFisOkuyucu
    {
        private static readonly Regex Odenecek = new(@"^(?:(?:KISI|GUN) SAYISI ?: ?\d+ )*(?:ODENECEK (?:NET |TOPLAM )?TUTAR|TOPLAM ODENECEK(?: TUTAR)?) ?:? ?(\d{1,3}(?:\.\d{3})*,\d{2}|\d+,\d{2})(?: TL)?$");
        private static readonly Regex SonOdeme = new(@"^SON ODEME TARIHI ?:? ?(\d{2})[./](\d{2})[./](20\d{2})$");

        public static SgkFisTutari Oku(byte[] pdf)
        {
            List<string> satirlar;
            try { satirlar = PdfMetni.Satirlar(pdf); }
            catch (Exception) { return new(null, null, "PDF açılamadı"); }   // bozuk ya da şifreli; kütüphanenin istisna türü belirsiz
            return Coz(satirlar);
        }

        /// <summary>Saf; PDF satırlarıyla sınanır.</summary>
        public static SgkFisTutari Coz(IEnumerable<string> ham)
        {
            var s = ham.Select(TahakkukOkuyucu.Sade).ToList();
            var tutarlar = s.Select(x => Odenecek.Match(x)).Where(m => m.Success).Select(m => decimal.Parse(m.Groups[1].Value, NumberStyles.Number, CultureInfo.GetCultureInfo("tr-TR"))).Distinct().ToList();
            var vadeler = s.Select(x => SonOdeme.Match(x)).Where(m => m.Success)
                .Select(m => DateOnly.TryParseExact($"{m.Groups[3].Value}-{m.Groups[2].Value}-{m.Groups[1].Value}", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateOnly?)null).Distinct().ToList();
            return new(tutarlar.Count == 1 ? tutarlar[0] : null, vadeler.Count == 1 ? vadeler[0] : null,
                tutarlar.Count switch { 0 => "ödenecek tutar satırı bulunamadı", 1 => null, _ => "birden çok farklı ödenecek tutar var" });
        }
    }
}
