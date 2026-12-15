using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;

namespace CatalogService.Api.Features.FirmaKontrol.Dtos
{
    // Bordro Mutabakatı uç DTO'ları. İstemci (WebApp) kendi kopyasını tutar; proje referansı yok.
    // Enum'lar API'de sayı olarak serileşir (global JsonStringEnumConverter yok); satır grubu
    // istemci kolaylığı için ayrıca metin olarak da verilir.

    public class BordroIcmalAyDto
    {
        public int Ay { get; set; }
        public int PersonelSayisi { get; set; }
        public decimal Brut { get; set; }
        public decimal SgkIsci { get; set; }
        public decimal IssizlikIsci { get; set; }
        public decimal SgkIsveren { get; set; }
        public decimal IssizlikIsveren { get; set; }
        public decimal TesvikIndirimi { get; set; }
        public decimal OdenecekGv { get; set; }
        public decimal OdenecekDv { get; set; }
        public decimal Net { get; set; }
    }

    /// <summary>Bir firma-yılın kayıtlı icmali. Yüklenmemişse <see cref="Aylar"/> boş, tarih/ad null.</summary>
    public class BordroIcmalDto
    {
        public int Yil { get; set; }
        public string? DosyaAdi { get; set; }
        public DateTime? YuklenmeTarihi { get; set; }
        public List<BordroIcmalAyDto> Aylar { get; set; } = new();
    }

    /// <summary>
    /// Icmal yükleme sonucu. <see cref="Basarili"/> false ise hiçbir şey kaydedilmemiştir ve
    /// <see cref="Hatalar"/> nedenini söyler; <see cref="Uyarilar"/> her iki durumda da gelebilir.
    /// </summary>
    public class BordroIcmalYuklemeSonucuDto
    {
        public bool Basarili { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();

        /// <summary>Başarılıysa kaydedilen icmal.</summary>
        public BordroIcmalDto? Icmal { get; set; }
    }

    public class BordroHesapEslemesiDto
    {
        public List<string> GiderHesaplari { get; set; } = new();
        public List<string> GvHesaplari { get; set; } = new();
        public List<string> DvHesaplari { get; set; } = new();
        public List<string> SgkHesaplari { get; set; } = new();
        public List<string> NetHesaplari { get; set; } = new();
        public List<string> TesvikGelirHesaplari { get; set; } = new();

        /// <summary>0 = GiderdenDusulur, 1 = Gelir602.</summary>
        public TesvikKayitSekli TesvikKayitSekli { get; set; } = TesvikKayitSekli.GiderdenDusulur;

        /// <summary>Yanıtta: firma için kayıt yok, varsayılan eşleme gösteriliyor. İstekte yok sayılır.</summary>
        public bool VarsayilanMi { get; set; }

        /// <summary>Yanıtta: son kaydetme (UTC). Varsayılanda null. İstekte yok sayılır.</summary>
        public DateTime? GuncellenmeTarihi { get; set; }
    }

    public class MutabakatSatiriDto
    {
        /// <summary><see cref="MutabakatHesapGrubu"/> sayı değeri.</summary>
        public MutabakatHesapGrubu HesapGrubu { get; set; }

        /// <summary>Enum adı ("OdenecekSgk361" gibi).</summary>
        public string HesapGrubuAdi { get; set; } = string.Empty;

        public string Aciklama { get; set; } = string.Empty;
        public decimal Beklenen { get; set; }

        /// <summary>Hesabın kendi yönünde (alacak hesapları pozitif). Mizanda yoksa null.</summary>
        public decimal? MizanBakiyesi { get; set; }

        /// <summary>MizanBakiyesi − Beklenen. Mizanda yoksa null.</summary>
        public decimal? Fark { get; set; }

        public bool Tutuyor { get; set; }
    }

    public class BordroMutabakatDto
    {
        public int Yil { get; set; }

        /// <summary>Kullanılan karşılaştırma ayı (istekte boşsa icmaldeki son ay). Icmal yoksa null.</summary>
        public int? KarsilastirmaAyi { get; set; }

        public bool MaasAyIcindeOdendi { get; set; }
        public TesvikKayitSekli TesvikKayitSekli { get; set; }

        /// <summary>Hatalar doluysa <see cref="Satirlar"/> boştur.</summary>
        public bool Gecerli { get; set; }

        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
        public List<MutabakatSatiriDto> Satirlar { get; set; } = new();

        /// <summary>Cari mizanın yüklenme anı (UTC). Bilgi amaçlı; mizan tarihi değildir.</summary>
        public DateTime? MizanYuklenmeTarihi { get; set; }

        public DateTime? IcmalYuklenmeTarihi { get; set; }
        public string? IcmalDosyaAdi { get; set; }
        public List<int> YukluAylar { get; set; } = new();
    }
}
