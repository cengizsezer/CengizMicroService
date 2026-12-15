namespace CatalogService.Api.Features.Kur.Domain
{
    /// <summary>
    /// TCMB'nin bir günlük gösterge niteliğindeki kur bülteni. Global referans veri:
    /// tenant'a da firmaya da bağlı değildir. Her gün için en fazla bir bülten vardır
    /// (<see cref="BultenTarihi"/> unique).
    /// </summary>
    public class KurBulteni
    {
        public int Id { get; set; }

        /// <summary>XML'deki <c>Tarih</c> attribute'u (bültenin yayımlandığı gün).</summary>
        public DateOnly BultenTarihi { get; set; }

        /// <summary>XML'deki <c>Bulten_No</c>, ör. "2026/235".</summary>
        public string BultenNo { get; set; } = string.Empty;

        /// <summary>TCMB'den çekildiği an, UTC.</summary>
        public DateTime CekilmeZamani { get; set; }

        public List<KurSatiri> Satirlar { get; set; } = new();
    }
}
