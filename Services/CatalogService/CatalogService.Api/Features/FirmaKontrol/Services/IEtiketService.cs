using CatalogService.Api.Features.FirmaKontrol.Dtos;

namespace CatalogService.Api.Features.FirmaKontrol.Services
{
    /// <summary>
    /// Etiket TANIMLARINI okur (boyut / değer / kural; düzenleme ekranı kaldırıldı). Hangi hesaba hangi etiketin
    /// düştüğü burada hesaplanmaz ve saklanmaz — kural motoru istemcide, çalışma zamanında
    /// çalışır. Tanımlar dönemden bağımsızdır.
    /// </summary>
    public interface IEtiketService
    {
        /// <summary>
        /// Firma için geçerli boyutlar: kapsamı TumFirmalar olanlar + yalnızca bu firmaya
        /// ait olanlar. Kurallardan da yalnızca bu firmada geçerli olanlar (FirmaId null
        /// ya da bu firma) döner.
        /// </summary>
        Task<List<EtiketBoyutuDto>> GetBoyutlarAsync(int firmaId, CancellationToken ct = default);
    }
}
