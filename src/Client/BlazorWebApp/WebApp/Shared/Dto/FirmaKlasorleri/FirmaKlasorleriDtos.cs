namespace WebApp.Shared.Dto.FirmaKlasorleri
{
    // CatalogService Features/FirmaKlasorleri/Dtos ile aynı biçim; enum değerleri ortak.

    public enum KlasorTuru : byte
    {
        Gecici = 1,
        Kurumlar = 2
    }

    public enum FirmaKlasorDurum : byte
    {
        KlasorAdiTanimsiz = 0,
        Taranmadi = 1,
        EksikVar = 2,
        Hazir = 3
    }

    public class KlasorAyarlariDto
    {
        /// <summary>Yalnız gösterim; tarayıcı seçilen klasörün tam yolunu vermez.</summary>
        public string KokYolu { get; set; } = string.Empty;
        public List<string> AltKlasorler { get; set; } = new();
        public List<string> SayilmayanDosyalar { get; set; } = new();
        public List<string> SayilmayanOnEkler { get; set; } = new();
        public int VarsayilanYil { get; set; }
    }

    public class KlasorDonemiDto
    {
        public KlasorTuru Tur { get; set; }
        public int? Donem { get; set; }
        public string Etiket { get; set; } = string.Empty;
        public DateTime? SonGun { get; set; }
        public int? KalanGun { get; set; }
        public string SonGunMetni { get; set; } = string.Empty;
    }

    public class FirmaKlasorOzetiDto
    {
        public int Yil { get; set; }
        public KlasorTuru Tur { get; set; }
        public int? Donem { get; set; }
        public List<KlasorDonemiDto> Donemler { get; set; } = new();
        public DateTime? SonTaramaZamani { get; set; }
        public List<FirmaKlasorSatiriDto> Firmalar { get; set; } = new();
    }

    public class FirmaKlasorSatiriDto
    {
        public int FirmaId { get; set; }
        public string KisaAd { get; set; } = string.Empty;
        public string Unvan { get; set; } = string.Empty;
        public string? KlasorAdi { get; set; }
        public string? OnerilenKlasorAdi { get; set; }
        public string? GoreliYol { get; set; }
        public string? TamYol { get; set; }
        public FirmaKlasorDurum Durum { get; set; }
        public KlasorTaramaDto? SonTarama { get; set; }
    }

    public class KlasorTaramaDto
    {
        public int Id { get; set; }
        public DateTime TaramaZamani { get; set; }
        public int Dolu { get; set; }
        public int Eksik { get; set; }
        public int Toplam { get; set; }
        public List<KlasorDurumuDto> Klasorler { get; set; } = new();
    }

    public class KlasorDurumuDto
    {
        public string Ad { get; set; } = string.Empty;
        public bool Var { get; set; }
        public int DosyaSayisi { get; set; }
        public DateTimeOffset? EnYeniDosyaTarihi { get; set; }
    }

    public class KlasorTaramaKaydetDto
    {
        public int FirmaId { get; set; }
        public int Yil { get; set; }
        public KlasorTuru Tur { get; set; }
        public int? Donem { get; set; }
        public List<KlasorDurumuDto> Klasorler { get; set; } = new();
    }

    public class KlasorAdiGuncelleDto
    {
        public string? KlasorAdi { get; set; }
    }
}
