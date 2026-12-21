using System.Globalization;
using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Features.BeyanCizelgesi.Dtos;
using ClosedXML.Excel;

namespace CatalogService.Api.Features.BeyanCizelgesi.Services
{
    /// <summary>
    /// Beyan Çizelgesi .xlsx dökümü. <b>Saf</b>: <see cref="BeyanCizelgesiKurucu"/>'nun ürettiği <see cref="CizelgeDto"/>'yu
    /// alır, hiçbir sayıyı yeniden hesaplamaz (ekranla aynı sayılar). Düzen: başlık, simge açıklaması, tablo başlığı
    /// (her sayfada tekrar), firma satırları (düz liste), boş satır, özet. Yazdırma: A4 yatay, tek sayfa genişliği.
    /// </summary>
    public static class BeyanCizelgesiExcel
    {
        public const string SayfaAdi = "Beyan Çizelgesi";
        public const string Yazi = "Arial";

        /// <summary>Tablo başlığının satırı (üstünde başlık + açıklama + boşluk).</summary>
        public const int BaslikSatiri = 4;

        // Renkler ekrandakiyle aynı (BcStiller).
        public static readonly XLColor VerildiZemin = XLColor.FromHtml("#DCEBDF");
        public static readonly XLColor VerildiYazi = XLColor.FromHtml("#1E6B3A");
        public static readonly XLColor TaslakZemin = XLColor.FromHtml("#F6E7A6");
        public static readonly XLColor TaslakYazi = XLColor.FromHtml("#7A5B00");
        public static readonly XLColor ProblemZemin = XLColor.FromHtml("#F6DAD4");
        public static readonly XLColor ProblemYazi = XLColor.FromHtml("#B3261E");
        public static readonly XLColor YokZemin = XLColor.FromHtml("#DCE8F3");
        public static readonly XLColor YokYazi = XLColor.FromHtml("#1F5F8B");
        public static readonly XLColor FirmadaYokZemin = XLColor.FromHtml("#F4F1EA");
        public static readonly XLColor FirmadaYokDesen = XLColor.FromHtml("#C8C2B6");
        public static readonly XLColor FirmadaYokYazi = XLColor.FromHtml("#A39D90");

        private static readonly XLColor Yesil = XLColor.FromHtml("#2F5D46");
        private static readonly XLColor BaslikZemin = XLColor.FromHtml("#F3EEE4");
        private static readonly XLColor Cizgi = XLColor.FromHtml("#DDD5C6");
        private static readonly XLColor Soluk = XLColor.FromHtml("#5C665F");
        private static readonly CultureInfo Tr = new("tr-TR");

        public const string Aciklama =
            "✓ Verildi   O Taslak   ✕ Problem   — Bu dönem yok (3 aylık muhtasarda çeyrek dışı aylar otomatik)   " +
            "boş: Bekliyor   taralı \"yok\": beyanname bu firmada yok (sayılmaz)   " +
            "Yüzde = Verildi / (açık beyannameler − bu dönem yok)";

        public static string DosyaAdi(int yil, int ay) => $"Beyan Cizelgesi {yil:D4}-{ay:D2}.xlsx";

        public static string Simge(BeyanDurumu d) => d switch
        {
            BeyanDurumu.Verildi => "✓",
            BeyanDurumu.Taslak => "O",
            BeyanDurumu.Problem => "✕",
            BeyanDurumu.BuDonemYok => "—",
            _ => string.Empty
        };

        public static byte[] Uret(CizelgeDto c)
        {
            using var wb = new XLWorkbook();
            wb.Style.Font.FontName = Yazi;
            wb.Style.Font.FontSize = 9;
            var ws = wb.Worksheets.Add(SayfaAdi);
            ws.Style.Font.FontName = Yazi;
            ws.Style.Font.FontSize = 9;

            var kolonlar = c.Kolonlar;
            const int ilkBeyan = 4;                          // A unvan, B muhtasar, C e-defter durumu
            var notKolonu = ilkBeyan + kolonlar.Count;       // son sütun
            var donem = new DateTime(c.Yil, c.Ay, 1).ToString("MMMM yyyy", Tr).ToUpper(Tr);

            // ── Başlık ve açıklama ──
            var baslik = ws.Range(1, 1, 1, notKolonu).Merge();
            baslik.Value = $"BEYAN ÇİZELGESİ — {donem} DÖNEMİ";
            baslik.Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(Yesil);
            var aciklama = ws.Range(2, 1, 2, notKolonu).Merge();
            aciklama.Value = Aciklama;
            aciklama.Style.Font.SetFontSize(8).Font.SetItalic().Font.SetFontColor(Soluk);
            aciklama.Style.Alignment.SetWrapText();
            ws.Row(2).Height = 24;

            // ── Tablo başlığı ──
            var r = BaslikSatiri;
            ws.Cell(r, 1).Value = "Firma unvanı";
            ws.Cell(r, 2).Value = "Muhtasar";
            ws.Cell(r, 3).Value = "E-Defter durumu";
            for (var i = 0; i < kolonlar.Count; i++) ws.Cell(r, ilkBeyan + i).Value = kolonlar[i].Ad;
            ws.Cell(r, notKolonu).Value = "Not";
            var baslikSatiri = ws.Range(r, 1, r, notKolonu);
            baslikSatiri.Style.Font.SetBold().Fill.SetBackgroundColor(BaslikZemin)
                        .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
                        .Alignment.SetVertical(XLAlignmentVerticalValues.Center)
                        .Alignment.SetWrapText();
            ws.Cell(r, 1).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Left);
            ws.Cell(r, notKolonu).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Left);

            // ── Firma satırları ──
            foreach (var s in c.Satirlar)
            {
                r++;
                ws.Cell(r, 1).Value = s.Unvan;
                ws.Cell(r, 2).Value = string.IsNullOrEmpty(s.Muhtasar) ? "Seçilmemiş" : s.Muhtasar;
                ws.Cell(r, 3).Value = s.EDefter switch { true => "Var", false => "Yok", _ => "Girilmemiş" };
                ws.Range(r, 2, r, 3).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

                for (var i = 0; i < kolonlar.Count; i++)
                {
                    var h = s.Hucreler.FirstOrDefault(x => x.Kod == kolonlar[i].Kod);
                    HucreYaz(ws.Cell(r, ilkBeyan + i), h);
                }

                var not = ws.Cell(r, notKolonu);
                not.Value = s.Not ?? string.Empty;
                not.Style.Alignment.SetWrapText();
            }

            var sonVeri = r;
            var tablo = ws.Range(BaslikSatiri, 1, sonVeri, notKolonu);
            tablo.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorderColor(Cizgi)
                 .Border.SetInsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorderColor(Cizgi)
                 .Alignment.SetVertical(XLAlignmentVerticalValues.Center);

            // Problemli satır: ekrandaki gibi solda kırmızı çizgi. Tablo kenarlıklarından SONRA (yoksa ince çizgi ezer).
            for (var i = 0; i < c.Satirlar.Count; i++)
                if (c.Satirlar[i].ProblemVar)
                    ws.Cell(BaslikSatiri + 1 + i, 1).Style.Border.SetLeftBorder(XLBorderStyleValues.Thick).Border.SetLeftBorderColor(ProblemYazi);

            // ── Özet ──
            r = sonVeri + 2;
            var ozetBaslik = r;
            ws.Cell(r, 1).Value = "ÖZET";
            for (var i = 0; i < kolonlar.Count; i++) ws.Cell(r, ilkBeyan + i).Value = kolonlar[i].Ad;
            ws.Cell(r, notKolonu).Value = "Genel";
            ws.Range(r, 1, r, notKolonu).Style.Font.SetBold().Fill.SetBackgroundColor(BaslikZemin);
            ws.Range(r, ilkBeyan, r, notKolonu).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            var ozetSatirlari = new (string Ad, Func<SayacDto, XLCellValue> Deger, XLColor? Zemin, XLColor? Renk)[]
            {
                ("✓ Verildi", x => x.Verildi, VerildiZemin, VerildiYazi),
                ("O Taslak", x => x.Taslak, TaslakZemin, TaslakYazi),
                ("✕ Problem", x => x.Problem, ProblemZemin, ProblemYazi),
                ("— Bu dönem yok", x => x.BuDonemYok, YokZemin, YokYazi),
                ("Bekliyor", x => x.Bekliyor, null, null),
                ("Tamam / Toplam", x => x.Payda == 0 ? "—" : $"{x.Verildi}/{x.Payda}", null, null),
                ("%", x => x.Payda == 0 ? "—" : $"%{x.Yuzde}", null, null)
            };
            foreach (var (ad, deger, zemin, renk) in ozetSatirlari)
            {
                r++;
                ws.Cell(r, 1).Value = ad;
                if (zemin is not null) ws.Cell(r, 1).Style.Fill.SetBackgroundColor(zemin).Font.SetFontColor(renk!);
                for (var i = 0; i < kolonlar.Count; i++) ws.Cell(r, ilkBeyan + i).Value = deger(kolonlar[i].Sayac);
                ws.Cell(r, notKolonu).Value = deger(c.Ozet);
                ws.Range(r, ilkBeyan, r, notKolonu).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            }
            ws.Range(r, 1, r, notKolonu).Style.Font.SetBold();
            ws.Range(ozetBaslik, 1, r, notKolonu).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorderColor(Cizgi)
              .Border.SetInsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorderColor(Cizgi);

            r += 2;
            var genel = ws.Range(r, 1, r, notKolonu).Merge();
            genel.Value = $"Genel ilerleme: %{c.Ozet.Yuzde}  ({c.Ozet.Verildi} / {c.Ozet.Payda} verildi)";
            genel.Style.Font.SetBold().Font.SetFontSize(11).Font.SetFontColor(Yesil);

            // ── Genişlikler ──
            ws.Column(1).Width = 40;
            ws.Column(2).Width = 11;
            ws.Column(3).Width = 11;
            for (var i = 0; i < kolonlar.Count; i++) ws.Column(ilkBeyan + i).Width = 7.5;
            ws.Column(notKolonu).Width = 38;
            ws.Row(BaslikSatiri).Height = 26;
            ws.SheetView.Freeze(BaslikSatiri, 1);

            // ── Yazdırma ──
            var ps = ws.PageSetup;
            ps.PageOrientation = XLPageOrientation.Landscape;
            ps.PaperSize = XLPaperSize.A4Paper;
            ps.FitToPages(1, 0);                                   // tek sayfa genişliği, yükseklik serbest
            ps.CenterHorizontally = true;
            ps.SetRowsToRepeatAtTop(BaslikSatiri, BaslikSatiri);
            ps.Margins.SetLeft(0.4).SetRight(0.4).SetTop(0.5).SetBottom(0.6).SetHeader(0.2).SetFooter(0.3);
            ps.Footer.Center.AddText("Sayfa ");
            ps.Footer.Center.AddText(XLHFPredefinedText.PageNumber);
            ps.Footer.Center.AddText(" / ");
            ps.Footer.Center.AddText(XLHFPredefinedText.NumberOfPages);
            ps.Footer.Right.AddText("Yazdırma: ");
            ps.Footer.Right.AddText(XLHFPredefinedText.Date);
            ps.Footer.Left.AddText($"Beyan Çizelgesi — {donem}");

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        /// <summary>Durum hücresi: simge + renkli zemin; firmada yoksa açık gri LightUp desen ve soluk "yok".</summary>
        private static void HucreYaz(IXLCell hucre, HucreDto? h)
        {
            var st = hucre.Style;
            st.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            if (h is null || !h.Var)
            {
                hucre.Value = "yok";
                st.Fill.SetBackgroundColor(FirmadaYokZemin);
                st.Fill.SetPatternType(XLFillPatternValues.LightUp);
                st.Fill.SetPatternColor(FirmadaYokDesen);
                st.Font.SetFontColor(FirmadaYokYazi).Font.SetItalic().Font.SetFontSize(7);
                return;
            }

            hucre.Value = Simge(h.Durum);
            st.Font.SetFontSize(11).Font.SetBold();
            switch (h.Durum)
            {
                case BeyanDurumu.Verildi:
                    st.Fill.SetBackgroundColor(VerildiZemin).Font.SetFontColor(VerildiYazi);
                    break;
                case BeyanDurumu.Taslak:
                    st.Fill.SetBackgroundColor(TaslakZemin).Font.SetFontColor(TaslakYazi);
                    break;
                case BeyanDurumu.Problem:
                    st.Fill.SetBackgroundColor(ProblemZemin).Font.SetFontColor(ProblemYazi);
                    break;
                case BeyanDurumu.BuDonemYok:   // 3 aylık otomatik "—" de aynı mavi
                    st.Fill.SetBackgroundColor(YokZemin).Font.SetFontColor(YokYazi);
                    break;
            }
        }
    }
}
