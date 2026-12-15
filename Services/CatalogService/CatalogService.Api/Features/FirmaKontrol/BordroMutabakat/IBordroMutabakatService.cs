using CatalogService.Api.Features.FirmaKontrol.Dtos;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    /// <summary>
    /// Bordro Mutabakatı: icmal kalıcılığı, firma hesap eşlemesi ve mutabakat hesabı.
    /// Firma her çağrıda parametreden gelir (oturum bağlamı değil). Firma yoksa yazma ve
    /// mutabakat çağrıları <see cref="KeyNotFoundException"/> fırlatır.
    /// </summary>
    public interface IBordroMutabakatService
    {
        /// <summary>
        /// Dosyayı ayrıştırır. Hata varsa HİÇBİR ŞEY kaydedilmez ve sonuç hatalarla döner.
        /// Hata yoksa firma-yılın mevcut ayları silinip dosyadakiler tek SaveChanges ile yazılır.
        /// </summary>
        Task<BordroIcmalYuklemeSonucuDto> IcmalYukleAsync(int firmaId, int yil, Stream dosya, string dosyaAdi, CancellationToken ct = default);

        Task<BordroIcmalDto> IcmalGetirAsync(int firmaId, int yil, CancellationToken ct = default);

        Task IcmalSilAsync(int firmaId, int yil, CancellationToken ct = default);

        /// <summary>Kayıt yoksa varsayılan eşleme (<c>VarsayilanMi = true</c>); kayıt açılmaz.</summary>
        Task<BordroHesapEslemesiDto> EslemeGetirAsync(int firmaId, CancellationToken ct = default);

        /// <summary>Boş ve yinelenen kodları atar, kodları normalize ederek saklar; kaydedileni döner.</summary>
        Task<BordroHesapEslemesiDto> EslemeKaydetAsync(int firmaId, BordroHesapEslemesiDto dto, CancellationToken ct = default);

        /// <param name="karsilastirmaAyi">null: icmaldeki son ay.</param>
        Task<BordroMutabakatDto> MutabakatHesaplaAsync(int firmaId, int yil, int? karsilastirmaAyi, bool maasAyIcindeOdendi, CancellationToken ct = default);
    }
}
