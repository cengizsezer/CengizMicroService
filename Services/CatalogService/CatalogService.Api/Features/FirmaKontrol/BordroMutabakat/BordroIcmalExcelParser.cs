using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using ClosedXML.Excel;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    /// <summary>
    /// Bordro icmali Excel'ini (aylık firma toplamları) okur. Sütunlar başlık ADIYLA bulunur,
    /// sütun harfiyle değil; başlık satırı her sayfanın ilk <see cref="BaslikArama"/> satırında
    /// aranır ve başlığı bulunan ilk sayfa okunur (sayfa adı sabit değil).
    ///
    /// Yaklaşım KdvBeyanname HeaderMap'e benzer (aday adlar, ilk eşleşen kazanır) ama kod
    /// paylaşılmaz. Rakamlar icmalden olduğu gibi alınır; bordro yeniden hesaplanmaz.
    /// </summary>
    public static class BordroIcmalExcelParser
    {
        /// <summary>Başlık satırı bu kadar satır içinde aranır.</summary>
        public const int BaslikArama = 15;

        /// <summary>Makullük uyarılarının eşiği (TL).</summary>
        public const decimal UyariEsigi = 1.00m;

        public enum Alan
        {
            Ay, AyAdi, PersonelSayisi, Brut, SgkIsci, IssizlikIsci, SgkIsveren, IssizlikIsveren,
            Tesvik, OdenecekGv, OdenecekDv, Net
        }

        /// <summary>Alanın ekranda/hata mesajında görünen adı.</summary>
        public static readonly IReadOnlyDictionary<Alan, string> AlanAdlari = new Dictionary<Alan, string>
        {
            [Alan.Ay] = "Ay",
            [Alan.AyAdi] = "Ay Adı",
            [Alan.PersonelSayisi] = "Personel Sayısı",
            [Alan.Brut] = "Brüt Ücret",
            [Alan.SgkIsci] = "SGK İşçi Payı",
            [Alan.IssizlikIsci] = "İşsizlik İşçi Payı",
            [Alan.SgkIsveren] = "SGK İşveren Payı",
            [Alan.IssizlikIsveren] = "İşsizlik İşveren Payı",
            [Alan.Tesvik] = "5510 Teşvik İndirimi",
            [Alan.OdenecekGv] = "Ödenecek Gelir Vergisi",
            [Alan.OdenecekDv] = "Ödenecek Damga Vergisi",
            [Alan.Net] = "Net Ödenecek",
        };

        /// <summary>
        /// Aday başlık adları; karşılaştırma <see cref="Normalize"/> ile yapılır. Liste sırası
        /// öncelik sırasıdır. Gerçek program çıktılarına göre genişletilmeli.
        /// </summary>
        public static readonly IReadOnlyDictionary<Alan, string[]> AdayAdlar = new Dictionary<Alan, string[]>
        {
            [Alan.Ay] = ["ay", "ay no", "ay numarası", "dönem", "bordro ayı", "bordro dönemi"],
            [Alan.AyAdi] = ["ay adı", "ay ismi"],
            [Alan.PersonelSayisi] = ["personel sayısı", "personel", "kişi sayısı", "çalışan sayısı", "işçi sayısı"],
            [Alan.Brut] = ["brüt ücret", "brüt", "toplam brüt", "brüt kazanç", "brüt toplam", "brüt maaş"],
            [Alan.SgkIsci] = ["sgk işçi payı", "sgk işçi", "sgk işçi primi", "sgk işçi hissesi", "işçi sgk payı"],
            [Alan.IssizlikIsci] = ["işsizlik işçi payı", "işsizlik işçi", "işsizlik işçi primi", "işsizlik sigortası işçi payı", "işçi işsizlik payı"],
            [Alan.SgkIsveren] = ["sgk işveren payı", "sgk işveren", "sgk işveren primi", "sgk işveren hissesi", "işveren sgk payı"],
            [Alan.IssizlikIsveren] = ["işsizlik işveren payı", "işsizlik işveren", "işsizlik işveren primi", "işsizlik sigortası işveren payı", "işveren işsizlik payı"],
            [Alan.Tesvik] = ["5510 teşvik indirimi", "teşvik", "sgk teşvik", "teşvik indirimi", "5510 teşvik", "sgk teşvik indirimi"],
            [Alan.OdenecekGv] = ["ödenecek gelir vergisi", "gelir vergisi", "gv", "ödenecek gv"],
            [Alan.OdenecekDv] = ["ödenecek damga vergisi", "damga vergisi", "dv", "ödenecek dv"],
            [Alan.Net] = ["net ödenecek", "net ücret", "net", "net ödenen", "net maaş"],
        };

        /// <summary>
        /// İçerme (ikinci tur) eşleşmesinde bu kelimeleri taşıyan başlıklar alınmaz:
        /// "Hesaplanan Gelir Vergisi" ya da "GV Matrahı" ödenecek GV sanılmasın.
        /// </summary>
        private static readonly string[] IcermedeDislanan = ["matrah", "matrahi", "hesaplanan", "istisna", "istisnasi", "kumulatif"];

        /// <summary>İkinci turda en özgül alan önce: "işsizlik işveren", "sgk işveren"den önce eşleşsin.</summary>
        private static readonly Alan[] IcermeSirasi =
        [
            Alan.IssizlikIsveren, Alan.IssizlikIsci, Alan.SgkIsveren, Alan.SgkIsci, Alan.Tesvik,
            Alan.PersonelSayisi, Alan.OdenecekGv, Alan.OdenecekDv, Alan.Brut, Alan.Net, Alan.AyAdi, Alan.Ay
        ];

        private static readonly Alan[] Zorunlu =
        [
            Alan.Brut, Alan.SgkIsci, Alan.IssizlikIsci, Alan.SgkIsveren, Alan.IssizlikIsveren,
            Alan.OdenecekGv, Alan.OdenecekDv, Alan.Net
        ];

        private static readonly Alan[] TutarAlanlari =
        [
            Alan.Brut, Alan.SgkIsci, Alan.IssizlikIsci, Alan.SgkIsveren, Alan.IssizlikIsveren,
            Alan.Tesvik, Alan.OdenecekGv, Alan.OdenecekDv, Alan.Net
        ];

        internal static readonly string[] AyAdlari =
        [
            "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran",
            "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"
        ];

        internal static readonly Dictionary<string, int> AyNormal = AyAdlari
            .Select((ad, i) => (Normalize(ad), i + 1))
            .ToDictionary(x => x.Item1, x => x.Item2, StringComparer.Ordinal);

        private static readonly Regex YilAy = new(@"^(\d{4})\s*[./\-]\s*(\d{1,2})$", RegexOptions.Compiled);
        private static readonly Regex AyYil = new(@"^(\d{1,2})\s*[./\-]\s*(\d{4})$", RegexOptions.Compiled);
        private static readonly Regex BinlikNokta = new(@"^\d{1,3}(\.\d{3})+$", RegexOptions.Compiled);
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        // ------------------------------------------------------------------

        public static BordroIcmalParseSonucu Parse(Stream excelStream)
        {
            ArgumentNullException.ThrowIfNull(excelStream);

            var hatalar = new List<string>();
            var uyarilar = new List<string>();

            XLWorkbook wb;
            try
            {
                wb = new XLWorkbook(Seekable(excelStream));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return Hata("Dosya Excel (.xlsx) olarak açılamadı.");
            }

            using (wb)
            {
                IXLWorksheet? ws = null;
                int baslikSatiri = 0;
                Dictionary<Alan, int>? sutunlar = null;

                foreach (var sayfa in wb.Worksheets)
                {
                    var sonSatir = Math.Min(BaslikArama, sayfa.LastRowUsed()?.RowNumber() ?? 0);
                    for (var r = 1; r <= sonSatir; r++)
                    {
                        var eslesme = BasliklariEsle(sayfa.Row(r));
                        if (BaslikSatiriMi(eslesme))
                        {
                            ws = sayfa; baslikSatiri = r; sutunlar = eslesme;
                            break;
                        }
                    }
                    if (ws is not null) break;
                }

                if (ws is null || sutunlar is null)
                    return Hata($"Başlık satırı bulunamadı: hiçbir sayfanın ilk {BaslikArama} satırında " +
                                "'Ay' (ya da 'Ay Adı') ile en az iki bordro sütunu yok.");

                var eksik = Zorunlu.Where(a => !sutunlar.ContainsKey(a)).Select(a => AlanAdlari[a]).ToList();
                if (eksik.Count > 0)
                {
                    var bulunan = ws.Row(baslikSatiri).CellsUsed()
                        .Where(c => Metin(c).Trim().Length > 0)
                        .Select(c => $"{c.Address.ColumnLetter}: {Metin(c).Trim()}");
                    return Hata($"'{ws.Name}' sayfasında zorunlu sütun bulunamadı: {string.Join(", ", eksik)}. " +
                                $"Bulunan başlıklar: {string.Join(" · ", bulunan)}.");
                }

                if (!sutunlar.ContainsKey(Alan.Tesvik))
                    uyarilar.Add("Teşvik sütunu yok, 0 kabul edildi.");

                var aylar = new List<BordroIcmalAySatiri>();
                Dictionary<Alan, decimal?>? toplamSatiri = null;
                var sonVeriSatiri = ws.LastRowUsed()?.RowNumber() ?? baslikSatiri;

                for (var r = baslikSatiri + 1; r <= sonVeriSatiri; r++)
                {
                    var row = ws.Row(r);
                    if (sutunlar.Values.All(c => Deger(row.Cell(c)).IsBlank))
                        break; // tamamen boş satır: veri bitti

                    var ayHucre = sutunlar.TryGetValue(Alan.Ay, out var ayCol) ? row.Cell(ayCol)
                                : row.Cell(sutunlar[Alan.AyAdi]);
                    var ayAdiHucre = sutunlar.TryGetValue(Alan.AyAdi, out var adCol) ? row.Cell(adCol) : null;

                    if (ToplamMi(ayHucre) || (ayAdiHucre is not null && ToplamMi(ayAdiHucre)))
                    {
                        toplamSatiri = TutarAlanlari
                            .Where(sutunlar.ContainsKey)
                            .ToDictionary(a => a, a => SayiOkuSessiz(row.Cell(sutunlar[a])));
                        continue;
                    }

                    if (Deger(ayHucre).IsBlank) continue;

                    var ay = AyOku(ayHucre);
                    if (ay is null)
                    {
                        hatalar.Add($"Satır {r}, {ayHucre.Address.ColumnLetter} sütunu: ay okunamadı ('{Metin(ayHucre)}').");
                        continue;
                    }

                    var satirHatasi = false;
                    decimal Tutar(Alan alan)
                    {
                        if (!sutunlar.TryGetValue(alan, out var col)) return 0m;
                        var hucre = row.Cell(col);
                        if (SayiOku(hucre, out var v)) return v;
                        hatalar.Add($"Satır {r}, {hucre.Address.ColumnLetter} sütunu ({AlanAdlari[alan]}): " +
                                    $"sayı okunamadı ('{Metin(hucre)}').");
                        satirHatasi = true;
                        return 0m;
                    }

                    var personel = (int)Math.Round(Tutar(Alan.PersonelSayisi), MidpointRounding.AwayFromZero);
                    var satir = new BordroIcmalAySatiri(
                        ay.Value, personel,
                        Tutar(Alan.Brut), Tutar(Alan.SgkIsci), Tutar(Alan.IssizlikIsci),
                        Tutar(Alan.SgkIsveren), Tutar(Alan.IssizlikIsveren), Tutar(Alan.Tesvik),
                        Tutar(Alan.OdenecekGv), Tutar(Alan.OdenecekDv), Tutar(Alan.Net));

                    if (!satirHatasi) aylar.Add(satir);
                }

                foreach (var g in aylar.GroupBy(a => a.Ay).Where(g => g.Count() > 1))
                    hatalar.Add($"{AyAdlari[g.Key - 1]} ayı icmalde birden fazla kez var.");

                if (aylar.Count == 0 && hatalar.Count == 0)
                    hatalar.Add($"'{ws.Name}' sayfasında başlık satırının altında ay satırı yok.");

                if (hatalar.Count > 0)
                    return new BordroIcmalParseSonucu([], hatalar, uyarilar);

                aylar.Sort((a, b) => a.Ay.CompareTo(b.Ay));
                MakullukUyarilari(aylar, uyarilar);
                if (toplamSatiri is not null) ToplamKontrolu(aylar, toplamSatiri, uyarilar);

                return new BordroIcmalParseSonucu(aylar, hatalar, uyarilar);
            }

            BordroIcmalParseSonucu Hata(string mesaj) => new([], [mesaj], uyarilar);
        }

        // ------------------------------------------------------------------ başlık

        private static bool BaslikSatiriMi(Dictionary<Alan, int> e) =>
            (e.ContainsKey(Alan.Ay) || e.ContainsKey(Alan.AyAdi)) && e.Count >= 3;

        /// <summary>
        /// İki tur: önce normalize başlık aday adla TAM eşleşir; kalan alanlar için başlık
        /// adayı kelime dizisi olarak İÇERİR. Bir sütun yalnız bir alana eşlenir.
        /// </summary>
        private static Dictionary<Alan, int> BasliklariEsle(IXLRow row)
        {
            var basliklar = new List<(int Col, string Norm)>();
            foreach (var c in row.CellsUsed())
            {
                var n = Normalize(Metin(c));
                if (n.Length > 0) basliklar.Add((c.Address.ColumnNumber, n));
            }

            var sonuc = new Dictionary<Alan, int>();
            var kullanilan = new HashSet<int>();

            // 1. tur: tam eşleşme (alan sırası enum sırası, aday sırası öncelik)
            foreach (var alan in Enum.GetValues<Alan>())
            {
                foreach (var aday in AdayAdlar[alan].Select(Normalize))
                {
                    var b = basliklar.FirstOrDefault(x => x.Norm == aday && !kullanilan.Contains(x.Col));
                    if (b.Norm is null) continue;
                    sonuc[alan] = b.Col; kullanilan.Add(b.Col);
                    break;
                }
            }

            // 2. tur: içerme (yalnız tamda bulunamayan alanlar)
            foreach (var alan in IcermeSirasi)
            {
                if (sonuc.ContainsKey(alan)) continue;
                foreach (var aday in AdayAdlar[alan].Select(Normalize))
                {
                    var b = basliklar.FirstOrDefault(x =>
                        !kullanilan.Contains(x.Col) &&
                        KelimeDizisiIcerir(x.Norm, aday) &&
                        !x.Norm.Split(' ').Any(k => IcermedeDislanan.Contains(k)));
                    if (b.Norm is null) continue;
                    sonuc[alan] = b.Col; kullanilan.Add(b.Col);
                    break;
                }
            }

            return sonuc;
        }

        /// <summary>Bu uzunluk ve altındaki adaylar ("ay", "gv", "dv", "net") yalnız tek bir kelimeye TAM eşit olursa eşleşir.</summary>
        private const int KisaAdayUzunlugu = 3;

        /// <summary>
        /// İçerme kuralı harf dizisiyle değil KELİMEYLE çalışır: başlık kelimelere bölünür.
        /// Kısa aday (≤ 3 harf) bir kelimeye tam eşit olmalı — "Personel Sayısı", "Gün Sayısı",
        /// "Aylık Brüt", "Kayıt No" Ay'a, "Netleştirme" Net'e eşlenmez. Çok kelimeli aday,
        /// başlıkta ardışık kelimeler olarak geçmeli ("sgk isveren" ⊂ "sgk isveren payi toplami").
        /// </summary>
        private static bool KelimeDizisiIcerir(string metin, string aday)
        {
            var kelimeler = metin.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var adayKelimeler = aday.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (adayKelimeler.Length == 0) return false;

            if (adayKelimeler.Length == 1 && aday.Length <= KisaAdayUzunlugu)
                return kelimeler.Contains(aday, StringComparer.Ordinal);

            for (var i = 0; i + adayKelimeler.Length <= kelimeler.Length; i++)
                if (kelimeler.AsSpan(i, adayKelimeler.Length).SequenceEqual(adayKelimeler))
                    return true;
            return false;
        }

        /// <summary>
        /// "  Brüt  Ücret: " → "brut ucret". Türkçe harfler ASCII karşılığına iner, büyük/küçük
        /// harf önemsizdir, harf/rakam dışı her şey tek boşluk olur.
        /// </summary>
        public static string Normalize(string? metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return string.Empty;

            var sb = new StringBuilder(metin.Length);
            var bosluk = false;
            foreach (var c in metin.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;

                var h = c switch
                {
                    'İ' or 'I' or 'ı' => 'i',
                    'Ş' or 'ş' => 's',
                    'Ğ' or 'ğ' => 'g',
                    'Ü' or 'ü' => 'u',
                    'Ö' or 'ö' => 'o',
                    'Ç' or 'ç' => 'c',
                    _ => char.ToLowerInvariant(c)
                };

                if (char.IsLetterOrDigit(h))
                {
                    if (bosluk && sb.Length > 0) sb.Append(' ');
                    sb.Append(h);
                    bosluk = false;
                }
                else
                {
                    bosluk = true;
                }
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ hücre

        /// <summary>Formüllü hücrede hesaplanmış değer; hesaplanamazsa dosyadaki önbellek değeri.</summary>
        private static XLCellValue Deger(IXLCell cell)
        {
            try { return cell.Value; }
            catch (Exception ex) when (ex is not OutOfMemoryException) { return cell.CachedValue; }
        }

        private static string Metin(IXLCell cell)
        {
            var v = Deger(cell);
            return v.IsBlank ? string.Empty
                 : v.IsText ? v.GetText()
                 : v.IsNumber ? v.GetNumber().ToString(CultureInfo.InvariantCulture)
                 : v.ToString(CultureInfo.InvariantCulture);
        }

        private static bool ToplamMi(IXLCell cell)
        {
            var v = Deger(cell);
            return v.IsText && Normalize(v.GetText()).Split(' ').Contains("toplam");
        }

        /// <summary>Sayı (1-12), tarih, Türkçe ay adı, "2026/01", "01.2026".</summary>
        private static int? AyOku(IXLCell cell)
        {
            var v = Deger(cell);
            if (v.IsNumber)
            {
                var d = v.GetNumber();
                return d == Math.Floor(d) && d is >= 1 and <= 12 ? (int)d : null;
            }
            if (v.IsDateTime) return v.GetDateTime().Month;
            return v.IsText ? AyOku(v.GetText()) : null;
        }

        private static int? AyOku(string metin)
        {
            var t = metin.Trim();
            if (int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
                return n is >= 1 and <= 12 ? n : null;

            var m = YilAy.Match(t);
            if (!m.Success) m = AyYil.Match(t);
            if (m.Success)
            {
                var ayParca = YilAy.IsMatch(t) ? m.Groups[2].Value : m.Groups[1].Value;
                var ay = int.Parse(ayParca, CultureInfo.InvariantCulture);
                return ay is >= 1 and <= 12 ? ay : null;
            }

            // "Ocak", "OCAK", "ocak", "Ocak 2026", "2026 Ocak"
            foreach (var parca in Normalize(t).Split(' '))
                if (AyNormal.TryGetValue(parca, out var ayNo)) return ayNo;

            return null;
        }

        /// <summary>Sayısal hücre ya da "1.234,56" / "1234,56" metni; boş = 0. 2 haneye yuvarlanır.</summary>
        private static bool SayiOku(IXLCell cell, out decimal deger)
        {
            deger = 0m;
            var v = Deger(cell);
            if (v.IsBlank) return true;
            if (v.IsNumber) { deger = Round2((decimal)v.GetNumber()); return true; }
            if (v.IsText)
            {
                if (string.IsNullOrWhiteSpace(v.GetText())) return true;
                if (MetinSayi(v.GetText()) is { } d) { deger = Round2(d); return true; }
            }
            return false;
        }

        private static decimal? SayiOkuSessiz(IXLCell cell)
        {
            var v = Deger(cell);
            if (v.IsBlank) return null;
            return SayiOku(cell, out var d) ? d : null;
        }

        internal static decimal? MetinSayi(string metin)
        {
            var s = metin.Replace("TL", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("₺", "").Replace(" ", "").Replace(" ", "").Trim();
            if (s.Length == 0) return null;

            var negatif = false;
            if (s.StartsWith('(') && s.EndsWith(')')) { negatif = true; s = s[1..^1]; }

            string invariant;
            if (s.Contains(','))
                invariant = s.Replace(".", "").Replace(',', '.');           // 1.234,56 / 1234,56
            else if (BinlikNokta.IsMatch(s.TrimStart('-')))
                invariant = s.Replace(".", "");                             // 1.234 / 1.234.567
            else
                invariant = s;                                              // 1234.56 / 1234

            if (!decimal.TryParse(invariant, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var d))
                return null;
            return negatif ? -d : d;
        }

        // ------------------------------------------------------------------ kontroller

        private static void MakullukUyarilari(List<BordroIcmalAySatiri> aylar, List<string> uyarilar)
        {
            foreach (var a in aylar)
            {
                var hesaplanan = a.Brut - a.SgkIsci - a.IssizlikIsci - a.OdenecekGv - a.OdenecekDv;
                var fark = Round2(Math.Abs(a.Net - hesaplanan));
                if (fark > UyariEsigi)
                    uyarilar.Add($"{AyAdlari[a.Ay - 1]} ayında net, kesintilerle tutmuyor (fark {fark.ToString("N2", Tr)} TL) " +
                                 "— BES, avans veya icra kesintisi olabilir.");
            }
        }

        private static void ToplamKontrolu(
            List<BordroIcmalAySatiri> aylar, Dictionary<Alan, decimal?> toplam, List<string> uyarilar)
        {
            foreach (var (alan, dosyadaki) in toplam)
            {
                if (dosyadaki is null) continue;
                var hesaplanan = aylar.Sum(a => alan switch
                {
                    Alan.Brut => a.Brut,
                    Alan.SgkIsci => a.SgkIsci,
                    Alan.IssizlikIsci => a.IssizlikIsci,
                    Alan.SgkIsveren => a.SgkIsveren,
                    Alan.IssizlikIsveren => a.IssizlikIsveren,
                    Alan.Tesvik => a.TesvikIndirimi,
                    Alan.OdenecekGv => a.OdenecekGv,
                    Alan.OdenecekDv => a.OdenecekDv,
                    Alan.Net => a.Net,
                    _ => 0m
                });
                var fark = Round2(Math.Abs(dosyadaki.Value - hesaplanan));
                if (fark > UyariEsigi)
                    uyarilar.Add($"Toplam satırı tutmuyor: {AlanAdlari[alan]} dosyada {dosyadaki.Value.ToString("N2", Tr)} TL, " +
                                 $"ayların toplamı {hesaplanan.ToString("N2", Tr)} TL (fark {fark.ToString("N2", Tr)} TL).");
            }
        }

        private static Stream Seekable(Stream s)
        {
            if (s.CanSeek) return s;
            var ms = new MemoryStream();
            s.CopyTo(ms);
            ms.Position = 0;
            return ms;
        }

        private static decimal Round2(decimal x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
    }
}
