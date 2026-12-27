using System.Globalization;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Dtos;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat
{
    /// <summary>Mutabakat ekranlarının ortak Türkçe metinleri.</summary>
    public static class MutabakatMetni
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly string[] BulunmaEki = ["ta", "ta", "ta", "da", "ta", "da", "da", "ta", "de", "de", "da", "ta"];

        public const string Tutuyor = "✓ Tutuyor";
        public const string DefterTutuyor = "Defter tutuyor";

        public static string Para(decimal t) => t.ToString("N2", Tr);
        public static string Zaman(DateTime? t) => t is { } z ? z.ToString("dd.MM.yyyy HH:mm", Tr) : "yok";
        public static string AyAdi(int ay) => BordroIcmalExcelParser.AyAdlari[(ay - 1) % 12];

        /// <summary>"Ocak'ta ödenecek"; Aralık'tan sonra yine Ocak.</summary>
        public static string Odenecek(int bitAy) => $"{AyAdi(bitAy + 1)}'{BulunmaEki[bitAy % 12]} ödenecek";

        /// <summary>Ödeme durumunun hücre metni; "tutuyor" beyanla karşılaştırılmadığı için defter düzeyindedir.</summary>
        public static (string Metin, HucreTonu Ton) Odeme(OdemeSonucu s, int bitAy) => s.Durum switch
        {
            OdemeDurumu.KayitYok => ("Kayıt yok", HucreTonu.Belirsiz),
            OdemeDurumu.Odenecek => (Odenecek(bitAy), HucreTonu.Belirsiz),
            OdemeDurumu.DagilimYanlis => ("Dağılım yanlış", HucreTonu.Bakilacak),
            OdemeDurumu.Acik => ("Açık tutar", HucreTonu.Bakilacak),
            OdemeDurumu.Fazla => ("Fazla ödeme", HucreTonu.Bakilacak),
            _ => (DefterTutuyor, HucreTonu.DefterTutuyor),
        };
    }
}
