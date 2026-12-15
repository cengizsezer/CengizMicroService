using WebApp.Shared.Dto.Muhasebe;

namespace WebApp.Application.Services.Interfaces
{
    /// <summary>
    /// Muhasebe modülü uçları (hesap planı). Yazma çağrıları sunucunun ürettiği
    /// Türkçe hata mesajını <c>Hata</c> alanıyla geri verir; ekranda bu mesaj gösterilir.
    /// </summary>
    public interface IMuhasebeApi
    {
        // ---- Hesap planı ----

        /// <summary>Ağacın tamamı; düz liste, koda göre sıralı.</summary>
        /// <summary>
        /// Geçerli firmaya tekdüzen hesap planını yükler. Başarısızlıkta sunucunun
        /// açıkladığı mesaj döner (plan zaten dolu, şablon dosyası yok…) — KARARLAR §84.
        /// </summary>
        Task<(bool Basarili, int Adet, string? Mesaj)> TekDuzenPlaniYukleAsync(CancellationToken ct = default);

        Task<List<HesapPlaniDto>> GetHesapPlaniAsync(CancellationToken ct = default);

        /// <summary>
        /// Hesap planı + isteğin gerçekten başarılı olup olmadığı.
        ///
        /// <see cref="GetHesapPlaniAsync"/> her hatayı yutup boş liste döndüğü için
        /// 401/500/zaman aşımı ile "veri yok" ekranda ayırt edilemiyordu; sayfa iki durumu
        /// ayrı mesajla göstersin diye bu metot eklendi (bkz. KARARLAR §83).
        /// </summary>
        Task<(List<HesapPlaniDto> Liste, bool Basarili)> GetHesapPlaniSonucAsync(CancellationToken ct = default);

        Task<HesapPlaniDto?> GetHesapAsync(int id, CancellationToken ct = default);

        /// <summary>Üst hesabın altındaki ilk boş kod; ekleme diyaloğu bununla açılır.</summary>
        Task<(SonrakiKodDto? Veri, string? Hata)> GetSonrakiKodAsync(int ustId, CancellationToken ct = default);

        /// <summary>Grubun altındaki kullanılmamış kebir kodları (iş kuralı 7).</summary>
        Task<(List<BosKebirDto>? Veri, string? Hata)> GetBosKebirlerAsync(int grupId, CancellationToken ct = default);

        /// <summary>Banka muavini açarken kullanılan TCMB EFT katılımcı listesi.</summary>
        Task<List<BankaKoduDto>> GetBankaKodlariAsync(CancellationToken ct = default);

        Task<(HesapPlaniDto? Veri, string? Hata)> CreateHesapAsync(HesapPlaniCreateDto dto, CancellationToken ct = default);

        Task<(HesapPlaniDto? Veri, string? Hata)> UpdateHesapAsync(int id, HesapPlaniUpdateDto dto, CancellationToken ct = default);

        /// <summary>Hesabı ve alt ağacını pasife çeker (iş kuralı 8).</summary>
        Task<(HesapPlaniDto? Veri, string? Hata)> PasifeAlAsync(int id, CancellationToken ct = default);

        /// <summary>Fiş girişi seçim listesi: yalnızca hareket gören ve aktif hesaplar (iş kuralı 14).</summary>
        Task<List<HesapPlaniDto>> GetHareketGorenlerAsync(CancellationToken ct = default);
    }
}
