using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;

namespace CatalogService.Api.Features.FirmaKontrol.Dtos
{
    // Bordro Mutabakatı'nın muavinli görünümleri ("Ay ay", "Yıl sonu"). İstemci kendi kopyasını tutar.

    public enum BordroAyDurumu
    {
        Tutuyor = 0,
        Fark = 1,

        /// <summary>Bordro var, muavinde bordro fişi yok.</summary>
        FisYok = 2,

        /// <summary>Fiş var, o ayın bordrosu yüklenmemiş.</summary>
        BordroYok = 3,

        /// <summary>İkisi de yok (ya da ay "bordro yok" işaretli ve fiş de yok).</summary>
        KayitYok = 4
    }

    public class BordroAyAyDto
    {
        public int Yil { get; set; }

        /// <summary>null: muavin yok, ekran mizan karşılaştırmasını gösterir; diğer alanlar boştur.</summary>
        public LucaMuavinOzetDto? Muavin { get; set; }

        /// <summary>Her zaman 12 ay.</summary>
        public List<BordroAyDto> Aylar { get; set; } = new();
        public BordroYilSonuDto YilSonu { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();

        /// <summary>Hariç hesap önerisi; kendiliğinden kaydedilmez.</summary>
        public string? Oneri { get; set; }
    }

    public class BordroAyDto
    {
        public int Ay { get; set; }
        public BordroAyDurumu Durum { get; set; }

        /// <summary>Bordrodan işveren maliyeti; bordro yüklü değilse null.</summary>
        public decimal? Maliyet { get; set; }
        public List<BordroFisiDto> Fisler { get; set; } = new();

        /// <summary>Gider, 335, 360, 361, 602 sırasıyla.</summary>
        public List<BordroKalemDto> Kalemler { get; set; } = new();
    }

    public class BordroFisiDto
    {
        public string No { get; set; } = string.Empty;
        public DateTime Tarih { get; set; }
        public decimal Gider { get; set; }
    }

    public class BordroKalemDto
    {
        public MutabakatHesapGrubu HesapGrubu { get; set; }

        /// <summary>null: o ayın bordrosu yok.</summary>
        public decimal? Bordro { get; set; }

        /// <summary>Hesabın kendi yönünde net tutar; null: fiş yok.</summary>
        public decimal? Fis { get; set; }

        /// <summary>Fiş − bordro.</summary>
        public decimal? Fark { get; set; }
        public bool Tutuyor { get; set; }
    }

    public class BordroYilSonuDto
    {
        /// <summary>Gider ve 602: 12 ayın bordro ve fiş toplamı.</summary>
        public List<BordroKalemDto> Toplamlar { get; set; } = new();

        /// <summary>Fişi olup bordrosu yüklenmemiş aylar. Doluysa yıl toplamları karşılaştırılmaz (Fark null).</summary>
        public List<int> EksikBordroAylari { get; set; } = new();

        /// <summary>Bakiyelerin tarihi: 31 Aralık, muavin oraya gelmiyorsa son fiş tarihi.</summary>
        public DateTime BakiyeTarihi { get; set; }

        /// <summary>335, 360, 361: Bordro = Aralık tahakkuku, Fis = alacak bakiyesi.</summary>
        public List<BordroKalemDto> Bakiyeler { get; set; } = new();
        public List<SgkOdemeDto> SgkOdemeleri { get; set; } = new();
        public string SgkNotu { get; set; } = string.Empty;

        /// <summary>Eşleştirilen hesabın yanında duran, eşleştirilmeyen hesaplar: "Bordro dışı, incelenecek".</summary>
        public List<MuavinHesabiDto> BordroDisiHesaplar { get; set; } = new();

        /// <summary>Eşleştirilen gider hesaplarına bordro fişi dışında gelen hareketler.</summary>
        public List<BordroDisiHareketDto> BordroDisiHareketler { get; set; } = new();
    }

    public class SgkOdemeDto
    {
        public int Ay { get; set; }
        public decimal Tahakkuk { get; set; }
        public decimal Odenen { get; set; }
        public decimal Acik { get; set; }
        public decimal Fazla { get; set; }
        public string Durum { get; set; } = string.Empty;
        public HucreTonu Ton { get; set; }
    }

    public class BordroDisiHareketDto
    {
        public DateTime Tarih { get; set; }
        public string FisNo { get; set; } = string.Empty;
        public string HesapKodu { get; set; } = string.Empty;
        public string HesapAdi { get; set; } = string.Empty;
        public string Aciklama { get; set; } = string.Empty;

        /// <summary>Borç − alacak.</summary>
        public decimal Tutar { get; set; }
    }
}
