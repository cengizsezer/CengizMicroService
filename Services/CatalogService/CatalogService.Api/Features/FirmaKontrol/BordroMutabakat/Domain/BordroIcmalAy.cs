using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Domain
{
    /// <summary>
    /// Yüklenmiş bordro icmalinin bir ayı (firma toplamı). Anahtar (FirmaId, Yil, Ay).
    /// Yükleme idempotenttir: 12 aylık icmal firma-yılın aylarını değiştirir; Luca aylık
    /// ücret bordrosu yalnız kendi ayını ekler/günceller.
    /// Rakamlar icmalden olduğu gibi gelir; hesaplanmış mutabakat SAKLANMAZ.
    /// </summary>
    public class BordroIcmalAy
    {
        public long Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>1-12.</summary>
        public int Ay { get; set; }

        public int PersonelSayisi { get; set; }
        public decimal Brut { get; set; }
        public decimal SgkIsci { get; set; }
        public decimal IssizlikIsci { get; set; }

        /// <summary>İşveren SGK payı, teşvik ÖNCESİ.</summary>
        public decimal SgkIsveren { get; set; }

        public decimal IssizlikIsveren { get; set; }
        public decimal TesvikIndirimi { get; set; }
        public decimal OdenecekGv { get; set; }
        public decimal OdenecekDv { get; set; }
        public decimal Net { get; set; }

        /// <summary>Yüklenen dosyanın adı (yalnız ad, yol değil). Ay bazındadır: aylık bordrolarda her ay kendi dosyasından gelir.</summary>
        public string DosyaAdi { get; set; } = string.Empty;

        /// <summary>UTC.</summary>
        public DateTime YuklenmeTarihi { get; set; } = DateTime.UtcNow;
    }
}
