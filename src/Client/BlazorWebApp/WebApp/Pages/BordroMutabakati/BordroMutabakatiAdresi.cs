using System.Globalization;
using WebApp.Application.Services;
using WebApp.Application.Services.FirmaKontrol;

namespace WebApp.Pages.BordroMutabakati
{
    /// <summary>
    /// Sayfanın adresi: <c>/bordro-mutabakati?firma=5&amp;yil=2025</c>. Sorgu değerleri elle yazılmış olabilir;
    /// geçersiz değer hata vermez, varsayılana düşer.
    /// </summary>
    public static class BordroMutabakatiAdresi
    {
        public const string Yol = "/bordro-mutabakati";

        public static string Kur(int firmaId, int yil)
            => firmaId > 0 ? $"{Yol}?firma={firmaId}&yil={yil}" : $"{Yol}?yil={yil}";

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
