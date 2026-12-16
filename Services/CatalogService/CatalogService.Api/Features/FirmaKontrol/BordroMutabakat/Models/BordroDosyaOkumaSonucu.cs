namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models
{
    /// <summary>Yüklenen bordro dosyasının biçimi; kayıt davranışı buna göre değişir.</summary>
    public enum BordroDosyaBicimi
    {
        /// <summary>12 aylık icmal (.xlsx): firma-yılın tüm ayları dosyadakilerle değiştirilir.</summary>
        YillikIcmal = 0,

        /// <summary>Luca aylık ücret bordrosu (.xls/.xlsx): yalnız o ay eklenir/güncellenir.</summary>
        LucaAylik = 1,
    }

    /// <summary>
    /// Luca aylık ücret bordrosu ayrıştırma sonucu. <see cref="Hatalar"/> doluysa
    /// <see cref="Ay"/> null'dır; <see cref="Yil"/> başlıktan okunabildiyse yine de dolu olabilir.
    /// </summary>
    public sealed record LucaBordroParseSonucu(
        int? Yil,
        BordroIcmalAySatiri? Ay,
        IReadOnlyList<string> Hatalar,
        IReadOnlyList<string> Uyarilar)
    {
        public bool Gecerli => Hatalar.Count == 0 && Ay is not null;
    }

    /// <summary>
    /// <see cref="BordroIcmalDosyaOkuyucu"/> çıktısı: biçim + aylar. <see cref="Yil"/> yalnız
    /// dosya yılı söylüyorsa doludur (Luca aylık); 12 aylık icmalde yıl ekrandan gelir.
    /// </summary>
    public sealed record BordroDosyaOkumaSonucu(
        BordroDosyaBicimi Bicim,
        int? Yil,
        IReadOnlyList<BordroIcmalAySatiri> Aylar,
        IReadOnlyList<string> Hatalar,
        IReadOnlyList<string> Uyarilar)
    {
        public bool Gecerli => Hatalar.Count == 0;
    }
}
