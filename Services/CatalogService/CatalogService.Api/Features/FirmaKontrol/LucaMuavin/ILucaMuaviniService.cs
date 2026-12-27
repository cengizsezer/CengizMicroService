using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Models;

namespace CatalogService.Api.Features.FirmaKontrol.LucaMuavin
{
    /// <summary>Ortak Luca muavini: yükleme ve okuma. Mutabakatlar yalnız buradan okur.</summary>
    public interface ILucaMuaviniService
    {
        /// <summary>
        /// Dosya geçerliyse firma-yılın eski muavininin yerine tek işlemde geçer; hata olursa eskisi kalır.
        /// Firma yoksa <see cref="KeyNotFoundException"/>.
        /// </summary>
        /// <param name="unvanOnay">Kullanıcı, dosyadaki unvanın firmaya benzemediğini görüp onayladı.</param>
        Task<LucaMuavinYuklemeSonucuDto> YukleAsync(int firmaId, int yil, Stream dosya, string dosyaAdi, bool unvanOnay, CancellationToken ct = default);

        /// <summary>Yüklü muavin yoksa null.</summary>
        Task<LucaMuavinOzetDto?> OzetAsync(int firmaId, int yil, CancellationToken ct = default);

        /// <summary>Bütün satırlar, fişlere ayrılmış. Muavin yoksa null.</summary>
        Task<MuavinDefteri?> DefterAsync(int firmaId, int yil, CancellationToken ct = default);

        /// <summary>Tek hesabın (üst hesapsa altındakiler dahil) iki tarih arasındaki satırları; tarih sınırları dahil.</summary>
        Task<IReadOnlyList<MuavinSatiri>> SatirlarAsync(int firmaId, int yil, string hesapKodu, DateTime? bas = null, DateTime? bit = null, CancellationToken ct = default);
    }
}
