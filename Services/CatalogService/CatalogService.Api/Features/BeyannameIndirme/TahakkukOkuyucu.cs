using System.Globalization;
using System.Text.RegularExpressions;
using CatalogService.Api.Features.Declarations.Services;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler;

namespace CatalogService.Api.Features.BeyannameIndirme
{
    /// <summary>Fişin bir vergi satırı. Takip'e yazılan tutar <see cref="Odenecek"/> (ÖDENECEK OLAN).</summary>
    public sealed record TahakkukSatiri(string Kod, string Ad, decimal Odenecek, DateOnly Vade);

    /// <param name="Neden">Doluysa satırlara güvenilmez ve hiçbiri kullanılmaz.</param>
    /// <param name="Vkn">Okunamadıysa null.</param>
    /// <param name="Donem">Vergilendirme döneminin son ayı, "2026-11".</param>
    public sealed record TahakkukFisi(string? Neden, string? Vkn, string? Donem, string? AnaKod, IReadOnlyList<TahakkukSatiri> Satirlar)
    {
        public bool Okundu => Neden is null;
    }

    /// <summary>
    /// Vergi dairesi tahakkuk fişi (GİB PDF'i). Satır düzeni: <c>kod ad matrah tahakkuk mahsup ödenecek vade</c>.
    /// Ya bütün tablo okunur ve ödenecekler TOPLAM'ı tutar, ya da hiçbir tutar verilmez: eksik okunmuş satır
    /// yanlış tutardan daha zararlıdır.
    /// </summary>
    public static class TahakkukOkuyucu
    {
        /// <summary>Nedenlerden biri ekranda ayrı söylenir: <see cref="GibOzeti.Tutmuyor"/>.</summary>
        public const string ToplamTutmuyor = "satırların toplamı fişteki toplamla tutmuyor";

        private const string Para = @"(\d{1,3}(?:\.\d{3})*,\d{2}|\d+,\d{2})";
        private static readonly Regex Satir = new($@"^(\d{{4}}) (\S.{{0,40}}?) {Para} {Para} {Para} {Para} (\d{{2}}/\d{{2}}/\d{{4}})$");
        private static readonly CultureInfo Tr = new("tr-TR");

        public static TahakkukFisi Oku(byte[] pdf)
        {
            List<string> satirlar;
            try { satirlar = PdfMetni.Satirlar(pdf); }
            catch (Exception) { return Hata("PDF açılamadı"); }   // bozuk ya da şifreli; kütüphanenin istisna türü belirsiz
            return Coz(satirlar);
        }

        /// <summary>Saf; PDF satırlarıyla sınanır.</summary>
        public static TahakkukFisi Coz(IEnumerable<string> ham)
        {
            var s = ham.Select(Sade).Where(x => x.Length > 0).ToList();
            if (s.Count == 0) return Hata("PDF'te okunabilir metin yok");

            var vkn = s.Select(x => Regex.Match(x, @"VERGI KIMLIK NUMARASI\D{0,3}(\d{10,11})(?!\d)")).FirstOrDefault(m => m.Success)?.Groups[1].Value;
            var donem = s.Select(x => Regex.Match(x, @"(?<![\d/])\d{2}/\d{4} ?- ?(0[1-9]|1[0-2])/(20\d{2})(?!\d)")).FirstOrDefault(m => m.Success);
            var ay = donem is null ? null : $"{donem.Groups[2].Value}-{donem.Groups[1].Value}";
            var ana = s.Select(x => Regex.Match(x, @"ANA VERGI KODU (\d{4})(?!\d)")).FirstOrDefault(m => m.Success)?.Groups[1].Value;
            TahakkukFisi Olmadi(string neden) => new(neden, vkn, ay, ana, Array.Empty<TahakkukSatiri>());

            if (!s.Any(x => Regex.IsMatch(x, "TAHAKKUK ?FISI"))) return Olmadi("belge tahakkuk fişi değil");
            var ilk = s.FindIndex(x => Satir.IsMatch(x));
            if (ilk < 0) return Olmadi("vergi satırı bulunamadı");
            var toplamYeri = s.FindIndex(ilk, x => x.StartsWith("TOPLAM ", StringComparison.Ordinal));
            if (toplamYeri < 0) return Olmadi("toplam satırı bulunamadı");
            // Tablodan önce kalmış, kalıba uymayan bir vergi satırı da tabloyu güvenilmez yapar.
            if (s.Take(ilk).Any(x => Regex.IsMatch(x, $@"^\d{{4}} .*{Para}"))) return Olmadi("vergi satırlarından biri okunamadı");

            var satirlar = new List<TahakkukSatiri>();
            foreach (var x in s.Skip(ilk).Take(toplamYeri - ilk))
            {
                var m = Satir.Match(x);
                if (!m.Success || !DateOnly.TryParseExact(m.Groups[7].Value, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var vade))
                    return Olmadi("vergi satırlarından biri okunamadı");
                satirlar.Add(new(m.Groups[1].Value, m.Groups[2].Value, Tutar(m.Groups[6].Value), vade));
            }

            var t = Regex.Match(s[toplamYeri], $"^TOPLAM {Para}$");
            if (!t.Success) return Olmadi("toplam okunamadı");
            if (satirlar.Sum(x => x.Odenecek) != Tutar(t.Groups[1].Value)) return Olmadi(ToplamTutmuyor);
            return new(null, vkn, ay, ana, satirlar);
        }

        private static TahakkukFisi Hata(string neden) => new(neden, null, null, null, Array.Empty<TahakkukSatiri>());
        private static decimal Tutar(string s) => decimal.Parse(s, NumberStyles.Number, Tr);

        /// <summary>Türkçe harfleri sadeleştirir, boşlukları teke indirir; noktalama kalır (tutar ve tarih).</summary>
        internal static string Sade(string s) => Regex.Replace(string.Concat(s.Select(c => char.IsLetter(c) ? BeyannameTuruEsleyici.Normalize(c.ToString()) : c.ToString())), @"\s+", " ").Trim();
    }
}
