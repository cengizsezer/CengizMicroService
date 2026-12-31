namespace WebApp.Shared.Dto.BeyanCizelgesi
{
    // Sunucu: CatalogService Features/BeyanCizelgesi/Dtos. Sayılar sunucuda (BeyanCizelgesiKurucu) hesaplanır.

    /// <summary>Sayısal değerler sunucuyla ortak.</summary>
    public enum BeyanDurumu : byte
    {
        Bekliyor = 0,
        Taslak = 1,
        Verildi = 2,
        Problem = 3,
        BuDonemYok = 4
    }

    public class CizelgeDto
    {
        public int Yil { get; set; }
        public int Ay { get; set; }
        public List<KolonDto> Kolonlar { get; set; } = new();
        public List<SatirDto> Satirlar { get; set; } = new();
        public SayacDto Ozet { get; set; } = new();
    }

    public class KolonDto
    {
        public string Kod { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;
        public SayacDto Sayac { get; set; } = new();
    }

    public class SatirDto
    {
        public int FirmaId { get; set; }
        public string Unvan { get; set; } = string.Empty;
        public string Muhtasar { get; set; } = string.Empty;
        public bool? EDefter { get; set; }
        public string? Not { get; set; }
        public List<HucreDto> Hucreler { get; set; } = new();
        public bool EksikVar { get; set; }
        public bool ProblemVar { get; set; }
    }

    public class HucreDto
    {
        public string Kod { get; set; } = string.Empty;
        public bool Var { get; set; }
        public BeyanDurumu Durum { get; set; }
        public bool Otomatik { get; set; }
        /// <summary>GİB'den inen beyannamenin son yükleme zamanı; belge yoksa null.</summary>
        public DateTime? GibYukleme { get; set; }
        /// <summary>GİB'de beyanname var ama hücre elle başka işaretli ya da firmada kapalı.</summary>
        public bool GibFarki { get; set; }
    }

    public class SayacDto
    {
        public int Verildi { get; set; }
        public int Taslak { get; set; }
        public int Problem { get; set; }
        public int BuDonemYok { get; set; }
        public int Bekliyor { get; set; }
        public int Payda { get; set; }
        public int Yuzde { get; set; }
    }

    public class DurumKaydetDto
    {
        public int FirmaId { get; set; }
        public int Yil { get; set; }
        public int Ay { get; set; }
        public string BeyanKodu { get; set; } = string.Empty;
        public BeyanDurumu Durum { get; set; }
    }

    public class NotKaydetDto
    {
        public int FirmaId { get; set; }
        public int Yil { get; set; }
        public int Ay { get; set; }
        public string? Metin { get; set; }
    }

    public class AyarKaydetDto
    {
        public int FirmaId { get; set; }
        public string BeyanKodu { get; set; } = string.Empty;
        public bool Var { get; set; }
    }

    /// <summary>Firma.MuhtasarDonemi (sunucu: Firmalar.Domain.MuhtasarDonemi). Sayısal değerler ortak.</summary>
    public enum MuhtasarDonemi : byte
    {
        Belirsiz = 0,
        Aylik = 1,
        UcAylik = 2
    }

    /// <summary>Firma detay → "Verdiği beyannameler" kartı.</summary>
    public class FirmaBeyanAyarlariDto
    {
        public int FirmaId { get; set; }
        public MuhtasarDonemi MuhtasarDonemi { get; set; }
        public bool? SicilEDefter { get; set; }
        public List<FirmaBeyanAyariDto> Beyannameler { get; set; } = new();
    }

    public class FirmaBeyanAyariDto
    {
        public string Kod { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;
        public bool Var { get; set; }
        public bool VarsayilanVar { get; set; }
        public bool Elle { get; set; }
    }

    public class FirmaBeyanAyarlariKaydetDto
    {
        public MuhtasarDonemi MuhtasarDonemi { get; set; }
        public List<AyarKaydetDto> Beyannameler { get; set; } = new();
    }

    public class HucreSonucDto
    {
        public int FirmaId { get; set; }
        public int Yil { get; set; }
        public int Ay { get; set; }
        public HucreDto Hucre { get; set; } = new();
    }
}
