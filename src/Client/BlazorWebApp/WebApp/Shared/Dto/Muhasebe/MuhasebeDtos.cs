namespace WebApp.Shared.Dto.Muhasebe
{
    /// <summary>Hesabın ağaçtaki seviyesi/rolü. Sunucudaki <c>HesapTuru</c> ile aynı sayısal değerler.</summary>
    public enum HesapTuru : byte
    {
        Sinif = 1,
        Grup = 2,
        Kebir = 3,
        Muavin = 4
    }

    /// <summary>Hesabın bakiye karakteri. Sunucudaki <c>HesapKarakter</c> ile aynı sayısal değerler.</summary>
    public enum HesapKarakter : byte
    {
        Aktif = 1,
        Pasif = 2,
        Gelir = 3,
        Gider = 4,
        Maliyet = 5,
        Nazim = 6
    }

    /// <summary>
    /// Hesap planı düğümü. Sunucu düz liste döner; ağaç <see cref="UstHesapId"/> üzerinden
    /// istemcide kurulur ve <see cref="Cocuklar"/> doldurulur.
    /// </summary>
    public class HesapPlaniDto
    {
        public int Id { get; set; }
        public int? UstHesapId { get; set; }
        public string Kod { get; set; } = string.Empty;
        public string KodDuz { get; set; } = string.Empty;
        public string SegmentKod { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;
        public byte Seviye { get; set; }
        public HesapTuru HesapTuru { get; set; }
        public HesapKarakter Karakter { get; set; }
        public bool HareketGorur { get; set; }
        public bool SistemHesabi { get; set; }
        public string? ParaBirimi { get; set; }
        public string? BankaKodu { get; set; }
        public string? Iban { get; set; }

        /// <summary>Materialized path, ör. "/1/2/". Ata hesap Id'lerini içerir.</summary>
        public string Yol { get; set; } = string.Empty;

        public bool Aktif { get; set; }

        /// <summary>İstemcide doldurulur; sunucu boş döner.</summary>
        public List<HesapPlaniDto> Cocuklar { get; set; } = new();
    }

    /// <summary>
    /// Hesap ekleme isteği. Tam kod gönderilmez (iş kuralı 3): üst hesap ve yalnızca
    /// son segment gönderilir, tam kodu sunucu birleştirir. Karakter gönderilmez,
    /// üst hesaptan miras alınır (iş kuralı 5).
    /// </summary>
    public class HesapPlaniCreateDto
    {
        public int? UstHesapId { get; set; }
        public string Segment { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;
        public bool HareketGorur { get; set; } = true;
        public string? ParaBirimi { get; set; }
        public string? BankaKodu { get; set; }
        public string? Iban { get; set; }
    }

    /// <summary>Hesap güncelleme isteği. <see cref="Segment"/> boşsa kod değişmez.</summary>
    public class HesapPlaniUpdateDto
    {
        public string Ad { get; set; } = string.Empty;
        public string? Segment { get; set; }
        public bool HareketGorur { get; set; }
        public string? ParaBirimi { get; set; }
        public string? BankaKodu { get; set; }
        public string? Iban { get; set; }
    }

    /// <summary>
    /// Üst hesabın altındaki ilk boş kod. Ekleme diyaloğu bununla açılır; ayrıca
    /// <see cref="Kod"/> ile <see cref="Segment"/> farkından kod öneki ve segment
    /// uzunluğu çıkarılır, böylece istemci kod maskesini bilmek zorunda kalmaz.
    /// </summary>
    public class SonrakiKodDto
    {
        public int UstHesapId { get; set; }
        public byte Seviye { get; set; }
        public string Segment { get; set; } = string.Empty;
        public string Kod { get; set; } = string.Empty;
    }

    /// <summary>Bir grubun altında kullanılmamış kebir kodu (iş kuralı 7).</summary>
    public class BosKebirDto
    {
        public string Segment { get; set; } = string.Empty;
        public string Kod { get; set; } = string.Empty;
    }

    /// <summary>
    /// TCMB EFT katılımcı kodu. Liste API'nin <c>banka-kodlari</c> ucundan gelir;
    /// istemcide kopya tutulmaz.
    /// </summary>
    public class BankaKoduDto
    {
        public string Kod { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;

        /// <summary>Açılır listede gösterilen etiket.</summary>
        public string Etiket => $"{Kod} — {Ad}";
    }
}
