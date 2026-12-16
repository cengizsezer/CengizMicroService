using System.Globalization;
using System.Text.RegularExpressions;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using NPOI.SS.UserModel;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    /// <summary>
    /// Luca'nın aylık "ÜCRET BORDROSU" çıktısını (.xls ya da .xlsx, NPOI) tek bir icmal ayına
    /// çevirir. Ay/yıl başlıktan ("ARALIK 2026 ÜCRET BORDROSU"), tutarlar alt kısımdaki özet
    /// bloğundan ETİKETLE okunur: etiket bulunur, aynı satırda sağındaki ilk sayı alınır
    /// (hücre konumu sabit varsayılmaz). Personel tablosu yalnız çapraz kontrol içindir.
    ///
    /// Luca işçi paylarını ayrı vermez; özetten türetilir:
    /// SGK işçi = Sigorta Toplam Prim − Net Sigorta İşveren Hissesi,
    /// İşsizlik işçi = İşsizlik Sigortası − İşsizlik İşveren Hissesi.
    /// </summary>
    public static class LucaUcretBordrosuParser
    {
        /// <summary>Başlık ("&lt;AY&gt; &lt;YIL&gt; ÜCRET BORDROSU") bu kadar satırda aranır.</summary>
        public const int BaslikArama = 5;

        /// <summary>Personel tablosunun başlık satırı ("ADI SOYADI") bu kadar satırda aranır.</summary>
        public const int TabloBaslikArama = 20;

        public const string OzelKesintiUyarisi =
            "Özel kesinti var (BES/avans/icra); 335 ile net farkı bundan olabilir.";

        // Özet etiketleri (görünen ad). Karşılaştırma BordroIcmalExcelParser.Normalize ile.
        public const string KisiSayisi = "Toplam Kişi Sayısı";
        public const string BrutToplam = "Brüt Kazançlar Toplamı";
        public const string SigortaIsveren = "Sigorta İşveren Hissesi";
        public const string SgkTesvik = "SGK İşveren Teşvikleri";
        public const string NetSigortaIsveren = "Net Sigorta İşveren Hissesi";
        public const string IssizlikIsveren = "İşsizlik İşveren Hissesi";
        public const string NetGelirVergisi = "Net Gelir Vergisi";
        public const string NetDamgaVergisi = "Net Damga Vergisi";
        public const string SigortaToplamPrim = "Sigorta Toplam Prim";
        public const string IssizlikSigortasi = "İşsizlik Sigortası";
        public const string NetOdemeler = "Net Ödemeler Toplam";
        public const string OzelKesintiler = "Özel Kesintiler";
        public const string Toplam = "TOPLAM";

        /// <summary>Bulunamazsa dosya reddedilir.</summary>
        public static readonly IReadOnlyList<string> ZorunluEtiketler =
        [
            KisiSayisi, BrutToplam, SigortaIsveren, SgkTesvik, NetSigortaIsveren, IssizlikIsveren,
            NetGelirVergisi, NetDamgaVergisi, SigortaToplamPrim, IssizlikSigortasi, NetOdemeler
        ];

        /// <summary>Yalnız kontrol için; yoksa ilgili kontrol atlanır (özel kesinti 0 sayılır).</summary>
        public static readonly IReadOnlyList<string> SecimliEtiketler = [OzelKesintiler, Toplam];

        private static readonly Regex BaslikDeseni = new(
            @"(?:^|\s)([a-z]+)\s+(\d{4})\s+ucret bordrosu(?:\s|$)", RegexOptions.Compiled);

        private static readonly string BordroKelimesi = BordroIcmalExcelParser.Normalize("ÜCRET BORDROSU");

        private static readonly HashSet<string> TumEtiketlerNormal = ZorunluEtiketler.Concat(SecimliEtiketler)
            .Select(BordroIcmalExcelParser.Normalize).ToHashSet(StringComparer.Ordinal);

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        // ------------------------------------------------------------------ giriş

        public static LucaBordroParseSonucu Parse(Stream dosya)
        {
            ArgumentNullException.ThrowIfNull(dosya);
            IWorkbook wb;
            try
            {
                wb = WorkbookFactory.Create(dosya);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return new LucaBordroParseSonucu(null, null, ["Dosya Excel (.xls/.xlsx) olarak açılamadı."], []);
            }

            using (wb) return Parse(wb);
        }

        /// <summary>
        /// Çalışma kitabında Luca ücret bordrosu sayfası var mı: ilk <see cref="BaslikArama"/>
        /// satırda "ÜCRET BORDROSU" başlığı ya da en az üç özet etiketi. Etiket eksik bir Luca
        /// dosyası da Luca sayılır ki hata hangi etiketin eksik olduğunu söyleyebilsin.
        /// </summary>
        public static bool LucaMi(IWorkbook wb) => SayfaBul(wb) is not null;

        public static LucaBordroParseSonucu Parse(IWorkbook wb)
        {
            ArgumentNullException.ThrowIfNull(wb);
            var hatalar = new List<string>();
            var uyarilar = new List<string>();

            var ws = SayfaBul(wb);
            if (ws is null)
                return new LucaBordroParseSonucu(null, null,
                    ["Luca ücret bordrosu bulunamadı: 'ÜCRET BORDROSU' başlığı ve özet etiketleri yok."], []);

            // --- ay / yıl
            var (ay, yil) = BaslikOku(ws);
            if (ay is null || yil is null)
                hatalar.Add($"Başlıkta ay ve yıl okunamadı: ilk {BaslikArama} satırda " +
                            "'<AY> <YIL> ÜCRET BORDROSU' (ör. 'ARALIK 2026 ÜCRET BORDROSU') yok.");

            // --- personel tablosu (yalnız kontrol) ve özet bloğu
            var tablo = TabloOku(ws);
            var ozetBaslangic = tablo.ToplamSatiri ?? tablo.BaslikSatiri ?? -1;
            var etiketler = EtiketleriOku(ws, ozetBaslangic + 1, hatalar);

            foreach (var etiket in ZorunluEtiketler)
                if (!etiketler.ContainsKey(etiket))
                    hatalar.Add($"Luca bordrosunun özet bloğunda '{etiket}' etiketi bulunamadı.");

            if (hatalar.Count > 0)
                return new LucaBordroParseSonucu(yil, null, hatalar, uyarilar);

            decimal E(string ad) => etiketler[ad];

            var brut = E(BrutToplam);
            var sgkIsveren = E(SigortaIsveren);
            var tesvik = E(SgkTesvik);
            var issizlikIsveren = E(IssizlikIsveren);
            var sgkIsci = Round2(E(SigortaToplamPrim) - E(NetSigortaIsveren));
            var issizlikIsci = Round2(E(IssizlikSigortasi) - issizlikIsveren);
            var gv = E(NetGelirVergisi);
            var dv = E(NetDamgaVergisi);
            var net = E(NetOdemeler);
            var ozel = etiketler.TryGetValue(OzelKesintiler, out var o) ? o : 0m;

            var satir = new BordroIcmalAySatiri(
                ay!.Value,
                (int)Math.Round(E(KisiSayisi), MidpointRounding.AwayFromZero),
                brut, sgkIsci, issizlikIsci, sgkIsveren, issizlikIsveren, tesvik, gv, dv, net);

            // --- çapraz kontroller (uyarı)
            if (tablo.Toplamlar is { } t)
            {
                Karsilastir(uyarilar, "Personel tablosu toplamı özetle tutmuyor: SSK PRİMİ", t.SskPrimi, sgkIsci);
                Karsilastir(uyarilar, "Personel tablosu toplamı özetle tutmuyor: İŞSİZLİK PRİMİ", t.IssizlikPrimi, issizlikIsci);
                Karsilastir(uyarilar, "Personel tablosu toplamı özetle tutmuyor: NET İSTİHKAK", t.NetIstihkak, net);
            }
            else
            {
                uyarilar.Add("Personel tablosunun toplam satırı bulunamadı; tablo–özet karşılaştırması yapılamadı.");
            }

            Karsilastir(uyarilar,
                "Net, kesintilerle tutmuyor (brüt − SGK işçi − işsizlik işçi − GV − DV − özel kesinti)",
                net, brut - sgkIsci - issizlikIsci - gv - dv - ozel);

            if (etiketler.TryGetValue(Toplam, out var toplam))
                Karsilastir(uyarilar,
                    "Maliyet TOPLAM'ı tutmuyor (brüt + işveren SGK − teşvik + işveren işsizlik)",
                    toplam, brut + sgkIsveren - tesvik + issizlikIsveren);

            if (ozel > 0m)
                uyarilar.Add(OzelKesintiUyarisi);

            return new LucaBordroParseSonucu(yil, satir, hatalar, uyarilar);
        }

        // ------------------------------------------------------------------ sayfa / başlık

        private static ISheet? SayfaBul(IWorkbook wb)
        {
            for (var i = 0; i < wb.NumberOfSheets; i++)
            {
                var ws = wb.GetSheetAt(i);
                if (BaslikVar(ws) || EtiketSayisi(ws) >= 3) return ws;
            }
            return null;
        }

        private static bool BaslikVar(ISheet ws)
        {
            foreach (var (_, metin) in Metinler(ws, 0, BaslikArama - 1))
                if (metin.Contains(BordroKelimesi, StringComparison.Ordinal)) return true;
            return false;
        }

        private static int EtiketSayisi(ISheet ws) =>
            Metinler(ws, 0, ws.LastRowNum).Select(x => x.Metin).Where(TumEtiketlerNormal.Contains).Distinct().Count();

        private static (int? Ay, int? Yil) BaslikOku(ISheet ws)
        {
            foreach (var (_, metin) in Metinler(ws, 0, BaslikArama - 1))
            {
                var m = BaslikDeseni.Match(metin);
                if (!m.Success) continue;
                if (!BordroIcmalExcelParser.AyNormal.TryGetValue(m.Groups[1].Value, out var ay)) continue;
                var yil = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                return (ay, yil);
            }
            return (null, null);
        }

        // ------------------------------------------------------------------ personel tablosu

        private sealed record TabloToplami(decimal? SskPrimi, decimal? IssizlikPrimi, decimal? NetIstihkak);

        private sealed record Tablo(int? BaslikSatiri, int? ToplamSatiri, TabloToplami? Toplamlar);

        /// <summary>
        /// "ADI SOYADI" başlık satırı; toplam satırı = başlığın altında adı boş ve SSK PRİMİ
        /// sayısal olan ilk satır (personel bloklarının ara satırlarında ad sütunu dolu ya da
        /// SSK PRİMİ "---" olur).
        /// </summary>
        private static Tablo TabloOku(ISheet ws)
        {
            int? baslik = null;
            int adCol = -1, sskCol = -1, issizlikCol = -1, netCol = -1;

            for (var r = 0; r <= Math.Min(ws.LastRowNum, TabloBaslikArama - 1) && baslik is null; r++)
            {
                var row = ws.GetRow(r);
                if (row is null) continue;
                foreach (var c in row)
                {
                    switch (BordroIcmalExcelParser.Normalize(Metin(c)))
                    {
                        case "adi soyadi": adCol = c.ColumnIndex; baslik = r; break;
                        case "ssk primi": sskCol = c.ColumnIndex; break;
                        case "issizlik primi": issizlikCol = c.ColumnIndex; break;
                        case "net istihkak": netCol = c.ColumnIndex; break;
                    }
                }
                if (baslik is null) { sskCol = issizlikCol = netCol = -1; }
            }

            if (baslik is null || sskCol < 0) return new Tablo(baslik, null, null);

            for (var r = baslik.Value + 1; r <= ws.LastRowNum; r++)
            {
                var row = ws.GetRow(r);
                if (row is null) continue;
                if (Metin(row.GetCell(adCol)).Trim().Length > 0) continue;
                if (Sayi(row.GetCell(sskCol)) is null) continue;

                return new Tablo(baslik, r, new TabloToplami(
                    Sayi(row.GetCell(sskCol)),
                    issizlikCol < 0 ? null : Sayi(row.GetCell(issizlikCol)),
                    netCol < 0 ? null : Sayi(row.GetCell(netCol))));
            }

            return new Tablo(baslik, null, null);
        }

        // ------------------------------------------------------------------ özet bloğu

        /// <summary>
        /// Etiket → değer. Etiketin ilk görüldüğü yer kullanılır; değer aynı satırda etiketin
        /// sağındaki ilk sayıdır. Arada başka bir metin (komşu etiket) çıkarsa değer yok sayılır.
        /// </summary>
        private static Dictionary<string, decimal> EtiketleriOku(ISheet ws, int baslangic, List<string> hatalar)
        {
            var aranan = ZorunluEtiketler.Concat(SecimliEtiketler)
                .ToDictionary(BordroIcmalExcelParser.Normalize, e => e, StringComparer.Ordinal);
            var sonuc = new Dictionary<string, decimal>(StringComparer.Ordinal);
            var gorulen = new HashSet<string>(StringComparer.Ordinal);

            for (var r = Math.Max(0, baslangic); r <= ws.LastRowNum; r++)
            {
                var row = ws.GetRow(r);
                if (row is null) continue;
                foreach (var c in row)
                {
                    var n = BordroIcmalExcelParser.Normalize(Metin(c));
                    if (!aranan.TryGetValue(n, out var etiket) || !gorulen.Add(etiket)) continue;

                    var deger = SagdakiSayi(row, c.ColumnIndex);
                    if (deger is null)
                    {
                        if (ZorunluEtiketler.Contains(etiket))
                            hatalar.Add($"Satır {r + 1}: '{etiket}' etiketinin yanında sayı bulunamadı.");
                        continue;
                    }
                    sonuc[etiket] = Round2(deger.Value);
                }
            }
            return sonuc;
        }

        private static decimal? SagdakiSayi(IRow row, int etiketCol)
        {
            for (var col = etiketCol + 1; col < row.LastCellNum; col++)
            {
                var c = row.GetCell(col);
                if (c is null) continue;
                if (Sayi(c) is { } d) return d;
                if (Metin(c).Trim().Length > 0) return null; // komşu etiket
            }
            return null;
        }

        // ------------------------------------------------------------------ hücre

        private static IEnumerable<(int Satir, string Metin)> Metinler(ISheet ws, int ilk, int son)
        {
            for (var r = ilk; r <= Math.Min(son, ws.LastRowNum); r++)
            {
                var row = ws.GetRow(r);
                if (row is null) continue;
                foreach (var c in row)
                {
                    var n = BordroIcmalExcelParser.Normalize(Metin(c));
                    if (n.Length > 0) yield return (r, n);
                }
            }
        }

        private static CellType Tur(ICell c) => c.CellType == CellType.Formula ? c.CachedFormulaResultType : c.CellType;

        private static string Metin(ICell? c) =>
            c is not null && Tur(c) == CellType.String ? c.StringCellValue ?? string.Empty : string.Empty;

        /// <summary>Sayısal hücre (formülde önbellek değeri) ya da "1.234,56" metni; değilse null.</summary>
        private static decimal? Sayi(ICell? c)
        {
            if (c is null) return null;
            return Tur(c) switch
            {
                CellType.Numeric => (decimal)c.NumericCellValue,
                CellType.String => BordroIcmalExcelParser.MetinSayi(c.StringCellValue ?? string.Empty),
                _ => null,
            };
        }

        private static void Karsilastir(List<string> uyarilar, string baslik, decimal? dosyadaki, decimal hesaplanan)
        {
            if (dosyadaki is null) return;
            var fark = Round2(Math.Abs(dosyadaki.Value - hesaplanan));
            if (fark > BordroIcmalExcelParser.UyariEsigi)
                uyarilar.Add($"{baslik}: dosyada {dosyadaki.Value.ToString("N2", Tr)} TL, " +
                             $"hesaplanan {Round2(hesaplanan).ToString("N2", Tr)} TL (fark {fark.ToString("N2", Tr)} TL).");
        }

        private static decimal Round2(decimal x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
    }
}
