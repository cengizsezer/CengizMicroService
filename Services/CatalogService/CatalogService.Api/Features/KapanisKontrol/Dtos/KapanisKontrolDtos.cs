using CatalogService.Api.Features.KapanisKontrol.Domain;

namespace CatalogService.Api.Features.KapanisKontrol.Dtos
{
    /// <summary>Matris hücresinin türü. Sayısal değerler istemciyle ortak. Karar tek yerde: <c>KapanisMatrisKurucu.HucreTuruBul</c>.</summary>
    public enum HucreTuru : byte
    {
        /// <summary>Kalem bu firmaya atanmamış ve kaydı yok — nokta, tıklanmaz.</summary>
        Atanmamis = 0,

        /// <summary>Atanmış ama bu ay kalemin dönemi değil — gri, tıklanmaz.</summary>
        DonemDisi = 1,

        /// <summary>Atanmış ve dönemi gelmiş — durum seçilebilir, yüzdeye girer.</summary>
        Acik = 2,

        /// <summary>Artık atanmamış (ya da dönem dışı) ama geçmiş kaydı var — gösterilir, değiştirilemez, yüzdeye girmez.</summary>
        SaltOkunur = 3
    }

    public class FirmaSecenekDto
    {
        public int Id { get; set; }
        public string Ad { get; set; } = string.Empty;
    }

    // ── Kalemler ────────────────────────────────────────────────────────────────

    public class KalemDto
    {
        public int Id { get; set; }
        public string Ad { get; set; } = string.Empty;
        public string? HesapKodu { get; set; }
        public string KisaAd { get; set; } = string.Empty;
        public KontrolGrubu Grup { get; set; }
        public int AyMaskesi { get; set; }
        public string Periyot { get; set; } = string.Empty;
        public int? FirmaId { get; set; }
        public string? FirmaAdi { get; set; }
        public int Sira { get; set; }
        public bool Aktif { get; set; }
        public int AtananFirmaSayisi { get; set; }
    }

    public class KalemOlusturDto
    {
        public string? Ad { get; set; }
        public string? HesapKodu { get; set; }
        public string? KisaAd { get; set; }
        public KontrolGrubu Grup { get; set; }
        public int AyMaskesi { get; set; }

        /// <summary>Doluysa firmaya özel kalem (yalnız o firmaya atanır); boşsa genel (tüm aktif firmalara atanır).</summary>
        public int? FirmaId { get; set; }

        /// <summary>Boşsa en sona (en büyük sıra + 10).</summary>
        public int? Sira { get; set; }
    }

    public class AktiflikDto
    {
        public bool Aktif { get; set; }
    }

    // ── Aylık kontrol (matris) ─────────────────────────────────────────────────

    public class MatrisKolonDto
    {
        public int KalemId { get; set; }
        public string Ad { get; set; } = string.Empty;
        public string? HesapKodu { get; set; }
        public string KisaAd { get; set; } = string.Empty;
        public KontrolGrubu Grup { get; set; }
        public string Periyot { get; set; } = string.Empty;

        /// <summary>Pasif kolon yalnız o ay kaydı olduğu için görünür; hücreleri salt okunurdur.</summary>
        public bool Aktif { get; set; } = true;
    }

    public class MatrisHucreDto
    {
        public int KalemId { get; set; }
        public HucreTuru Tur { get; set; }
        public KontrolDurumu Durum { get; set; }
        public bool NotVar { get; set; }

        /// <summary>Detay paneli ikinci istek atmasın diye hücreyle gelir.</summary>
        public string? Not { get; set; }
        public string? GuncelleyenKullanici { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
    }

    public class MatrisSatirDto
    {
        public int FirmaId { get; set; }
        public string FirmaAdi { get; set; } = string.Empty;

        /// <summary>Kolonlarla aynı sırada, kolon başına bir hücre.</summary>
        public List<MatrisHucreDto> Hucreler { get; set; } = new();

        /// <summary>Firmaya özel kalemler: tamam / (açık − bu ay yok).</summary>
        public int OzelTamam { get; set; }
        public int OzelToplam { get; set; }

        /// <summary>Genel + özel açık hücreler; BuAyYok paydaya girmez.</summary>
        public int Tamam { get; set; }
        public int Payda { get; set; }

        /// <summary>Payda 0 ise boş.</summary>
        public int? Yuzde { get; set; }
    }

    public class KapanisOzetDto
    {
        public int Tamam { get; set; }
        public int Sorunlu { get; set; }
        public int Bakilmadi { get; set; }
        public int BuAyYok { get; set; }

        /// <summary>Paydası olan ve hepsi Tamam olan firma sayısı.</summary>
        public int BitenFirma { get; set; }
        public int FirmaSayisi { get; set; }
    }

    public class MatrisDto
    {
        public int Yil { get; set; }
        public int Ay { get; set; }
        public KontrolGrubu? Grup { get; set; }
        public List<MatrisKolonDto> Kolonlar { get; set; } = new();
        public List<MatrisSatirDto> Satirlar { get; set; } = new();
        public KapanisOzetDto Ozet { get; set; } = new();
    }

    // ── Firma görünümü ─────────────────────────────────────────────────────────

    public class FirmaKalemSatirDto
    {
        public int KalemId { get; set; }
        public string Ad { get; set; } = string.Empty;
        public string? HesapKodu { get; set; }
        public string KisaAd { get; set; } = string.Empty;
        public KontrolGrubu Grup { get; set; }
        public string Periyot { get; set; } = string.Empty;
        public bool FirmayaOzel { get; set; }
        public bool SaltOkunur { get; set; }
        public KontrolDurumu Durum { get; set; }
        public string? Not { get; set; }
        public string? GuncelleyenKullanici { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
    }

    public class FirmaGorunumDto
    {
        public int FirmaId { get; set; }
        public string FirmaAdi { get; set; } = string.Empty;
        public int Yil { get; set; }
        public int Ay { get; set; }
        public List<FirmaKalemSatirDto> Satirlar { get; set; } = new();
        public int Tamam { get; set; }
        public int Payda { get; set; }
        public int? Yuzde { get; set; }
    }

    // ── Durum yazma ────────────────────────────────────────────────────────────

    public class DurumKaydetDto
    {
        public int FirmaId { get; set; }
        public int Yil { get; set; }
        public int Ay { get; set; }
        public int KalemId { get; set; }
        public KontrolDurumu Durum { get; set; }
        public string? Not { get; set; }
    }

    public class DurumSonucDto
    {
        public int FirmaId { get; set; }
        public int Yil { get; set; }
        public int Ay { get; set; }
        public int KalemId { get; set; }
        public KontrolDurumu Durum { get; set; }
        public string? Not { get; set; }
        public string? GuncelleyenKullanici { get; set; }

        /// <summary>Kayıt silindiyse (Bakılmadı + not boş) boş.</summary>
        public DateTime? GuncellemeTarihi { get; set; }
    }

    // ── Atamalar ───────────────────────────────────────────────────────────────

    public class AtamaFirmaDto
    {
        public int FirmaId { get; set; }
        public string FirmaAdi { get; set; } = string.Empty;
        public List<int> AtananKalemIdleri { get; set; } = new();
    }

    public class AtamaMatrisiDto
    {
        /// <summary>Aktif GENEL kalemler (özel kalem atama matrisine girmez).</summary>
        public List<MatrisKolonDto> Kolonlar { get; set; } = new();
        public List<AtamaFirmaDto> Firmalar { get; set; } = new();
    }

    public class AtamaDto
    {
        public int FirmaId { get; set; }
        public int KalemId { get; set; }
        public bool Atanmis { get; set; }
    }

    public class TopluAtamaDto
    {
        public bool Atanmis { get; set; }
    }

    public class AtamaSonucDto
    {
        public int Eklenen { get; set; }
        public int Kaldirilan { get; set; }
    }
}
