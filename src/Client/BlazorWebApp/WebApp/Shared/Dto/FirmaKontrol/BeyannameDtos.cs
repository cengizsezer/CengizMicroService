namespace WebApp.Shared.Dto.FirmaKontrol
{
    // CatalogService Features/FirmaKontrol/Dtos/BeyannameDtos.cs ile aynı şekil (istemci kopyası). Enum sayı olarak gelir.

    public enum BeyannameTuru
    {
        /// <summary>Belge okunamadı ya da desteklenmiyor.</summary>
        Bilinmiyor = 0,
        Kdv1 = 1,
        Muhsgk = 2
    }

    public enum BeyannameDurumu
    {
        /// <summary>Kaydedilebilir.</summary>
        Hazir = 0,

        /// <summary>Bu ay için kayıt var; yalnız kullanıcı onaylarsa üzerine yazılır.</summary>
        KayitVar = 1,

        /// <summary>Firma bulunamadı, elle seçilecek.</summary>
        FirmaSec = 2,

        /// <summary>Elle seçilen firma belgedekine benzemiyor.</summary>
        OnayGerekli = 3,

        ZatenKayitli = 4,
        AyniDosya = 5,
        Desteklenmiyor = 6,
        Reddedildi = 7,
        Kaydedildi = 8,

        /// <summary>Kullanıcı "ek beyan" dedi; saklanmaz.</summary>
        EkBeyan = 9
    }

    /// <summary>Bir dosyanın önizleme satırı. Kimlik numarası yalnız maskeli (TCKN) ya da VKN olarak yazılır.</summary>
    public class BeyannameSatiriDto
    {
        /// <summary>Gönderilen dosyalar içindeki sıra (0'dan).</summary>
        public int Sira { get; set; }
        public string Dosya { get; set; } = string.Empty;
        public BeyannameTuru Tur { get; set; }
        public BeyannameDurumu Durum { get; set; }
        public List<string> Aciklamalar { get; set; } = new();

        public string BelgeUnvani { get; set; } = string.Empty;
        public string BelgeKimligi { get; set; } = string.Empty;
        public int? FirmaId { get; set; }
        public string? FirmaUnvani { get; set; }

        /// <summary>Firma VKN'den bulunamadı; kullanıcı seçer.</summary>
        public bool FirmaSecilebilir { get; set; }

        public int? Yil { get; set; }
        public int? Ay { get; set; }
        public DateTime? OnayZamani { get; set; }

        // ---- Yalnız KDV1 ----

        public decimal? OncekiDevreden { get; set; }
        public decimal? Indirilecek { get; set; }
        public decimal? SorumluIndirim { get; set; }
        public decimal? ToplamKdv { get; set; }
        public decimal? Odenecek { get; set; }
        public decimal? SonrakiDevreden { get; set; }
        public decimal? Tecil { get; set; }
        public decimal? Iade { get; set; }
        public decimal? IstisnaTeslim { get; set; }
        public decimal? TeslimBedeli { get; set; }

        // ---- Yalnız MUHSGK ---- (Tecil, Iade ortak)

        /// <summary>"AYLIK" ya da "3 AYLIK".</summary>
        public string? DonemTipi { get; set; }
        public List<TurKoduTutariDto> TurKodlari { get; set; } = new();
        public decimal? ToplamGayrisafi { get; set; }
        public decimal? ToplamKesinti { get; set; }
        public decimal? Terkin { get; set; }
        public decimal? Mahsup { get; set; }
        public decimal? OdenecekDamga { get; set; }

        /// <summary>Ödenecek vergi + ödenecek damga.</summary>
        public decimal? OdenecekToplam { get; set; }
        public decimal? PrimeEsasKazanc { get; set; }
        public int? CalisanSayisi { get; set; }

        /// <summary>Aynı ay için başka bir MUHSGK var: "öncekinin yerine geçer" açıkça onaylanmalı.</summary>
        public bool YerineGecerGerekli { get; set; }

        /// <summary>Aynı ayın öteki MUHSGK'ları: kayıtlı olan ve bu seçimdekiler.</summary>
        public List<OtekiBeyannameDto> Otekiler { get; set; } = new();

        /// <summary>Aynı firma ve ay için saklanan bilgi.</summary>
        public MevcutBeyannameDto? Mevcut { get; set; }

        /// <summary>Aynı ay için gelenler ve kayıtlı olan arasında onay zamanı en yeni olan bu.</summary>
        public bool Onerilen { get; set; }
    }

    public class TurKoduTutariDto
    {
        public string Kod { get; set; } = string.Empty;
        public decimal Gayrisafi { get; set; }
        public decimal Kesinti { get; set; }
    }

    public class OtekiBeyannameDto
    {
        /// <summary>"Kayıtlı" ya da dosya adı.</summary>
        public string Baslik { get; set; } = string.Empty;
        public DateTime? OnayZamani { get; set; }
        public decimal ToplamGayrisafi { get; set; }
        public decimal ToplamKesinti { get; set; }
        public decimal OdenecekDamga { get; set; }
        public decimal OdenecekToplam { get; set; }
    }

    public class MevcutBeyannameDto
    {
        /// <summary>null: tutarlar elle girilmiş.</summary>
        public DateTime? OnayZamani { get; set; }
        public decimal? Indirilecek { get; set; }
        public decimal? ToplamKdv { get; set; }
        public decimal? SonrakiDevreden { get; set; }
        public decimal? Odenecek { get; set; }

        /// <summary>MUHSGK: elle girilmiş muhtasar toplamı.</summary>
        public decimal? ElleToplam { get; set; }

        /// <summary>Kullanıcının gördüğü kayıt hâlâ aynı mı; üzerine yazarken geri gönderilir.</summary>
        public string Damga { get; set; } = string.Empty;
    }

    /// <summary>Kullanıcının bir dosya için verdiği karar.</summary>
    public class BeyannameSecimiDto
    {
        public int Sira { get; set; }

        /// <summary>Yalnız firması VKN'den bulunamayan dosyada kullanılır.</summary>
        public int? FirmaId { get; set; }
        public bool Onay { get; set; }
        public bool Kaydet { get; set; }

        /// <summary>Üzerine yazılması onaylanan kaydın <see cref="MevcutBeyannameDto.Damga"/> değeri; null = onay yok.</summary>
        public string? UzerineYazDamgasi { get; set; }

        /// <summary>MUHSGK: "bu belge öncekinin yerine geçer" onaylandı.</summary>
        public bool YerineGecer { get; set; }

        /// <summary>MUHSGK: kullanıcı bunun ek beyan olduğunu söyledi.</summary>
        public bool EkBeyan { get; set; }
    }
}
