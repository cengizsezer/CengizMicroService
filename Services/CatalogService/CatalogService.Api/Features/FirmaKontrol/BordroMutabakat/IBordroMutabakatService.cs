using CatalogService.Api.Features.FirmaKontrol.Dtos;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    /// <summary>
    /// Bordro Mutabakatı: icmal kalıcılığı, firma hesap eşlemesi ve mutabakat hesabı.
    /// Firma her çağrıda parametreden gelir (oturum bağlamı değil). Firma yoksa yazma ve
    /// mutabakat çağrıları <see cref="KeyNotFoundException"/> fırlatır.
    /// </summary>
    /// <summary>Yüklenen tek dosya: ad (uzantı biçim kapısıdır) ve içerik.</summary>
    public sealed record BordroIcmalDosyasi(string Ad, Stream Icerik);

    public interface IBordroMutabakatService
    {
        /// <summary>Tek dosya; <see cref="IcmalYukleAsync(int, int, IReadOnlyList{BordroIcmalDosyasi}, CancellationToken)"/> ile aynı kurallar.</summary>
        Task<BordroIcmalYuklemeSonucuDto> IcmalYukleAsync(int firmaId, int yil, Stream dosya, string dosyaAdi, CancellationToken ct = default);

        /// <summary>
        /// Dosyalar sırayla ve birbirinden bağımsız işlenir (her biri kendi SaveChanges'ı ile);
        /// hatalı dosya kaydedilmez, diğerlerini engellemez. Biçim dosyadan anlaşılır
        /// (<see cref="BordroIcmalDosyaOkuyucu"/>):
        /// - Luca aylık ücret bordrosu: yalnız o ay eklenir/güncellenir; dosya yılı
        ///   <paramref name="yil"/>'dan farklıysa hata.
        /// - 12 aylık icmal: firma-yılın mevcut ayları silinip dosyadakiler yazılır.
        /// </summary>
        Task<BordroIcmalYuklemeSonucuDto> IcmalYukleAsync(int firmaId, int yil, IReadOnlyList<BordroIcmalDosyasi> dosyalar, CancellationToken ct = default);

        Task<BordroIcmalDto> IcmalGetirAsync(int firmaId, int yil, CancellationToken ct = default);

        Task IcmalSilAsync(int firmaId, int yil, CancellationToken ct = default);

        /// <summary>
        /// Ayı "bordro yok" olarak işaretler: tutarlar ve personel 0, dosya adı
        /// <see cref="BordroMutabakatService.BordroYokDosyaAdi"/>. Ay doluysa üzerine yazar
        /// (onay istemcide). Güncel icmali döner.
        /// </summary>
        Task<BordroIcmalDto> IcmalAyBordroYokAsync(int firmaId, int yil, int ay, CancellationToken ct = default);

        /// <summary>Firma-yılın tek ayını siler; yoksa bir şey yapmaz.</summary>
        Task IcmalAySilAsync(int firmaId, int yil, int ay, CancellationToken ct = default);

        /// <summary>Kayıt yoksa varsayılan eşleme (<c>VarsayilanMi = true</c>); kayıt açılmaz.</summary>
        Task<BordroHesapEslemesiDto> EslemeGetirAsync(int firmaId, CancellationToken ct = default);

        /// <summary>Boş ve yinelenen kodları atar, kodları normalize ederek saklar; kaydedileni döner.</summary>
        Task<BordroHesapEslemesiDto> EslemeKaydetAsync(int firmaId, BordroHesapEslemesiDto dto, CancellationToken ct = default);

        /// <param name="karsilastirmaAyi">null: icmaldeki son ay.</param>
        Task<BordroMutabakatDto> MutabakatHesaplaAsync(int firmaId, int yil, int? karsilastirmaAyi, bool maasAyIcindeOdendi, CancellationToken ct = default);
    }
}
