namespace WebApp.Shared.Dto.FirmaKontrol
{
    // CatalogService Features/FirmaKontrol/Dtos/BordroMutabakatDtos.cs ile aynı şekil (istemci kopyası;
    // proje referansı yok). Enum'lar API'de sayı olarak gelir.

    /// <summary>Sunucudaki TesvikKayitSekli ile aynı değerler.</summary>
    public enum TesvikKayitSekli
    {
        GiderdenDusulur = 0,
        Gelir602 = 1
    }

    /// <summary>Sunucudaki MutabakatHesapGrubu ile aynı değerler.</summary>
    public enum MutabakatHesapGrubu
    {
        PersonelGideri = 0,
        TesvikGeliri602 = 1,
        PersoneleBorclar335 = 2,
        OdenecekVergiler360 = 3,
        OdenecekSgk361 = 4
    }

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

        /// <summary>Bu ayın geldiği dosya (aylık bordrolarda her ay kendi dosyasından).</summary>
        public string DosyaAdi { get; set; } = string.Empty;

        /// <summary>UTC.</summary>
        public DateTime YuklenmeTarihi { get; set; }

        /// <summary>Ay "bu ay bordro yok" olarak işaretli (tutarlar 0, dosyadan gelmedi).</summary>
        public bool BordroYok { get; set; }
    }

    public class BordroIcmalDto
    {
        public int Yil { get; set; }

        /// <summary>Tek dosyaysa adı, aylar farklı dosyalardansa "N dosya".</summary>
        public string? DosyaAdi { get; set; }
        public DateTime? YuklenmeTarihi { get; set; }
        public List<BordroIcmalAyDto> Aylar { get; set; } = new();
    }

    /// <summary>
    /// Yükleme sonucu (bir ya da birden çok dosya). Basarili: en az bir dosya kaydedildi.
    /// Dosya bazında sonuç <see cref="Dosyalar"/>'da.
    /// </summary>
    public class BordroIcmalYuklemeSonucuDto
    {
        public bool Basarili { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
        public List<BordroIcmalDosyaSonucuDto> Dosyalar { get; set; } = new();
        public BordroIcmalDto? Icmal { get; set; }
    }

    public class BordroIcmalDosyaSonucuDto
    {
        public string DosyaAdi { get; set; } = string.Empty;

        /// <summary>"LucaAylik" ya da "YillikIcmal"; dosya hiç okunamadıysa null.</summary>
        public string? Bicim { get; set; }

        public List<int> Aylar { get; set; } = new();
        public bool Kaydedildi { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
    }

    public class TurKoduEslemesiDto
    {
        public string Kod { get; set; } = string.Empty;
        public List<string> Hesaplar { get; set; } = new();
    }

    public class BordroHesapEslemesiDto
    {
        public List<string> GiderHesaplari { get; set; } = new();
        public List<string> GvHesaplari { get; set; } = new();
        public List<string> DvHesaplari { get; set; } = new();
        public List<string> SgkHesaplari { get; set; } = new();
        public List<string> NetHesaplari { get; set; } = new();
        public List<string> TesvikGelirHesaplari { get; set; } = new();

        // Yalnız Luca muavinli mutabakatlarda kullanılır; boş muhtasar/KDV listesi "varsayılan kural" demektir.
        public List<string> HaricHesaplar { get; set; } = new();
        public List<string> MuhtasarHesaplari { get; set; } = new();
        public List<string> OdenecekKdvHesaplari { get; set; } = new();

        /// <summary>MUHSGK tür kodu → 360 alt hesapları. İstekte null: kayıtlı değer korunur.</summary>
        public List<TurKoduEslemesiDto>? MuhtasarTurKodlari { get; set; }
        public TesvikKayitSekli TesvikKayitSekli { get; set; } = TesvikKayitSekli.GiderdenDusulur;

        /// <summary>Yanıtta: firma için kayıt yok, varsayılan gösteriliyor.</summary>
        public bool VarsayilanMi { get; set; }

        public DateTime? GuncellenmeTarihi { get; set; }
    }

    public class MutabakatSatiriDto
    {
        public MutabakatHesapGrubu HesapGrubu { get; set; }
        public string HesapGrubuAdi { get; set; } = string.Empty;
        public string Aciklama { get; set; } = string.Empty;
        public decimal Beklenen { get; set; }

        /// <summary>Hesabın kendi yönünde. Mizanda yoksa null.</summary>
        public decimal? MizanBakiyesi { get; set; }

        public decimal? Fark { get; set; }
        public bool Tutuyor { get; set; }

        /// <summary>Eksik ay yüzünden hesaplanmadı; <see cref="Beklenen"/> anlamsız, gösterilmez.</summary>
        public bool EksikAyVar { get; set; }
    }

    public class BordroMutabakatDto
    {
        public int Yil { get; set; }
        public int? KarsilastirmaAyi { get; set; }
        public bool MaasAyIcindeOdendi { get; set; }
        public TesvikKayitSekli TesvikKayitSekli { get; set; }
        public bool Gecerli { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
        public List<MutabakatSatiriDto> Satirlar { get; set; } = new();
        public DateTime? MizanYuklenmeTarihi { get; set; }
        public DateTime? IcmalYuklenmeTarihi { get; set; }
        public string? IcmalDosyaAdi { get; set; }
        public List<int> YukluAylar { get; set; } = new();
    }
}
