using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;

namespace CatalogService.UnitTests.FirmaKontrol
{
    /// <summary>
    /// Luca aylık ücret bordrosu. Örnek dosya gerçek bir Luca çıktısının anonimleştirilmiş
    /// kopyası (unvan, VKN, MERSİS, personel adı ve TC no maskeli; tutarlar aynen).
    /// </summary>
    public class LucaUcretBordrosuParserTests
    {
        internal static readonly string LucaDosya = Path.Combine(
            AppContext.BaseDirectory, "TestData", "BordroMutabakat", "luca-ucret-bordrosu-2026-12.xls");

        private static readonly string IcmalDosya = Path.Combine(
            AppContext.BaseDirectory, "TestData", "BordroMutabakat", "ornek-bordro-icmali-2026.xlsx");

        // ------------------------------------------------------------------ yardımcılar

        /// <summary>Örnek Luca dosyasını açar, sayfayı değiştirir, .xls (ya da .xlsx) olarak döner.</summary>
        internal static MemoryStream LucaDegistir(Action<ISheet>? degisiklik = null, bool xlsx = false)
        {
            using var fs = File.OpenRead(LucaDosya);
            var wb = new HSSFWorkbook(fs);
            var ws = wb.GetSheetAt(0);
            degisiklik?.Invoke(ws);

            IWorkbook cikti = wb;
            if (xlsx)
            {
                var x = new XSSFWorkbook();
                var hedef = x.CreateSheet(ws.SheetName);
                for (var r = 0; r <= ws.LastRowNum; r++)
                {
                    var row = ws.GetRow(r);
                    if (row is null) continue;
                    var yeni = hedef.CreateRow(r);
                    foreach (var c in row)
                    {
                        if (c.CellType == CellType.String) yeni.CreateCell(c.ColumnIndex).SetCellValue(c.StringCellValue);
                        else if (c.CellType == CellType.Numeric) yeni.CreateCell(c.ColumnIndex).SetCellValue(c.NumericCellValue);
                    }
                }
                cikti = x;
            }

            var ms = new MemoryStream();
            cikti.Write(ms, leaveOpen: true);
            ms.Position = 0;
            return ms;
        }

        /// <summary>Metni (normalize) eşleşen ilk hücre.</summary>
        internal static ICell Hucre(ISheet ws, string metin)
        {
            var aranan = BordroIcmalExcelParser.Normalize(metin);
            for (var r = 0; r <= ws.LastRowNum; r++)
                foreach (var c in ws.GetRow(r) ?? Enumerable.Empty<ICell>())
                    if (c.CellType == CellType.String && BordroIcmalExcelParser.Normalize(c.StringCellValue) == aranan)
                        return c;
            throw new InvalidOperationException($"'{metin}' örnek dosyada yok.");
        }

        /// <summary>Etiketin sağındaki ilk sayısal hücre.</summary>
        internal static ICell Deger(ISheet ws, string etiket)
        {
            var e = Hucre(ws, etiket);
            var row = ws.GetRow(e.RowIndex);
            for (var col = e.ColumnIndex + 1; col < row.LastCellNum; col++)
                if (row.GetCell(col) is { CellType: CellType.Numeric } c) return c;
            throw new InvalidOperationException($"'{etiket}' yanında sayı yok.");
        }

        internal static void BaslikYaz(ISheet ws, string baslik) => Hucre(ws, "ARALIK 2026 ÜCRET BORDROSU").SetCellValue(baslik);

        // ------------------------------------------------------------------ örnek dosya

        [Fact]
        public void Ornek_dosya_aralik_2026_degerleri_uyarisiz_okunur()
        {
            using var fs = File.OpenRead(LucaDosya);
            var s = LucaUcretBordrosuParser.Parse(fs);

            Assert.Empty(s.Hatalar);
            Assert.Empty(s.Uyarilar);
            Assert.Equal(2026, s.Yil);

            var a = Assert.IsType<BordroIcmalAySatiri>(s.Ay);
            Assert.Equal(12, a.Ay);
            Assert.Equal(4, a.PersonelSayisi);
            Assert.Equal(762_224.90m, a.Brut);
            Assert.Equal(100_091.02m, a.SgkIsci);
            Assert.Equal(7_149.35m, a.IssizlikIsci);
            Assert.Equal(155_498.55m, a.SgkIsveren);
            Assert.Equal(14_298.72m, a.TesvikIndirimi);
            Assert.Equal(14_298.72m, a.IssizlikIsveren);
            Assert.Equal(184_613.68m, a.OdenecekGv);
            Assert.Equal(4_615.86m, a.OdenecekDv);
            Assert.Equal(465_754.99m, a.Net);
        }

        [Fact]
        public void Xlsx_olarak_kaydedilmis_luca_bordrosu_ayni_degerleri_verir()
        {
            using var xls = File.OpenRead(LucaDosya);
            using var xlsx = LucaDegistir(xlsx: true);

            var beklenen = LucaUcretBordrosuParser.Parse(xls);
            var s = LucaUcretBordrosuParser.Parse(xlsx);

            Assert.Empty(s.Hatalar);
            Assert.Empty(s.Uyarilar);
            Assert.Equal(beklenen.Ay, s.Ay);
        }

        [Theory]
        [InlineData("Kasım 2026 ücret bordrosu", 11, 2026)]
        [InlineData("OCAK 2025 ÜCRET BORDROSU", 1, 2025)]
        [InlineData("ağustos 2026 Ücret Bordrosu", 8, 2026)]
        public void Ay_ve_yil_basliktan_buyuk_kucuk_harf_onemsiz_okunur(string baslik, int ay, int yil)
        {
            using var ms = LucaDegistir(ws => BaslikYaz(ws, baslik));
            var s = LucaUcretBordrosuParser.Parse(ms);

            Assert.Empty(s.Hatalar);
            Assert.Equal(yil, s.Yil);
            Assert.Equal(ay, s.Ay!.Ay);
        }

        [Fact]
        public void Baslikta_ay_yil_yoksa_hata()
        {
            using var ms = LucaDegistir(ws => BaslikYaz(ws, "ÜCRET BORDROSU"));
            var s = LucaUcretBordrosuParser.Parse(ms);

            Assert.Null(s.Ay);
            Assert.Contains(s.Hatalar, h => h.Contains("ay ve yıl okunamadı"));
        }

        [Theory]
        [InlineData("Net Gelir Vergisi")]
        [InlineData("Sigorta Toplam Prim")]
        [InlineData("Toplam Kişi Sayısı:")]
        public void Zorunlu_ozet_etiketi_yoksa_etiketi_soyleyen_hata(string etiket)
        {
            using var ms = LucaDegistir(ws => Hucre(ws, etiket).SetCellValue("Başka Bir Satır"));
            var s = LucaUcretBordrosuParser.Parse(ms);

            Assert.False(s.Gecerli);
            Assert.Null(s.Ay);
            var ad = etiket.TrimEnd(':');
            Assert.Contains(s.Hatalar, h => h.Contains($"'{ad}'"));
        }

        [Fact]
        public void Ozel_kesinti_varsa_uyari_verir_hata_degil()
        {
            using var ms = LucaDegistir(ws =>
            {
                // Gerçekçi: 1.000 TL BES kesintisi → net de 1.000 TL azalır, (b) kontrolü tutar.
                Deger(ws, "Özel Kesintiler").SetCellValue(1000d);
                Deger(ws, "Net Ödemeler Toplam").SetCellValue(464_754.99);
            });
            var s = LucaUcretBordrosuParser.Parse(ms);

            Assert.True(s.Gecerli);
            Assert.Equal(464_754.99m, s.Ay!.Net);
            Assert.Contains(LucaUcretBordrosuParser.OzelKesintiUyarisi, s.Uyarilar);
            // Personel tablosunun NET İSTİHKAK toplamı değişmediği için (a) da uyarır.
            Assert.Contains(s.Uyarilar, u => u.Contains("NET İSTİHKAK"));
            Assert.DoesNotContain(s.Uyarilar, u => u.StartsWith("Net, kesintilerle tutmuyor"));
        }

        [Fact]
        public void Maliyet_toplami_tutmazsa_uyari()
        {
            using var ms = LucaDegistir(ws => Deger(ws, "TOPLAM").SetCellValue(900_000d));
            var s = LucaUcretBordrosuParser.Parse(ms);

            Assert.True(s.Gecerli);
            Assert.Contains(s.Uyarilar, u => u.StartsWith("Maliyet TOPLAM'ı tutmuyor"));
        }

        // ------------------------------------------------------------------ biçim seçimi

        [Fact]
        public void Okuyucu_luca_dosyasini_aylik_bicim_olarak_tanir()
        {
            using var fs = File.OpenRead(LucaDosya);
            var s = BordroIcmalDosyaOkuyucu.Oku(fs);

            Assert.True(s.Gecerli);
            Assert.Equal(BordroDosyaBicimi.LucaAylik, s.Bicim);
            Assert.Equal(2026, s.Yil);
            Assert.Equal(12, Assert.Single(s.Aylar).Ay);
        }

        [Fact]
        public void Okuyucu_12_aylik_icmali_mevcut_parsera_verir()
        {
            using var fs = File.OpenRead(IcmalDosya);
            var s = BordroIcmalDosyaOkuyucu.Oku(fs);

            Assert.True(s.Gecerli);
            Assert.Equal(BordroDosyaBicimi.YillikIcmal, s.Bicim);
            Assert.Null(s.Yil);
            Assert.Equal(12, s.Aylar.Count);
        }

        [Fact]
        public void Luca_olmayan_xls_acik_mesajla_reddedilir()
        {
            var wb = new HSSFWorkbook();
            var row = wb.CreateSheet("Icmal").CreateRow(0);
            string[] b = ["Ay", "Brüt Ücret", "SGK İşçi Payı", "Net Ödenecek"];
            for (var i = 0; i < b.Length; i++) row.CreateCell(i).SetCellValue(b[i]);
            using var ms = new MemoryStream();
            wb.Write(ms, leaveOpen: true);
            ms.Position = 0;

            var s = BordroIcmalDosyaOkuyucu.Oku(ms);

            Assert.False(s.Gecerli);
            Assert.Equal([BordroIcmalDosyaOkuyucu.XlsIcmalDegil], s.Hatalar);
        }

        // ------------------------------------------------------------------ hesaplayıcı

        [Fact]
        public void Hesaplayici_aralik_tek_ayindan_360_361_ve_maliyeti_dogru_bekler()
        {
            using var fs = File.OpenRead(LucaDosya);
            var aralik = LucaUcretBordrosuParser.Parse(fs).Ay!;

            // Hesaplayıcı Ocak..karşılaştırma ayı kümülatif çalışır ve eksik önceki ayı hata
            // sayar; Ocak–Kasım sıfır verilir ki kümülatif gider yalnız Aralık'ın maliyeti olsun.
            var aylar = Enumerable.Range(1, 11)
                .Select(m => new BordroIcmalAySatiri(m, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0))
                .Append(aralik)
                .ToList();
            var esleme = new BordroHesapEslemesi
            {
                GiderHesaplari = ["770"], GvHesaplari = ["360"], DvHesaplari = [],
                SgkHesaplari = ["361"], NetHesaplari = ["335"],
            };

            var s = BordroMutabakatHesaplayici.Hesapla(
                aylar, esleme, 12, TesvikKayitSekli.GiderdenDusulur, maasAyIcindeOdendi: false, _ => 0m);

            Assert.Empty(s.Hatalar);
            decimal Beklenen(MutabakatHesapGrubu g) => s.Satirlar.Single(x => x.HesapGrubu == g).Beklenen;
            Assert.Equal(189_229.54m, Beklenen(MutabakatHesapGrubu.OdenecekVergiler360));
            Assert.Equal(262_738.92m, Beklenen(MutabakatHesapGrubu.OdenecekSgk361));
            Assert.Equal(917_723.45m, Beklenen(MutabakatHesapGrubu.PersonelGideri)); // = dosyadaki TOPLAM
            Assert.Equal(465_754.99m, Beklenen(MutabakatHesapGrubu.PersoneleBorclar335));
        }
    }
}
