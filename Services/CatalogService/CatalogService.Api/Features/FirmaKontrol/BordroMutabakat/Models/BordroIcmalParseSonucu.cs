namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models
{
    /// <summary>
    /// Bordro icmali ayrıştırma sonucu. <see cref="Hatalar"/> doluysa <see cref="Aylar"/> boştur.
    /// <see cref="Uyarilar"/> sonucu geçersiz kılmaz (makullük, toplam satırı, eksik teşvik sütunu).
    /// </summary>
    public sealed record BordroIcmalParseSonucu(
        IReadOnlyList<BordroIcmalAySatiri> Aylar,
        IReadOnlyList<string> Hatalar,
        IReadOnlyList<string> Uyarilar)
    {
        public bool Gecerli => Hatalar.Count == 0;
    }
}
