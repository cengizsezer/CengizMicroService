namespace CatalogService.Api.Features.Kur.Services
{
    /// <summary>İstek kurala aykırı (ör. gelecek tarih); controller 400'e çevirir.</summary>
    public sealed class KurKuralException : Exception
    {
        public KurKuralException(string mesaj) : base(mesaj) { }
    }
}
