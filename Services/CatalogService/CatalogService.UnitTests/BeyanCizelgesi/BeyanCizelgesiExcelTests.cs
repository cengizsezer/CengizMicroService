using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Features.BeyanCizelgesi.Dtos;
using CatalogService.Api.Features.BeyanCizelgesi.Services;
using CatalogService.Api.Features.Firmalar.Domain;
using ClosedXML.Excel;
using Xunit;

namespace CatalogService.UnitTests.BeyanCizelgesi
{
    /// <summary>Excel dökümü: kurucunun çıktısını aynen yazar (renk, desen, özet) ve yazdırma ayarları.</summary>
    public class BeyanCizelgesiExcelTests
    {
        private const int Ay = 11;
        private const int IlkBeyan = 4;
        private static readonly int NotKolonu = IlkBeyan + BeyanKolonlari.Hepsi.Count;

        // Firma 1: aylık, e-defter var; Firma 2: 3 aylık (Kasım → 1003A otomatik —), e-defter hayır.
        private static CizelgeDto Cizelge() => BeyanCizelgesiKurucu.Kur(2026, Ay,
            new[]
            {
                new BeyanCizelgesiKurucu.FirmaBilgi(1, "ALFA A.Ş.", MuhtasarDonemi.Aylik, true),
                new BeyanCizelgesiKurucu.FirmaBilgi(2, "BETA LTD.", MuhtasarDonemi.UcAylik, false)
            },
            new Dictionary<(int, string), bool>(),
            new[]
            {
                Kayit(1, BeyanKolonlari.Kdv1, BeyanDurumu.Verildi),
                Kayit(1, BeyanKolonlari.EDefter, BeyanDurumu.Taslak),
                Kayit(1, BeyanKolonlari.Damga, BeyanDurumu.Problem),
                Kayit(2, BeyanKolonlari.Kdv1, BeyanDurumu.BuDonemYok)
            },
            new Dictionary<int, string> { [1] = "tahakkuk bekleniyor" });

        private static BeyanDurumKaydi Kayit(int firmaId, string kod, BeyanDurumu d)
            => new() { FirmaId = firmaId, Yil = 2026, Ay = Ay, BeyanKodu = kod, Durum = d };

        private static IXLWorksheet Ac(CizelgeDto c, out XLWorkbook wb)
        {
            wb = new XLWorkbook(new MemoryStream(BeyanCizelgesiExcel.Uret(c)));
            return wb.Worksheet(BeyanCizelgesiExcel.SayfaAdi);
        }

        private static int Kolon(string kod) => IlkBeyan + BeyanKolonlari.Hepsi.ToList().FindIndex(k => k.Kod == kod);

        /// <summary>Firma satırı: başlık satırının altında, kurucu sırasıyla (ALFA, BETA).</summary>
        private static int Satir(int firmaId) => BeyanCizelgesiExcel.BaslikSatiri + firmaId;

        [Fact]
        public void Baslik_aciklama_ve_sutunlar()
        {
            var ws = Ac(Cizelge(), out var wb);
            using var _ = wb;

            Assert.Equal("BEYAN ÇİZELGESİ — KASIM 2026 DÖNEMİ", ws.Cell(1, 1).GetString());
            Assert.Contains("✓ Verildi", ws.Cell(2, 1).GetString());

            var basliklar = Enumerable.Range(1, NotKolonu).Select(i => ws.Cell(BeyanCizelgesiExcel.BaslikSatiri, i).GetString()).ToList();
            Assert.Equal(new[] { "Firma unvanı", "Muhtasar", "E-Defter durumu", "KDV1", "KDV2", "1003B", "1003A", "Damga", "Gekap", "E-Defter", "Not" },
                         basliklar);

            Assert.Equal("ALFA A.Ş.", ws.Cell(Satir(1), 1).GetString());
            Assert.Equal("Aylık", ws.Cell(Satir(1), 2).GetString());
            Assert.Equal("3 Aylık", ws.Cell(Satir(2), 2).GetString());
            Assert.Equal("Yok", ws.Cell(Satir(2), 3).GetString());
            Assert.Equal("tahakkuk bekleniyor", ws.Cell(Satir(1), NotKolonu).GetString());
        }

        [Theory]
        [InlineData(1, BeyanKolonlari.Kdv1, "✓", "#DCEBDF")]
        [InlineData(1, BeyanKolonlari.EDefter, "O", "#F6E7A6")]
        [InlineData(1, BeyanKolonlari.Damga, "✕", "#F6DAD4")]
        [InlineData(2, BeyanKolonlari.Kdv1, "—", "#DCE8F3")]
        [InlineData(2, BeyanKolonlari.Muhtasar1003A, "—", "#DCE8F3")]   // 3 aylık otomatik — da mavi
        public void Durum_hucresi_simge_ve_renkli_zemin(int firmaId, string kod, string simge, string zemin)
        {
            var ws = Ac(Cizelge(), out var wb);
            using var _ = wb;

            var h = ws.Cell(Satir(firmaId), Kolon(kod));
            Assert.Equal(simge, h.GetString());
            Assert.Equal(XLFillPatternValues.Solid, h.Style.Fill.PatternType);
            Assert.Equal(XLColor.FromHtml(zemin), h.Style.Fill.BackgroundColor);
            Assert.True(h.Style.Font.Bold);
        }

        [Fact]
        public void Bekliyor_bos_ve_dolgusuz()
        {
            var ws = Ac(Cizelge(), out var wb);
            using var _ = wb;

            var h = ws.Cell(Satir(1), Kolon(BeyanKolonlari.Muhtasar1003A));
            Assert.Equal(string.Empty, h.GetString());
            Assert.Equal(XLFillPatternValues.None, h.Style.Fill.PatternType);
        }

        [Theory]
        [InlineData(1, BeyanKolonlari.Kdv2)]
        [InlineData(1, BeyanKolonlari.Gekap)]
        [InlineData(1, BeyanKolonlari.B1003B)]
        [InlineData(2, BeyanKolonlari.EDefter)]   // e-defter "hayır"
        public void Firmada_olmayan_hucre_lightup_desenli_ve_yok_yazili(int firmaId, string kod)
        {
            var ws = Ac(Cizelge(), out var wb);
            using var _ = wb;

            var h = ws.Cell(Satir(firmaId), Kolon(kod));
            Assert.Equal("yok", h.GetString());
            Assert.Equal(XLFillPatternValues.LightUp, h.Style.Fill.PatternType);
            Assert.Equal(BeyanCizelgesiExcel.FirmadaYokDesen, h.Style.Fill.PatternColor);
            Assert.Equal(BeyanCizelgesiExcel.FirmadaYokZemin, h.Style.Fill.BackgroundColor);
            Assert.Equal(BeyanCizelgesiExcel.FirmadaYokYazi, h.Style.Font.FontColor);
        }

        [Fact]
        public void Problemli_satirin_solunda_kirmizi_cizgi()
        {
            var ws = Ac(Cizelge(), out var wb);
            using var _ = wb;

            Assert.Equal(XLBorderStyleValues.Thick, ws.Cell(Satir(1), 1).Style.Border.LeftBorder);
            Assert.NotEqual(XLBorderStyleValues.Thick, ws.Cell(Satir(2), 1).Style.Border.LeftBorder);
        }

        [Fact]
        public void Ozet_sayilari_kurucuyla_ayni()
        {
            var c = Cizelge();
            var ws = Ac(c, out var wb);
            using var _ = wb;

            var ozet = ws.Column(1).CellsUsed().First(x => x.GetString() == "ÖZET").Address.RowNumber;
            string Deger(string ad, int kolon)
            {
                var satir = ws.Column(1).CellsUsed().First(x => x.Address.RowNumber > ozet && x.GetString() == ad).Address.RowNumber;
                return ws.Cell(satir, kolon).GetString();
            }

            foreach (var k in c.Kolonlar)
            {
                var kol = Kolon(k.Kod);
                Assert.Equal(k.Ad, ws.Cell(ozet, kol).GetString());
                Assert.Equal(k.Sayac.Verildi.ToString(), Deger("✓ Verildi", kol));
                Assert.Equal(k.Sayac.Taslak.ToString(), Deger("O Taslak", kol));
                Assert.Equal(k.Sayac.Problem.ToString(), Deger("✕ Problem", kol));
                Assert.Equal(k.Sayac.BuDonemYok.ToString(), Deger("— Bu dönem yok", kol));
                Assert.Equal(k.Sayac.Bekliyor.ToString(), Deger("Bekliyor", kol));
            }

            // KDV1: ALFA verildi, BETA bu dönem yok → 1/1, %100. Gekap: hiçbir firmada yok → "—".
            Assert.Equal("1/1", Deger("Tamam / Toplam", Kolon(BeyanKolonlari.Kdv1)));
            Assert.Equal("%100", Deger("%", Kolon(BeyanKolonlari.Kdv1)));
            Assert.Equal("—", Deger("Tamam / Toplam", Kolon(BeyanKolonlari.Gekap)));

            // Genel sütunu ve en alttaki genel yüzde.
            Assert.Equal($"{c.Ozet.Verildi}/{c.Ozet.Payda}", Deger("Tamam / Toplam", NotKolonu));
            Assert.Equal($"%{c.Ozet.Yuzde}", Deger("%", NotKolonu));
            Assert.Contains(ws.Column(1).CellsUsed(), x => x.GetString() == $"Genel ilerleme: %{c.Ozet.Yuzde}  ({c.Ozet.Verildi} / {c.Ozet.Payda} verildi)");
        }

        [Fact]
        public void Yazdirma_a4_yatay_tek_sayfa_genisligi_baslik_tekrari_altbilgi()
        {
            var ws = Ac(Cizelge(), out var wb);
            using var _ = wb;
            var ps = ws.PageSetup;

            Assert.Equal(XLPageOrientation.Landscape, ps.PageOrientation);
            Assert.Equal(XLPaperSize.A4Paper, ps.PaperSize);
            Assert.Equal(1, ps.PagesWide);
            Assert.Equal(0, ps.PagesTall);
            Assert.True(ps.CenterHorizontally);
            Assert.Equal(BeyanCizelgesiExcel.BaslikSatiri, ps.FirstRowToRepeatAtTop);
            Assert.Equal(BeyanCizelgesiExcel.BaslikSatiri, ps.LastRowToRepeatAtTop);
            Assert.Equal(BeyanCizelgesiExcel.Yazi, ws.Cell(Satir(1), 1).Style.Font.FontName);
        }

        /// <summary>ClosedXML dosyayı açarken altbilgiyi geri okumuyor; ham sayfa XML'inden doğrulanır.</summary>
        [Fact]
        public void Altbilgide_sayfa_no_ve_yazdirma_tarihi_tek_sayfa_genisligi_isareti()
        {
            using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(BeyanCizelgesiExcel.Uret(Cizelge())));
            using var okuyucu = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var xml = okuyucu.ReadToEnd();

            Assert.Contains("&amp;CSayfa &amp;P / &amp;N", xml);
            Assert.Contains("&amp;RYazdırma: &amp;D", xml);
            Assert.Contains("fitToPage=\"1\"", xml);
        }

        [Fact]
        public void Bos_cizelge_de_uretilir()
        {
            var c = BeyanCizelgesiKurucu.Kur(2026, 1, Array.Empty<BeyanCizelgesiKurucu.FirmaBilgi>(),
                new Dictionary<(int, string), bool>(), Array.Empty<BeyanDurumKaydi>(), new Dictionary<int, string>());
            var ws = Ac(c, out var wb);
            using var _ = wb;
            Assert.Equal("BEYAN ÇİZELGESİ — OCAK 2026 DÖNEMİ", ws.Cell(1, 1).GetString());
        }

        [Fact]
        public void Dosya_adi() => Assert.Equal("Beyan Cizelgesi 2026-11.xlsx", BeyanCizelgesiExcel.DosyaAdi(2026, 11));
    }
}
