using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>
    /// CatalogService "firma-kontrol" endpoint'lerine erişim (kontrol maddesi durumları
    /// + özel maddeler). Auth+tenant header pipeline'lı HttpClient üzerinden gider.
    /// </summary>
    /// <summary>Yüklenecek bordro dosyası: ad (uzantı sunucuda biçim kapısıdır) ve içerik.</summary>
    public sealed record BordroYuklenecekDosya(string Ad, Stream Icerik);

    public interface IFirmaKontrolApiClient
    {
        Task<List<FirmaKontrolMaddeDto>> GetMaddelerAsync(int firmaId, CancellationToken ct = default);
        Task UpsertMaddeAsync(int firmaId, FirmaKontrolMaddeUpsertDto dto, CancellationToken ct = default);
        Task<FirmaKontrolMaddeDto> AddOzelAsync(int firmaId, OzelMaddeCreateDto dto, CancellationToken ct = default);
        Task<FirmaKontrolMaddeDto> UpdateOzelAsync(int firmaId, long id, OzelMaddeUpdateDto dto, CancellationToken ct = default);
        Task DeleteOzelAsync(int firmaId, long id, CancellationToken ct = default);

        // ── Ham mizan ───────────────────────────────────────────────────────
        Task<List<FirmaKontrolMizanSatirDto>> GetMizanAsync(int firmaId, int yil, CancellationToken ct = default);

        /// <summary>
        /// Saklı hesap kırılım ağaçları (her iki dönem). Ağacı olmayan dönem listede yer almaz;
        /// eski yüklemelerde ağaç bulunmaması hata değildir.
        /// </summary>
        Task<List<FirmaKontrolMizanAgacDto>> GetMizanAgacAsync(int firmaId, int yil, CancellationToken ct = default);
        Task SaveMizanAsync(int firmaId, MizanKaydetRequest req, CancellationToken ct = default);
        Task DeleteMizanAsync(int firmaId, int yil, CancellationToken ct = default);

        // ── Mizan hesap notları ─────────────────────────────────────────────

        /// <summary>Kalıcı notlar + verilen yılın dönem notları. yil null ise tümü.</summary>
        Task<List<MizanNotuDto>> GetMizanNotlariAsync(int firmaId, int? yil, CancellationToken ct = default);

        Task<MizanNotuDto> UpsertMizanNotuAsync(int firmaId, MizanNotuUpsertDto dto, CancellationToken ct = default);

        /// <summary>Mevcut notu Id ile günceller; tip (kalıcı ↔ dönem) burada değişebilir.</summary>
        Task<MizanNotuDto> GuncelleMizanNotuAsync(int firmaId, long id, MizanNotuGuncelleDto dto, CancellationToken ct = default);

        /// <summary>"Güncel say": not metnine dokunmadan snapshot'ı güncel bakiyeyle tazeler.</summary>
        Task<MizanNotuDto> SnapshotYenileAsync(int firmaId, long id, CancellationToken ct = default);

        Task DeleteMizanNotuAsync(int firmaId, long id, CancellationToken ct = default);

        /// <summary>Kaynak yılın, hedef yılda karşılığı olmayan dönem notları.</summary>
        Task<List<MizanNotuDto>> GetDevirAdaylariAsync(int firmaId, int kaynakYil, int hedefYil, CancellationToken ct = default);

        /// <summary>Seçilen notları hedef yıla kopyalar; oluşan yeni notlar döner.</summary>
        Task<List<MizanNotuDto>> DevretMizanNotlariAsync(int firmaId, MizanNotuDevirRequest req, CancellationToken ct = default);

        // ── Vergi paneli girdileri ──────────────────────────────────────────
        Task<FirmaKontrolVergiDto?> GetVergiAsync(int firmaId, int donem, int yil, CancellationToken ct = default);
        Task SaveVergiAsync(int firmaId, FirmaKontrolVergiDto dto, CancellationToken ct = default);

        // ── Bordro Mutabakatı ───────────────────────────────────────────────

        /// <summary>
        /// Bir ya da birden çok bordro dosyasını (.xls/.xlsx) tek istekte yükler; sonuç dosya
        /// bazındadır (<c>Dosyalar</c>). Ayrıştırma hatası istisna DEĞİLDİR: hiçbir dosya
        /// kaydedilmediyse <c>Basarili = false</c> ve <c>Hatalar</c> dolu döner. Uzantı/boyut reddi
        /// ve diğer HTTP hataları <see cref="WebApp.Application.Services.Yonetim.ApiClientException"/> fırlatır.
        /// </summary>
        Task<BordroIcmalYuklemeSonucuDto> YukleBordroIcmalAsync(int firmaId, int yil, IReadOnlyList<BordroYuklenecekDosya> dosyalar, CancellationToken ct = default);

        /// <summary>Yüklenmemişse <c>Aylar</c> boş döner.</summary>
        Task<BordroIcmalDto> GetBordroIcmalAsync(int firmaId, int yil, CancellationToken ct = default);

        Task DeleteBordroIcmalAsync(int firmaId, int yil, CancellationToken ct = default);

        /// <summary>Firma-yılın tek ayını siler ("bordro yok" işaretini kaldırmak da budur).</summary>
        Task DeleteBordroIcmalAyiAsync(int firmaId, int yil, int ay, CancellationToken ct = default);

        /// <summary>Ayı "bu ay bordro yok" işaretler (tutarlar 0); dolu ayın üzerine yazar. Güncel icmali döner.</summary>
        Task<BordroIcmalDto> BordroYokIsaretleAsync(int firmaId, int yil, int ay, CancellationToken ct = default);

        /// <summary>Kayıt yoksa varsayılan eşleme (<c>VarsayilanMi = true</c>).</summary>
        Task<BordroHesapEslemesiDto> GetBordroEslemesiAsync(int firmaId, CancellationToken ct = default);

        Task<BordroHesapEslemesiDto> SaveBordroEslemesiAsync(int firmaId, BordroHesapEslemesiDto dto, CancellationToken ct = default);

        /// <summary>Eksik icmal/mizan istisna değildir; <c>Hatalar</c>'da gelir. ay null: icmaldeki son ay.</summary>
        Task<BordroMutabakatDto> GetBordroMutabakatAsync(int firmaId, int yil, int? ay, bool maasOdendi, CancellationToken ct = default);
    }
}
