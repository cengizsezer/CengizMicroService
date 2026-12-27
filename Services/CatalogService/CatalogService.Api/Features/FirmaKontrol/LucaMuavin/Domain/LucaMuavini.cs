using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Domain
{
    /// <summary>
    /// Firma ve yılın TEK Luca muavini; bütün mutabakatlar bunu okur. (FirmaId, Yil) tekil.
    /// Yeni yükleme eskisinin yerine tek SaveChanges'ta geçer.
    /// </summary>
    public class LucaMuavini
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>Yalnız dosya adı, yol değil.</summary>
        public string DosyaAdi { get; set; } = string.Empty;

        /// <summary>Dosyanın ilk satırlarındaki unvan.</summary>
        public string Unvan { get; set; } = string.Empty;

        /// <summary>Dosyadaki en son fişin tarihi: muavin bu güne kadar bilgi verir.</summary>
        public DateTime SonFisTarihi { get; set; }

        /// <summary>UTC.</summary>
        public DateTime YuklenmeTarihi { get; set; } = DateTime.UtcNow;

        public int HesapSayisi { get; set; }
        public int SatirSayisi { get; set; }

        /// <summary>Toplam borç = toplam alacak (dengesiz dosya kaydedilmez).</summary>
        public decimal ToplamTutar { get; set; }

        public List<LucaMuavinSatiri> Satirlar { get; set; } = new();
    }

    /// <summary>Muavinin bir hareket satırı. Dosyadaki BAKİYE sütunu hep 0 geldiği için saklanmaz.</summary>
    public class LucaMuavinSatiri
    {
        public long Id { get; set; }

        public int MuavinId { get; set; }

        /// <summary>Normalize kod ("770.01.12" → "770 01 12"); karşılaştırma bu biçimle yapılır.</summary>
        public string HesapKodu { get; set; } = string.Empty;

        public string HesapAdi { get; set; } = string.Empty;
        public DateTime Tarih { get; set; }
        public string FisNo { get; set; } = string.Empty;
        public string Aciklama { get; set; } = string.Empty;
        public decimal Borc { get; set; }
        public decimal Alacak { get; set; }
    }
}
