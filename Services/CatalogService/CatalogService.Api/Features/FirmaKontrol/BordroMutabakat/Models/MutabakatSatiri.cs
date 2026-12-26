namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models
{
    /// <summary>
    /// Bir hesap grubunun karşılaştırması.
    /// <see cref="MizanBakiyesi"/> hesabın kendi yönündedir: alacak karakterli hesaplarda
    /// (335, 360, 361, 602) işareti çevrilmiş alacak bakiyesi, giderde borç bakiyesi.
    /// Mizanda bulunamadıysa null; o zaman <see cref="Fark"/> de null, <see cref="Tutuyor"/> false.
    /// </summary>
    /// <param name="Fark">MizanBakiyesi − Beklenen.</param>
    /// <param name="EksikAyVar">
    /// Kümülatif satır eksik ay yüzünden hesaplanmadı: Beklenen 0 (anlamsız), Fark null, Tutuyor false;
    /// MizanBakiyesi bilgi olarak doludur.
    /// </param>
    public sealed record MutabakatSatiri(
        MutabakatHesapGrubu HesapGrubu,
        string Aciklama,
        decimal Beklenen,
        decimal? MizanBakiyesi,
        decimal? Fark,
        bool Tutuyor,
        bool EksikAyVar = false);

    /// <summary>
    /// Mutabakat sonucu. <see cref="Hatalar"/> doluysa hesap yapılmamıştır ve
    /// <see cref="Satirlar"/> boştur. <see cref="Uyarilar"/> sonucu geçersiz kılmaz.
    /// </summary>
    public sealed record BordroMutabakatSonucu(
        int KarsilastirmaAyi,
        IReadOnlyList<MutabakatSatiri> Satirlar,
        IReadOnlyList<string> Hatalar,
        IReadOnlyList<string> Uyarilar)
    {
        public bool Gecerli => Hatalar.Count == 0;
    }
}
