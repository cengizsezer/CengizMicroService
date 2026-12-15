namespace CatalogService.Api.Features.Kur.Dtos
{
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

        /// <summary>UTC (Kind=Utc; JSON'da "Z" ekiyle).</summary>
        public DateTime CekilmeZamani { get; set; }

        /// <summary>Aynı an, Europe/Istanbul saatinde (JSON'da "+03:00" ekiyle).</summary>
        public DateTimeOffset CekilmeZamaniIstanbul { get; set; }

        /// <summary>Bültenden sonraki ilk hafta içi gün (<c>KurTakvimi.FaturaTarihi</c>).</summary>
        public DateOnly FaturaTarihi { get; set; }

        public List<KurSatiriDto> Satirlar { get; set; } = new();
    }

    /// <summary>
    /// İstenen gün ile bulunan bülten ayrı verilir: o gün bülten yoksa en fazla 10 gün
    /// geriye gidilir ve <see cref="GeriyeGidildi"/> true olur.
    /// </summary>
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

        /// <summary>
        /// Ay sonundan önceki son hafta içi günün bülteni henüz DB'de yoksa ve bugün ayın
        /// son gününden önceyse true; <see cref="Sonuc"/> bu durumda null'dır.
        /// </summary>
        public bool Bekleniyor { get; set; }

        /// <summary>BultenTarihi &lt; ayın son günü olan en son bülten. Bekleniyorsa null.</summary>
        public BultenSonucDto? Sonuc { get; set; }
    }
}
