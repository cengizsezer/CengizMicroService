using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.BeyanCizelgesi.Dtos
{
    /// <summary>Bir ayın çizelgesi. Bütün sayılar <c>BeyanCizelgesiKurucu</c>'da hesaplanır (ekran ve Excel aynı sayıyı görür).</summary>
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
        /// <summary>Sütun ilerlemesi: Verildi / Payda (ör. 13/22).</summary>
        public SayacDto Sayac { get; set; } = new();
    }

    public class SatirDto
    {
        public int FirmaId { get; set; }
        public string Unvan { get; set; } = string.Empty;
        /// <summary>Firma kaydından, salt okunur: "Aylık" / "3 Aylık" / "" (seçilmemiş).</summary>
        public string Muhtasar { get; set; } = string.Empty;
        /// <summary>Firma sicil bilgisinden, salt okunur: true = e-defter, false = değil, null = girilmemiş.</summary>
        public bool? EDefter { get; set; }
        public string? Not { get; set; }
        public List<HucreDto> Hucreler { get; set; } = new();
        /// <summary>Açık hücrelerden biri Verildi değil (Bekliyor/Taslak/Problem) — "Eksikler" filtresi.</summary>
        public bool EksikVar { get; set; }
        /// <summary>Açık hücrelerden biri Problem — "Problemli" filtresi.</summary>
        public bool ProblemVar { get; set; }
    }

    public class HucreDto
    {
        public string Kod { get; set; } = string.Empty;
        /// <summary>false: beyanname bu firmada yok — taralı, tıklanamaz, sayılmaz (geçmiş kaydı olsa da).</summary>
        public bool Var { get; set; }
        public BeyanDurumu Durum { get; set; }
        /// <summary>Durum kayıttan değil hesaptan geliyor (3 aylık muhtasar çeyrek dışı → BuDonemYok, ya da boş).</summary>
        public bool Otomatik { get; set; }
        /// <summary>GİB'den inen beyannamenin son yükleme zamanı; belge yoksa null ("verilmedi" anlamına gelmez).</summary>
        public DateTime? GibYukleme { get; set; }
        /// <summary>GİB'de beyanname var ama hücre elle başka işaretli ya da firmada kapalı; işaret değiştirilmedi.</summary>
        public bool GibFarki { get; set; }
    }

    public class SayacDto
    {
        public int Verildi { get; set; }
        public int Taslak { get; set; }
        public int Problem { get; set; }
        public int BuDonemYok { get; set; }
        public int Bekliyor { get; set; }
        /// <summary>Yüzde paydası: açık hücreler − BuDonemYok.</summary>
        public int Payda { get; set; }
        /// <summary>Verildi / Payda, tam sayıya yuvarlanmış; payda 0 ise 0.</summary>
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
        /// <summary>Boş = not silinir.</summary>
        public string? Metin { get; set; }
    }

    /// <summary>Bir beyannamenin firmada var/yok değeri ("Verdiği beyannameler" kartının satırı). FirmaId kartta adresten gelir.</summary>
    public class AyarKaydetDto
    {
        public int FirmaId { get; set; }
        public string BeyanKodu { get; set; } = string.Empty;
        public bool Var { get; set; }
    }

    /// <summary>Yazma sonrası hücrenin güncel hâli (istemci yalnız o hücreyi yeniler; sayaçlar için çizelgeyi yeniden çeker).</summary>
    public class HucreSonucDto
    {
        public int FirmaId { get; set; }
        public int Yil { get; set; }
        public int Ay { get; set; }
        public HucreDto Hucre { get; set; } = new();
    }

    /// <summary>
    /// Firma detay sayfasındaki "Verdiği beyannameler" kartı: firmanın bütün beyanname ayarları + muhtasar dönemi.
    /// Muhtasar dönemi Firma kaydının kendisidir (Anasayfa sınıflandırma penceresiyle aynı alan).
    /// </summary>
    public class FirmaBeyanAyarlariDto
    {
        public int FirmaId { get; set; }
        public MuhtasarDonemi MuhtasarDonemi { get; set; }
        /// <summary>Firma sicilindeki e-defter (E-Defter kutusunun varsayılanı buna bakar).</summary>
        public bool? SicilEDefter { get; set; }
        public List<FirmaBeyanAyariDto> Beyannameler { get; set; } = new();
    }

    public class FirmaBeyanAyariDto
    {
        public string Kod { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;
        /// <summary>Geçerli değer (ayar kaydı ya da varsayılan).</summary>
        public bool Var { get; set; }
        /// <summary>Ayar kaydı yokken geçerli olacak değer.</summary>
        public bool VarsayilanVar { get; set; }
        /// <summary>Elle ayarlanmış (varsayılandan sapma kaydı var).</summary>
        public bool Elle { get; set; }
    }

    public class FirmaBeyanAyarlariKaydetDto
    {
        public MuhtasarDonemi MuhtasarDonemi { get; set; }
        /// <summary>Gönderilmeyen kodlar değişmez. Varsayılana eşit değer kaydı siler.</summary>
        public List<AyarKaydetDto> Beyannameler { get; set; } = new();
    }
}
