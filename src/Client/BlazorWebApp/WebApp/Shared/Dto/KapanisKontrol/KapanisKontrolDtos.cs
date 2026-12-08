namespace WebApp.Shared.Dto.KapanisKontrol
{
    // Sunucudaki CatalogService.Api.Features.KapanisKontrol.Dtos ile birebir (sayısal enum değerleri ortak).

    public enum KontrolGrubu : byte
    {
        HesapKontrolu = 1,
        KayitIslemi = 2,
        Beyan = 3
    }

    public enum KontrolDurumu : byte
    {
        Bakilmadi = 0,
        Tamam = 1,
        Sorunlu = 2,
        BuAyYok = 3
    }

    public enum HucreTuru : byte
    {
        Atanmamis = 0,
        DonemDisi = 1,
        Acik = 2,
        SaltOkunur = 3
    }

    public class FirmaSecenekDto
    {
        public int Id { get; set; }
        public string Ad { get; set; } = string.Empty;
    }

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
        public KontrolGrubu Grup { get; set; } = KontrolGrubu.HesapKontrolu;
        public int AyMaskesi { get; set; } = KapanisAyMaskesi.Aylik;
        public int? FirmaId { get; set; }
        public int? Sira { get; set; }
    }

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
        public string? Not { get; set; }
        public string? GuncelleyenKullanici { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
    }

    public class MatrisSatirDto
    {
        public int FirmaId { get; set; }
        public string FirmaAdi { get; set; } = string.Empty;
        public List<MatrisHucreDto> Hucreler { get; set; } = new();
        public int OzelTamam { get; set; }
        public int OzelToplam { get; set; }
        public int Tamam { get; set; }
        public int Payda { get; set; }
        public int? Yuzde { get; set; }
    }

    public class KapanisOzetDto
    {
        public int Tamam { get; set; }
        public int Sorunlu { get; set; }
        public int Bakilmadi { get; set; }
        public int BuAyYok { get; set; }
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
        public DateTime? GuncellemeTarihi { get; set; }
    }

    public class AtamaFirmaDto
    {
        public int FirmaId { get; set; }
        public string FirmaAdi { get; set; } = string.Empty;
        public List<int> AtananKalemIdleri { get; set; } = new();
    }

    public class AtamaMatrisiDto
    {
        public List<MatrisKolonDto> Kolonlar { get; set; } = new();
        public List<AtamaFirmaDto> Firmalar { get; set; } = new();
    }

    public class AtamaSonucDto
    {
        public int Eklenen { get; set; }
        public int Kaldirilan { get; set; }
    }

    /// <summary>Ay maskesi hazır değerleri — sunucudaki KapanisAyMaskesi ile aynı. "Dönemde mi" kararı sunucuda.</summary>
    public static class KapanisAyMaskesi
    {
        public const int Aylik = 4095;
        public const int UcAltiDokuz = 292;
        public const int SadeceAralik = 2048;
    }
}
