using System.Globalization;
using System.Text.RegularExpressions;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler
{
    /// <summary>Her beyannamede bulunan bilgiler. TCKN bu nesneye bile yalnız maskeli girer.</summary>
    public abstract class BeyannameKunyesi
    {
        /// <summary>PDF'te yazan yerel saat.</summary>
        public DateTime? OnayZamani { get; set; }
        public string DonemTipi { get; set; } = string.Empty;
        public int? Yil { get; set; }

        /// <summary>3 aylık belgede çeyreğin son ayı.</summary>
        public int? Ay { get; set; }

        /// <summary>Mükellefin 10 haneli vergi kimlik numarası; yoksa null.</summary>
        public string? Vkn { get; set; }
        public string? MaskeliTckn { get; set; }
        public string Unvan { get; set; } = string.Empty;
    }

    /// <summary>Beyanname okuyucularının ortak metin kuralları. Saf.</summary>
    public static class BeyannameMetni
    {
        public const string OnayYok = "Onay zamanı yok; onaylanmış beyannameyi yükleyin.";
        public const string KimlikYok = "Mükellefin vergi kimlik numarası okunamadı.";

        private static readonly Regex SonTutar = new(@"(?:^|\s)(-?(?:\d{1,3}(?:\.\d{3})+|\d+),\d{2})$", RegexOptions.Compiled);
        private static readonly Regex SayfaNo = new(@"^\d+ ?/ ?\d+$", RegexOptions.Compiled);
        private static readonly Regex Onay = new(@"ONAY ZAMANI ?: ?(\d{2})[./](\d{2})[./](\d{4}) (?:- )?(\d{2}):(\d{2})(?::(\d{2}))?", RegexOptions.Compiled);
        private static readonly Regex Bosluk = new(@"\s+", RegexOptions.Compiled);
        private static readonly Regex KimlikNo = new(@"(?<!\d)\d{10,11}$", RegexOptions.Compiled);

        private static readonly string[] SadeAylar = BordroIcmalExcelParser.AyAdlari.Select(SadeMetin.Yap).ToArray();

        /// <summary>Boş satır ve sayfa numaraları atılmış satırlar: özgün hali ve karşılaştırma hali.</summary>
        public static List<(string Ham, string Sade)> Satirlar(IReadOnlyList<string> metin) =>
            metin.Select(m => (Ham: Bosluk.Replace(m, " ").Trim(), Sade: Bosluk.Replace(SadeMetin.Yap(m), " ").Trim()))
                .Where(s => s.Sade.Length > 0 && !SayfaNo.IsMatch(s.Sade)).ToList();

        /// <summary>Satırın sonundaki tutar ve ondan önceki etiket.</summary>
        public static bool TutarAl(string sade, out decimal tutar, out string etiket)
        {
            var m = SonTutar.Match(sade);
            tutar = 0m;
            etiket = m.Success ? sade[..m.Index].Trim() : sade;
            return m.Success && decimal.TryParse(m.Groups[1].Value.Replace(".", string.Empty).Replace(',', '.'),
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out tutar);
        }

        public static DateTime? OnayZamani(string sadeMetin) =>
            Onay.Match(sadeMetin) is { Success: true } o && DateTime.TryParseExact(
                $"{o.Groups[1]}.{o.Groups[2]}.{o.Groups[3]} {o.Groups[4]}:{o.Groups[5]}:{(o.Groups[6].Success ? o.Groups[6].Value : "00")}",
                "dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var onay) ? onay : null;

        /// <summary>1-12; ay adı değilse null.</summary>
        public static int? AyNo(string sadeAy) => Array.IndexOf(SadeAylar, sadeAy) is >= 0 and var ay ? ay + 1 : null;

        /// <summary>"Vergi Kimlik …" ya da "T.C. Kimlik …" satırıysa numarayı yazar.</summary>
        public static bool KimlikOku(BeyannameKunyesi b, string sade)
        {
            if (!sade.StartsWith("VERGI KIMLIK", StringComparison.Ordinal) && !sade.StartsWith("T.C. KIMLIK", StringComparison.Ordinal)
                && !sade.StartsWith("TC KIMLIK", StringComparison.Ordinal)) return false;
            var no = KimlikNo.Match(sade).Value;
            if (no.Length == 10) b.Vkn ??= no;
            else if (no.Length == 11) b.MaskeliTckn ??= KimlikMaskesi.Uygula(no);
            return true;
        }
    }
}
