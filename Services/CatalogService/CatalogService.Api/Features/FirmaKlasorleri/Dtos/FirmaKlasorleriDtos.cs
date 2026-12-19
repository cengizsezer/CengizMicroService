using CatalogService.Api.Features.FirmaKlasorleri.Domain;

namespace CatalogService.Api.Features.FirmaKlasorleri.Dtos
{
    public class KlasorAyarlariDto
    {
        public string KokYolu { get; set; } = string.Empty;
        public List<string> AltKlasorler { get; set; } = new();
        public List<string> SayilmayanDosyalar { get; set; } = new();
        public List<string> SayilmayanOnEkler { get; set; } = new();

        /// <summary>Ocak–Nisan: önceki yıl; Mayıs–Aralık: içinde bulunulan yıl.</summary>
        public int VarsayilanYil { get; set; }
    }

    /// <summary>Dönem seçicinin bir satırı; liste gösterim sırasındadır (Q1…Q4, en sonda Kurumlar).</summary>
    public class KlasorDonemiDto
    {
        public KlasorTuru Tur { get; set; }
        public int? Donem { get; set; }
        public string Etiket { get; set; } = string.Empty;

        /// <summary>Vergi Takvimi'nden; Q4'te ve takvimde satır yoksa boş.</summary>
        public DateTime? SonGun { get; set; }

        /// <summary>Bugünden son güne; geçmişse eksi.</summary>
        public int? KalanGun { get; set; }

        /// <summary>Ekrana yazılacak metin: "17.05.2026", "Şubat" ya da "Takvimde yok".</summary>
        public string SonGunMetni { get; set; } = string.Empty;
    }

    public enum FirmaKlasorDurum : byte
    {
        /// <summary>Firmanın klasör adı girilmemiş; taranmaz.</summary>
        KlasorAdiTanimsiz = 0,
        Taranmadi = 1,
        EksikVar = 2,
        Hazir = 3
    }

    public class FirmaKlasorOzetiDto
    {
        public int Yil { get; set; }
        public KlasorTuru Tur { get; set; }
        public int? Donem { get; set; }

        /// <summary>Seçili yılın bütün dönemleri, son günleriyle.</summary>
        public List<KlasorDonemiDto> Donemler { get; set; } = new();

        /// <summary>Listedeki firmaların en yeni taraması (UTC).</summary>
        public DateTime? SonTaramaZamani { get; set; }

        /// <summary>Yalnız aktif firmalar, kısa ada göre.</summary>
        public List<FirmaKlasorSatiriDto> Firmalar { get; set; } = new();
    }

    public class FirmaKlasorSatiriDto
    {
        public int FirmaId { get; set; }
        public string KisaAd { get; set; } = string.Empty;
        public string Unvan { get; set; } = string.Empty;
        public string? KlasorAdi { get; set; }

        /// <summary>Klasör adı boşken firmanın kısa adı. Yalnız öneridir; kullanıcı onaylamadan kaydedilmez.</summary>
        public string? OnerilenKlasorAdi { get; set; }

        /// <summary>Köke göreli dönem klasörü, "\" ile ayrılmış; klasör adı yoksa boş.</summary>
        public string? GoreliYol { get; set; }

        /// <summary>Gösterim için: kök yolu + göreli yol.</summary>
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

        /// <summary>Ayardaki klasörlerin tamamı, her biri bir kez.</summary>
        public List<KlasorDurumuDto> Klasorler { get; set; } = new();
    }

    public class KlasorAdiGuncelleDto
    {
        /// <summary>Boş gönderilirse ad kaldırılır.</summary>
        public string? KlasorAdi { get; set; }
    }
}
