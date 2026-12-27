using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Models;
using ClosedXML.Excel;

namespace CatalogService.UnitTests.FirmaKontrol.Mutabakat
{
    /// <summary>Uydurma muavin: fiş fiş yazılır, defter ya da Luca biçiminde .xlsx olarak alınır.</summary>
    internal sealed class MuavinTestVerisi
    {
        public const int Yil = 2026;
        public const string Unvan = "ÖRNEK TEKSTİL ANONİM ŞİRKETİ";

        private static readonly Dictionary<string, string> Adlar = new()
        {
            ["102.01"] = "Deneme Bankası TL", ["102.02"] = "Deneme Bankası USD",
            ["190.01"] = "Devreden KDV", ["191.01"] = "İndirilecek KDV", ["391.01"] = "Hesaplanan KDV",
            ["335.01"] = "Ücretler", ["335.02"] = "Özel Sağlık Sigortası",
            ["360.01"] = "Ücret Gelir Vergisi", ["360.02"] = "Ücret Damga Vergisi", ["360.03"] = "Serbest Meslek Stopajı",
            ["360.10"] = "Ödenecek KDV", ["360.11"] = "1.Dönem Geçici Vergi",
            ["361.01"] = "SGK Primleri", ["361.02"] = "İşsizlik Primleri", ["602.99"] = "SGK Teşvik",
        };

        private readonly List<MuavinSatiri> _satirlar = new();

        /// <param name="tarih">"05.03" (gün.ay).</param>
        /// <param name="satirlar">Hesap, borç, alacak.</param>
        public MuavinTestVerisi Fis(string tarih, string no, string aciklama, params (string Hesap, decimal Borc, decimal Alacak)[] satirlar)
        {
            var p = tarih.Split('.');
            var gun = new DateTime(Yil, int.Parse(p[1]), int.Parse(p[0]));
            foreach (var (hesap, borc, alacak) in satirlar)
                _satirlar.Add(new MuavinSatiri(HesapKodlari.Normalize(hesap), Adlar.GetValueOrDefault(hesap, "Hesap " + hesap), gun, no, aciklama, borc, alacak));
            return this;
        }

        /// <summary>740.01 gideri; 335.01 net 700, 360.01 vergi 100, 360.02 damga 10, 361.01 SGK 290, 361.02 işsizlik 30, 602.99 teşvik 20 (× kat).</summary>
        public MuavinTestVerisi BordroFisi(string tarih, string no, decimal kat = 1m) => Fis(tarih, no, "Bordro tahakkuku",
            ("740.01", 1130m * kat, 0m), ("335.01", 0m, 700m * kat), ("360.01", 0m, 100m * kat), ("360.02", 0m, 10m * kat),
            ("361.01", 20m * kat, 290m * kat), ("361.02", 0m, 30m * kat), ("602.99", 0m, 20m * kat));

        /// <summary>Muavinin <paramref name="ay"/> sonuna kadar geldiğini gösteren, hiçbir kontrole girmeyen fiş.</summary>
        public MuavinTestVerisi SonaKadar(int ay) => Fis($"{DateTime.DaysInMonth(Yil, ay)}.{ay}", "SON", "Son kayıt", ("100.01", 1m, 0m), ("600.01", 0m, 1m));

        public MuavinDefteri Defter() => new(Yil, _satirlar);

        /// <summary>Luca "Muavin Defter" düzeninde tek sayfa. BAKİYE hep 0 (gerçek dosyadaki gibi).</summary>
        public MemoryStream Dosya(string unvan = Unvan, bool sutunlarKarisik = false)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("-");
            ws.Cell(1, 1).Value = "MUAVİN DEFTER";
            ws.Cell(2, 1).Value = unvan;
            ws.Cell(3, 1).Value = "Dönem :";
            ws.Cell(3, 2).Value = $"01/01/{Yil}-31/12/{Yil}";
            ws.Cell(4, 1).Value = "Tarih Aralığı :";
            string[] baslik = sutunlarKarisik
                ? ["TARİH", "ALACAK", "BORÇ", "AÇIKLAMA", "FİŞ NO", "BAKİYE", "B/A", "TİP"]
                : ["TARİH", "TİP", "FİŞ NO", "AÇIKLAMA", "BORÇ", "ALACAK", "BAKİYE", "B/A"];
            int S(string ad) => Array.IndexOf(baslik, ad) + 1;

            var r = 5;
            foreach (var h in _satirlar.GroupBy(s => s.HesapKodu))
            {
                ws.Cell(r++, 1).Value = $"{HesapKodlari.Goster(h.Key)} {h.First().HesapAdi}";
                for (var c = 0; c < baslik.Length; c++) ws.Cell(r, c + 1).Value = baslik[c];
                r++;
                foreach (var s in h)
                {
                    ws.Cell(r, S("TARİH")).Value = s.Tarih;
                    ws.Cell(r, S("TİP")).Value = "Mahsup";
                    ws.Cell(r, S("FİŞ NO")).Value = s.FisNo;
                    ws.Cell(r, S("AÇIKLAMA")).Value = s.Aciklama;
                    if (s.Borc != 0m) ws.Cell(r, S("BORÇ")).Value = s.Borc;
                    if (s.Alacak != 0m) ws.Cell(r, S("ALACAK")).Value = s.Alacak;
                    ws.Cell(r++, S("BAKİYE")).Value = 0;
                }
                foreach (var t in new[] { "Nakli Yekün Hariç :", "Genel Toplam :" })
                {
                    ws.Cell(r, 1).Value = t;
                    ws.Cell(r, S("BORÇ")).Value = h.Sum(s => s.Borc);
                    ws.Cell(r++, S("ALACAK")).Value = h.Sum(s => s.Alacak);
                }
                r++;
            }
            var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;
            return ms;
        }
    }
}
