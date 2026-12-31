using CatalogService.Api.Features.Declarations.Entities;

namespace CatalogService.Api.Features.Declarations.Dtos
{
    public class DeclarationDto
    {
        public int Id { get; set; }
        public string TenantNo { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string DeclarationType { get; set; } = string.Empty;
        public int Year { get; set; }
        public int Month { get; set; }
        public decimal Amount { get; set; }
        public DateTime DueDate { get; set; }
        public DeclarationStatus DeclarationStatus { get; set; }

        public PaymentStatus PaymentStatus { get; set; }
        public DateTime? PaymentDate { get; set; }
        public string? Note { get; set; }
        public int CustomerCompanyId { get; set; }

        /// <summary>Firmalarım (dbo.Firmalar) bağı; boş = eşleşmeyen eski kayıt.</summary>
        public int? FirmaId { get; set; }

        /// <summary>Programın GİB'den indirdiği belge bağlı.</summary>
        public bool GibBagli { get; set; }

        /// <summary>Doluysa tutar bilinmiyor; Amount yerine bu metin gösterilir ("tutar okunamadı", "tutar tutmuyor").</summary>
        public string? TutarBos { get; set; }

        /// <summary>Vade bilinmiyor; DueDate yer tutucudur, gösterilmez.</summary>
        public bool VadeBos { get; set; }

        /// <summary>Tahakkukun kod dökümü ya da okunamama nedeni.</summary>
        public string? GibAciklama { get; set; }

        /// <summary>Kayıttaki değer tahakkuktakinden farklı; kayıt değiştirilmedi.</summary>
        public List<string> GibUyarilari { get; set; } = new();
    }
}
