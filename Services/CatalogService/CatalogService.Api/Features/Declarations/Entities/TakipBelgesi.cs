using CatalogService.Api.Features.BeyannameIndirme;

namespace CatalogService.Api.Features.Declarations.Entities
{
    /// <summary>
    /// Takip kaydı ↔ programın indirdiği belge. PDF kopyalanmaz; içerik BeyannameBelgeIcerikleri'nde kalır ve yalnız
    /// <c>/catalog/beyanname-indirme/belge/{id}</c> ucundan açılır. Bir belge birden çok kayda bağlanabilir (MUHSGK'nın
    /// her vergi kodu ayrı sütun), düzeltme eski bağı silmez. Hangisinin geçerli olduğu <c>GibOzeti</c>'nde hesaplanır.
    /// </summary>
    public class TakipBelgesi
    {
        public int Id { get; set; }

        public int DeclarationId { get; set; }
        public Declaration? Declaration { get; set; }

        public Guid BelgeId { get; set; }
        public IndirilenBelge? Belge { get; set; }

        /// <summary>Yalnız tahakkukta: fişin bu sütuna düşen satırlarının ödenecek toplamı. Okunamadıysa null.</summary>
        public decimal? Tutar { get; set; }
        public DateOnly? Vade { get; set; }

        /// <summary>Tutarın kod dökümü; tutar yoksa nedeni.</summary>
        public string? Aciklama { get; set; }

        public DateTime EklenmeZamani { get; set; }
    }
}
