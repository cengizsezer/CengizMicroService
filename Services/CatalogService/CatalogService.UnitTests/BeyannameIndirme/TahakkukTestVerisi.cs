using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace CatalogService.UnitTests.BeyannameIndirme
{
    /// <summary>Gerçek fişin satır düzeninde, tamamı uydurma tahakkuk.</summary>
    public static class TahakkukTestVerisi
    {
        public static string Satir(string kod, string ad, string odenecek, string vade = "28/12/2026") => $"{kod} {ad} 1.000,00 {odenecek} 0,00 {odenecek} {vade}";

        public static List<string> Fis(string vkn, string anaKod, string toplam, string donem, params string[] satirlar) => new List<string>
        {
            "TAHAKKUK FİŞİ", "T.C", "HAZİNE VE MALİYE BAKANLIĞI", "ÖRNEK İLİ DEFTERDARLIĞI", "2026122401xAb0000001", "001234 ÖRNEK Vergi Dairesi Müdürlüğü",
            "MAKİNA NO", "SIRA NO", $"VERGİ KİMLİK NUMARASI {vkn}", "SOYADI (UNVANI) UYDURMA ÖRNEK", "ADRES", "ADI", "ÖRNEK MAH. DENEME SOK.", $"Ana Vergi Kodu {anaKod}",
            "Kapı no:1 Daire no:2 Tel:", "UYDURMA VERGİSİ ÖRNEK", "Düzenleme", "Kabul Tarihi Vergilendirme Dönemi", "Tarihi", "Şasi No :", $"24/12/2026 {donem} 24/12/2026",
            "N", "A", "R TAHAKKUK MAHSUP ÖDENECEK", "TÜRÜ MATRAH O VADESİ", "EDEN EDİLEN OLAN"
        }.Concat(satirlar).Concat(new[] { $"TOPLAM {toplam}", "İşlem Türü 0010", "Thk Türü 9000", "YALNIZ UYDURMA TL .dir" }).ToList();

        /// <summary>Standart yazı tipi Türkçe harf basamıyor; okuyucu sade harfi de tanır.</summary>
        public static byte[] Pdf(IEnumerable<string> satirlar)
        {
            var b = new PdfDocumentBuilder();
            var yazi = b.AddStandard14Font(Standard14Font.Helvetica);
            var sayfa = b.AddPage(PageSize.A4);
            var y = 800;
            foreach (var s in satirlar) sayfa.AddText(string.Concat(s.Select(c => "İŞĞÖÜÇışğöüç".IndexOf(c) is var i and >= 0 ? "ISGOUCisgouc"[i] : c)), 9, new PdfPoint(40, y -= 16), yazi);
            return b.Build();
        }
    }
}
