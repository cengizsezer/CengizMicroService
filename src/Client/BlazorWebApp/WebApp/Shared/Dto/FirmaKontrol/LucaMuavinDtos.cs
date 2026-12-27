namespace WebApp.Shared.Dto.FirmaKontrol
{
    // CatalogService Features/FirmaKontrol/Dtos/LucaMuavinDtos.cs ile aynı şekil (istemci kopyası; proje referansı yok). Enum'lar sayı olarak gelir.

    /// <summary>Firma-yılın yüklü muavini.</summary>
    public class LucaMuavinOzetDto
    {
        public int Yil { get; set; }
        public string DosyaAdi { get; set; } = string.Empty;
        public string Unvan { get; set; } = string.Empty;

        /// <summary>Dosyadaki son fişin tarihi.</summary>
        public DateTime SonFisTarihi { get; set; }

        /// <summary>UTC.</summary>
        public DateTime YuklenmeTarihi { get; set; }

        public int HesapSayisi { get; set; }
        public int SatirSayisi { get; set; }
        public decimal ToplamTutar { get; set; }
    }

    public class LucaMuavinYuklemeSonucuDto
    {
        public bool Kaydedildi { get; set; }

        /// <summary>Unvan firmaya benzemiyor: hiçbir şey kaydedilmedi, <c>unvanOnay=true</c> ile yeniden gönderilmeli.</summary>
        public bool UnvanOnayiGerekli { get; set; }

        public string DosyaUnvani { get; set; } = string.Empty;
        public string FirmaUnvani { get; set; } = string.Empty;
        public List<string> Hatalar { get; set; } = new();
        public LucaMuavinOzetDto? Muavin { get; set; }
    }

    /// <summary>Hesap eşleştirmesi penceresi için: muavindeki hesaplar ve boş bırakılan bölümlerin varsayılanları.</summary>
    public class MuavinHesaplariDto
    {
        /// <summary>Muavin yoksa boş.</summary>
        public List<MuavinHesabiDto> Hesaplar { get; set; } = new();
        public List<string> MuhtasarVarsayilan { get; set; } = new();
        public List<string> OdenecekKdvVarsayilan { get; set; } = new();

        /// <summary>Firmanın yüklü MUHSGK'larındaki ve eşleştirilmiş tür kodları; <c>Hesaplar</c> muavinden gelen öneridir (yoksa boş).</summary>
        public List<TurKoduEslemesiDto> TurKoduOnerileri { get; set; } = new();
    }

    public class MuavinHesabiDto
    {
        /// <summary>Normalize kod ("770 01 001").</summary>
        public string Kod { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;

        /// <summary>Borç − alacak; açılış dahil, yıl sonu kapanış fişleri hariç.</summary>
        public decimal Bakiye { get; set; }
    }
}
