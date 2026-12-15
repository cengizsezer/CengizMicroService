namespace CatalogService.Api.Features.Kur.Domain
{
    /// <summary>Bültendeki tek döviz. Tutarlar <see cref="Birim"/> birim döviz karşılığı TL'dir (ör. JPY için 100).</summary>
    public class KurSatiri
    {
        public int Id { get; set; }

        public int KurBulteniId { get; set; }

        /// <summary>ISO kodu (<c>CurrencyCode</c>), ör. USD.</summary>
        public string DovizKodu { get; set; } = string.Empty;

        /// <summary>Türkçe ad (<c>Isim</c>), ör. "ABD DOLARI".</summary>
        public string DovizCinsi { get; set; } = string.Empty;

        public int Birim { get; set; }

        public decimal DovizAlis { get; set; }

        public decimal DovizSatis { get; set; }

        /// <summary>Efektif kuru yayımlanmayan dövizlerde (ör. RON) null.</summary>
        public decimal? EfektifAlis { get; set; }

        /// <summary>Efektif kuru yayımlanmayan dövizlerde (ör. RON) null.</summary>
        public decimal? EfektifSatis { get; set; }
    }
}
