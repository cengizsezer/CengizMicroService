using System.Globalization;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>
    /// Firma ve hesap dönemi seçimini adreste taşıyan sayfalar (Bordro Mutabakatı, Analiz):
    /// <c>/bordro-mutabakati?firma=5&amp;yil=2025</c>. Sorgu değerleri elle yazılmış olabilir;
    /// geçersiz değer hata vermez, varsayılana düşer.
    /// </summary>
    public static class FirmaYilAdresi
    {
        public static string Kur(string yol, int firmaId, int yil)
            => firmaId > 0 ? $"{yol}?firma={firmaId}&yil={yil}" : $"{yol}?yil={yil}";

        /// <summary>Adresteki yıl; yoksa ya da seçilebilir dönemlerden değilse <paramref name="aktifYil"/>.</summary>
        public static int YilCoz(string? yil, int aktifYil)
            => TamSayi(yil) is { } y && HesapDonemleri.Yillar.Contains(y) ? y : aktifYil;

        /// <summary>Adresteki firma; yoksa, geçersizse ya da aktif firmalar arasında değilse 0 (seçilmedi).</summary>
        public static int FirmaCoz(string? firma, IReadOnlyList<FirmaSecenegi> aktifFirmalar)
            => TamSayi(firma) is { } id && aktifFirmalar.Any(f => f.Id == id) ? id : 0;

        private static int? TamSayi(string? metin)
            => int.TryParse(metin, NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? s : null;
    }
}
