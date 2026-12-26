namespace CatalogService.Api.Features.FirmaKontrol.Dtos
{
    /// <summary>DB'de saklı ham mizan satırı (okuma).</summary>
    public class FirmaKontrolMizanSatirDto
    {
        public int Donem { get; set; }
        public int Yil { get; set; }
        public string Kod { get; set; } = string.Empty;
        public string Ad { get; set; } = string.Empty;
        public decimal? Bakiye { get; set; }

        /// <summary>Satırın yüklendiği zaman (UTC).</summary>
        public DateTime? YuklenmeTarihi { get; set; }
    }
}
