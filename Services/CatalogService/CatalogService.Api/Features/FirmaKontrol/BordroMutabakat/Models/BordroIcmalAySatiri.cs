namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models
{
    /// <summary>
    /// Bordro icmalinin bir ayı (firma toplamı). Rakamlar icmalden olduğu gibi gelir;
    /// bordro motoru yeniden çalıştırılmaz.
    /// </summary>
    /// <param name="Ay">1-12.</param>
    /// <param name="SgkIsveren">İşveren SGK payı, teşvik ÖNCESİ.</param>
    /// <param name="TesvikIndirimi">İşveren SGK payından düşülen teşvik tutarı.</param>
    public sealed record BordroIcmalAySatiri(
        int Ay,
        int PersonelSayisi,
        decimal Brut,
        decimal SgkIsci,
        decimal IssizlikIsci,
        decimal SgkIsveren,
        decimal IssizlikIsveren,
        decimal TesvikIndirimi,
        decimal OdenecekGv,
        decimal OdenecekDv,
        decimal Net);
}
