using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using NPOI.HSSF.UserModel;
using NPOI.SS.UserModel;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    /// <summary>
    /// Bordro dosyası için TEK giriş noktası: biçimi seçer, ilgili parser'ı çalıştırır.
    /// - Dosyada "ÜCRET BORDROSU" başlığı / Luca özet etiketleri varsa → <see cref="LucaUcretBordrosuParser"/> (tek ay, yıl dosyadan).
    /// - Yoksa → <see cref="BordroIcmalExcelParser"/> (12 aylık icmal; yalnız .xlsx, ClosedXML).
    /// </summary>
    public static class BordroIcmalDosyaOkuyucu
    {
        public const string XlsIcmalDegil =
            "Bu .xls dosyası Luca aylık ücret bordrosu değil. 12 aylık icmal yalnız .xlsx olarak okunur; " +
            "dosyayı Excel'de .xlsx olarak kaydedip tekrar yükleyin.";

        public static BordroDosyaOkumaSonucu Oku(Stream dosya)
        {
            ArgumentNullException.ThrowIfNull(dosya);

            // İki parser da aynı baytları okur; NPOI kitabı kapatırken akışı da kapatabildiği
            // için her okuma kendi akışını alır.
            byte[] baytlar;
            using (var bellek = new MemoryStream())
            {
                dosya.CopyTo(bellek);
                baytlar = bellek.ToArray();
            }

            IWorkbook? wb = null;
            try
            {
                wb = WorkbookFactory.Create(new MemoryStream(baytlar, writable: false));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // NPOI açamadıysa 12 aylık parser denesin; o kendi anlaşılır hatasını döner.
            }

            if (wb is not null)
            {
                using (wb)
                {
                    if (LucaUcretBordrosuParser.LucaMi(wb))
                    {
                        var luca = LucaUcretBordrosuParser.Parse(wb);
                        return new BordroDosyaOkumaSonucu(
                            BordroDosyaBicimi.LucaAylik, luca.Yil,
                            luca.Ay is null || !luca.Gecerli ? [] : [luca.Ay],
                            luca.Hatalar, luca.Uyarilar);
                    }

                    if (wb is HSSFWorkbook)
                        return new BordroDosyaOkumaSonucu(BordroDosyaBicimi.YillikIcmal, null, [], [XlsIcmalDegil], []);
                }
            }

            using var icmalAkisi = new MemoryStream(baytlar, writable: false);
            var icmal = BordroIcmalExcelParser.Parse(icmalAkisi);
            return new BordroDosyaOkumaSonucu(BordroDosyaBicimi.YillikIcmal, null, icmal.Aylar, icmal.Hatalar, icmal.Uyarilar);
        }
    }
}
