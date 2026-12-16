namespace WebApp.Shared.Dto.Kur
{
    // CatalogService Features/Kur/Dtos/KurDtos.cs ile birebir (gateway: /catalog/kur/...).

    public class KurSatiriDto
    {
        public string DovizKodu { get; set; } = string.Empty;
        public string DovizCinsi { get; set; } = string.Empty;
        public int Birim { get; set; }
        public decimal DovizAlis { get; set; }
        public decimal DovizSatis { get; set; }
        public decimal? EfektifAlis { get; set; }
        public decimal? EfektifSatis { get; set; }
    }

    public class KurBulteniDto
    {
        public DateOnly BultenTarihi { get; set; }
        public string BultenNo { get; set; } = string.Empty;

        /// <summary>UTC.</summary>
        public DateTime CekilmeZamani { get; set; }

        /// <summary>İstanbul saati (+03:00). Ekranda gösterilen budur; tarayıcının saat diliminden bağımsız.</summary>
        public DateTimeOffset CekilmeZamaniIstanbul { get; set; }

        public DateOnly FaturaTarihi { get; set; }
        public List<KurSatiriDto> Satirlar { get; set; } = new();
    }

    public class BultenSonucDto
    {
        public DateOnly IstenenTarih { get; set; }
        public DateOnly BultenTarihi { get; set; }
        public bool GeriyeGidildi { get; set; }
        public KurBulteniDto Bulten { get; set; } = new();
    }

    public class AySonuDto
    {
        public int Yil { get; set; }
        public int Ay { get; set; }
        public DateOnly AySonGunu { get; set; }
        public bool Bekleniyor { get; set; }
        public BultenSonucDto? Sonuc { get; set; }
    }

    /// <summary>Ay sonu tablosunun segmenti: hangi kur gösterilsin.</summary>
    public enum KurTuru
    {
        DovizAlis,
        DovizSatis,
        EfektifAlis
    }
}
