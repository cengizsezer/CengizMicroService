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

        /// <summary>Bu ayın geldiği dosya (aylık Luca bordrolarında aylar farklı dosyalardan gelir).</summary>
        public string DosyaAdi { get; set; } = string.Empty;

        /// <summary>Bu ayın yüklendiği an (UTC).</summary>
        public DateTime YuklenmeTarihi { get; set; }

        /// <summary>Ay "bu ay bordro yok" olarak işaretli (tüm tutarlar 0, dosyadan gelmedi).</summary>
        public bool BordroYok { get; set; }
    }

    /// <summary>Bir firma-yılın kayıtlı icmali. Yüklenmemişse <see cref="Aylar"/> boş, tarih/ad null.</summary>
    public class BordroIcmalDto
    {
        public int Yil { get; set; }

        /// <summary>
        /// Tüm aylar tek dosyadansa o dosyanın adı; aylar farklı dosyalardansa "N dosya".
        /// Ay bazında kaynak için <see cref="BordroIcmalAyDto.DosyaAdi"/>.
        /// </summary>
        public string? DosyaAdi { get; set; }
        public DateTime? YuklenmeTarihi { get; set; }
        public List<BordroIcmalAyDto> Aylar { get; set; } = new();
    }

    /// <summary>
    /// Icmal yükleme sonucu (bir ya da birden çok dosya). Her dosya ayrı işlenir; birinin
    /// hatası diğerlerini engellemez — dosya bazında sonuç <see cref="Dosyalar"/>'da.
    /// <see cref="Basarili"/>: en az bir dosya kaydedildi. <see cref="Hatalar"/> /
    /// <see cref="Uyarilar"/>: tüm dosyalarınkiler (birden çok dosyada "dosya adı: " önekli).
    /// </summary>
    public class BordroIcmalYuklemeSonucuDto
    {
        public bool Basarili { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();

        public List<BordroIcmalDosyaSonucuDto> Dosyalar { get; set; } = new();

        /// <summary>İşlemden sonra firma-yılın kayıtlı icmali (en az bir dosya kaydedildiyse).</summary>
        public BordroIcmalDto? Icmal { get; set; }
    }

    /// <summary>Tek dosyanın yükleme sonucu. Kaydedilmediyse <see cref="Hatalar"/> nedenini söyler.</summary>
    public class BordroIcmalDosyaSonucuDto
    {
        public string DosyaAdi { get; set; } = string.Empty;

        /// <summary>"LucaAylik" ya da "YillikIcmal"; dosya hiç okunamadıysa null.</summary>
        public string? Bicim { get; set; }

        /// <summary>Dosyadaki aylar (1-12). Luca aylıkta tek ay.</summary>
        public List<int> Aylar { get; set; } = new();

        public bool Kaydedildi { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
    }

    public class BordroHesapEslemesiDto
    {
        public List<string> GiderHesaplari { get; set; } = new();
        public List<string> GvHesaplari { get; set; } = new();
        public List<string> DvHesaplari { get; set; } = new();
        public List<string> SgkHesaplari { get; set; } = new();
        public List<string> NetHesaplari { get; set; } = new();
        public List<string> TesvikGelirHesaplari { get; set; } = new();

        // Yalnız Luca muavinli mutabakatlarda kullanılır. İstekte null: kayıtlı değer korunur (bu alanları bilmeyen istemci silmesin).
        public List<string>? HaricHesaplar { get; set; }

        /// <summary>Boş: varsayılan kural (360 altında, adında KDV, Geçici, Kurumlar, Sözleşme geçmeyenler).</summary>
        public List<string>? MuhtasarHesaplari { get; set; }

        /// <summary>Boş: varsayılan kural (360 altında, adında KDV geçenler).</summary>
        public List<string>? OdenecekKdvHesaplari { get; set; }

        /// <summary>MUHSGK tür kodu → 360 alt hesapları; hesabı seçilmemiş kod yoktur.</summary>
        public List<TurKoduEslemesiDto>? MuhtasarTurKodlari { get; set; }

        /// <summary>0 = GiderdenDusulur, 1 = Gelir602.</summary>
        public TesvikKayitSekli TesvikKayitSekli { get; set; } = TesvikKayitSekli.GiderdenDusulur;

        /// <summary>Yanıtta: firma için kayıt yok, varsayılan eşleme gösteriliyor. İstekte yok sayılır.</summary>
        public bool VarsayilanMi { get; set; }

        /// <summary>Yanıtta: son kaydetme (UTC). Varsayılanda null. İstekte yok sayılır.</summary>
        public DateTime? GuncellenmeTarihi { get; set; }
    }

    public class TurKoduEslemesiDto
    {
        public string Kod { get; set; } = string.Empty;
        public List<string> Hesaplar { get; set; } = new();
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

        /// <summary>Eksik ay yüzünden hesaplanmadı (7'li gider, 602): <see cref="Beklenen"/> anlamsız (0), <see cref="Fark"/> null.</summary>
        public bool EksikAyVar { get; set; }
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
