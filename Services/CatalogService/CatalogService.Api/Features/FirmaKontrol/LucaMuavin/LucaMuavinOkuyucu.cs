using System.Globalization;
using System.Text.RegularExpressions;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Models;
using NPOI.SS.UserModel;

namespace CatalogService.Api.Features.FirmaKontrol.LucaMuavin
{
    /// <summary>
    /// Luca "Muavin Defter" Excel'ini okur (.xlsx/.xls). Saf; DB bilmez.
    /// Hesap başlığı ("740.01.001 Esas Ücretler"), altında sütun başlıkları, altında hareketler. Sütunlar başlık
    /// ADIYLA bulunur. BAKİYE sütunu Luca'da hep 0 geldiği için okunmaz.
    /// </summary>
    public static class LucaMuavinOkuyucu
    {
        public const string BicimHatasi =
            "Dosya Luca muavin defteri olarak okunamadı (hesap başlığı altında TARİH, FİŞ NO, AÇIKLAMA, BORÇ, ALACAK sütunları bekleniyor).";

        private static readonly Regex HesapBasligi = new(@"^(\d{3}(?:\.[^\s.]+)*(?:(?<=^\d{3})(?: \d{1,3})+(?= ))?)(?:\s+(.*))?$", RegexOptions.Compiled);

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly string[] TarihBicimleri = ["d.M.yyyy", "d/M/yyyy", "d-M-yyyy", "yyyy-M-d"];

        private sealed record Sutunlar(int Tarih, int FisNo, int Aciklama, int Borc, int Alacak);

        /// <param name="yil">Seçili yıl; başka yıla ait dosya reddedilir.</param>
        public static MuavinOkumaSonucu Oku(Stream dosya, int yil)
        {
            ArgumentNullException.ThrowIfNull(dosya);

            IWorkbook wb;
            try
            {
                wb = WorkbookFactory.Create(dosya);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return Hata("Dosya açılamadı; bozuk ya da Excel dosyası değil.");
            }

            using (wb)
            {
                return wb.NumberOfSheets == 0 ? Hata(BicimHatasi) : SayfaOku(wb.GetSheetAt(0), yil);
            }
        }

        private static MuavinOkumaSonucu SayfaOku(ISheet sayfa, int yil)
        {
            var hatalar = new List<string>();
            var satirlar = new List<MuavinSatiri>();
            var hesaplar = new HashSet<string>(StringComparer.Ordinal);
            var unvan = string.Empty;
            string? kod = null, ad = null, adayKod = null, adayAd = null;
            Sutunlar? sutun = null;

            for (var i = sayfa.FirstRowNum; i <= sayfa.LastRowNum; i++)
            {
                var satir = sayfa.GetRow(i);
                if (satir is null) continue;

                if (BaslikBul(satir) is { } s)
                {
                    if (adayKod is null && kod is null) return Hata(BicimHatasi);
                    sutun = s;
                    if (adayKod is not null)
                    {
                        (kod, ad, adayKod) = (adayKod, adayAd, null);
                        hesaplar.Add(kod);
                    }
                    continue;
                }

                var ilk = Metin(satir.GetCell(0));

                if (sutun is null && adayKod is null && unvan.Length == 0 && UnvanMi(ilk))
                    unvan = ilk;

                // Tarih, hesap başlığından önce denenir: metin tarihler de rakamla başlar.
                var tarih = sutun is null ? null : TarihOku(satir.GetCell(sutun.Tarih));
                if (tarih is null)
                {
                    var m = HesapBasligi.Match(ilk);
                    if (m.Success)
                    {
                        adayKod = HesapKodlari.Normalize(m.Groups[1].Value);
                        adayAd = m.Groups[2].Value.Trim();
                        continue;
                    }

                    // Toplam satırları ve boşlar atlanır; tutar taşıyan başka satır sessizce kaybolmasın.
                    if (sutun is not null && !ToplamMi(ilk)
                        && (Tutar(satir.GetCell(sutun.Borc)) is not (0m) || Tutar(satir.GetCell(sutun.Alacak)) is not (0m)))
                        hatalar.Add($"{i + 1}. satır okunamadı: tarih yok ama tutar var.");
                    continue;
                }

                if (kod is null || adayKod is not null)
                {
                    hatalar.Add($"{i + 1}. satırdaki hareketin hesabı belli değil.");
                    continue;
                }

                var borc = Tutar(satir.GetCell(sutun!.Borc));
                var alacak = Tutar(satir.GetCell(sutun.Alacak));
                if (borc is null || alacak is null)
                {
                    hatalar.Add($"{i + 1}. satırdaki tutar sayı değil.");
                    continue;
                }

                satirlar.Add(new MuavinSatiri(kod, ad ?? string.Empty, tarih.Value.Date,
                    Metin(satir.GetCell(sutun.FisNo)), Metin(satir.GetCell(sutun.Aciklama)), borc.Value, alacak.Value));
            }

            if (sutun is null) return Hata(BicimHatasi);
            if (hatalar.Count > 10) hatalar = [.. hatalar.Take(10), $"… ve {hatalar.Count - 10} satır daha."];
            if (hatalar.Count == 0) Dogrula(satirlar, yil, hatalar);

            return new MuavinOkumaSonucu(unvan, hesaplar.Count, satirlar, hatalar);
        }

        private static void Dogrula(List<MuavinSatiri> satirlar, int yil, List<string> hatalar)
        {
            if (satirlar.Count == 0)
            {
                hatalar.Add("Dosyada hiç hareket satırı yok.");
                return;
            }

            var yillar = satirlar.Select(s => s.Tarih.Year).Distinct().Order().ToList();
            if (yillar.Any(y => y != yil))
                hatalar.Add($"Dosya {string.Join(", ", yillar)} yılına ait; seçili yıl {yil}. Kaydedilmedi.");

            var borc = satirlar.Sum(s => s.Borc);
            var alacak = satirlar.Sum(s => s.Alacak);
            if (borc != alacak)
                hatalar.Add($"Toplam borç ({borc.ToString("N2", Tr)}) ile toplam alacak ({alacak.ToString("N2", Tr)}) eşit değil; " +
                            $"fark {(borc - alacak).ToString("N2", Tr)}. Muavinin bütün hesapları içerdiğinden emin olun. Kaydedilmedi.");
        }

        private static MuavinOkumaSonucu Hata(string mesaj) => new(string.Empty, 0, [], [mesaj]);

        private static bool UnvanMi(string ilk)
        {
            var s = SadeMetin.Yap(ilk);
            return s.Length > 0 && !s.StartsWith("MUAVIN", StringComparison.Ordinal)
                && !s.StartsWith("DONEM", StringComparison.Ordinal) && !s.StartsWith("TARIH", StringComparison.Ordinal)
                && !HesapBasligi.IsMatch(ilk);
        }

        private static bool ToplamMi(string ilk) => SadeMetin.Gecer(ilk, "NAKLI YEKUN", "GENEL TOPLAM");

        private static Sutunlar? BaslikBul(IRow satir)
        {
            int tarih = -1, fis = -1, aciklama = -1, borc = -1, alacak = -1;
            for (var c = Math.Max(0, (int)satir.FirstCellNum); c < satir.LastCellNum; c++)
            {
                if (satir.GetCell(c) is not { CellType: CellType.String } h) continue;
                switch (SadeMetin.Yap(h.StringCellValue).Trim())
                {
                    case "TARIH": tarih = c; break;
                    case "FIS NO": fis = c; break;
                    case "ACIKLAMA": aciklama = c; break;
                    case "BORC": borc = c; break;
                    case "ALACAK": alacak = c; break;
                }
            }
            return new[] { tarih, fis, aciklama, borc, alacak }.Any(x => x < 0) ? null : new(tarih, fis, aciklama, borc, alacak);
        }

        private static CellType Tur(ICell h) => h.CellType == CellType.Formula ? h.CachedFormulaResultType : h.CellType;

        private static string Metin(ICell? h)
        {
            if (h is null) return string.Empty;
            return Tur(h) switch
            {
                CellType.String => h.StringCellValue.Trim(),
                CellType.Numeric => h.NumericCellValue.ToString(CultureInfo.InvariantCulture),
                _ => string.Empty
            };
        }

        private static DateTime? TarihOku(ICell? h)
        {
            if (h is null) return null;
            if (Tur(h) == CellType.Numeric) return DateUtil.IsCellDateFormatted(h) ? h.DateCellValue : null;
            return DateTime.TryParseExact(Metin(h), TarihBicimleri, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
        }

        /// <summary>Boş hücre 0; sayı olmayan metin null.</summary>
        private static decimal? Tutar(ICell? h)
        {
            if (h is null) return 0m;
            switch (Tur(h))
            {
                case CellType.Numeric:
                    return Math.Round((decimal)h.NumericCellValue, 2, MidpointRounding.AwayFromZero);
                case CellType.String:
                    var m = h.StringCellValue.Trim();
                    if (m.Length == 0) return 0m;
                    return decimal.TryParse(m, NumberStyles.Number, Tr, out var t) ? Math.Round(t, 2, MidpointRounding.AwayFromZero) : null;
                default:
                    return 0m;
            }
        }
    }
}
