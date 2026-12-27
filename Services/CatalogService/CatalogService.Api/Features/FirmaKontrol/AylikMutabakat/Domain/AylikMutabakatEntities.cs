using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain
{
    /// <summary>
    /// Kullanıcının beyanname ve tahakkuktan elle girdiği ay tutarları. (FirmaId, Yil, Ay) tekil. Null = girilmedi;
    /// bütün alanlar null olunca kayıt silinir.
    /// </summary>
    public class AylikBeyanTutari
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>1-12.</summary>
        public int Ay { get; set; }

        public decimal? KdvDevreden { get; set; }
        public decimal? KdvOdenecek { get; set; }

        /// <summary>3 aylık muhtasarda dönemin son ayında, dönem toplamı.</summary>
        public decimal? MuhtasarToplam { get; set; }
        public decimal? SgkToplam { get; set; }

        /// <summary>UTC.</summary>
        public DateTime GuncellenmeTarihi { get; set; } = DateTime.UtcNow;

        public bool Bos => KdvDevreden is null && KdvOdenecek is null && MuhtasarToplam is null && SgkToplam is null;
    }

    /// <summary>Banka hesabının elle girilen ay sonu ekstre bakiyesi. (FirmaId, Yil, Ay, HesapKodu) tekil; silmek = girilmedi.</summary>
    public class AylikEkstreBakiyesi
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>1-12.</summary>
        public int Ay { get; set; }

        /// <summary>Muavindeki 102 alt hesabının normalize kodu.</summary>
        public string HesapKodu { get; set; } = string.Empty;

        public decimal Bakiye { get; set; }

        /// <summary>UTC.</summary>
        public DateTime GuncellenmeTarihi { get; set; } = DateTime.UtcNow;
    }
}
