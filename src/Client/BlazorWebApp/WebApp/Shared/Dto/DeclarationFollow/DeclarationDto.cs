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

        /// <summary>Doluysa tutar bilinmiyor; Amount yerine bu metin gösterilir.</summary>
        public string? TutarBos { get; set; }

        /// <summary>Vade bilinmiyor; DueDate gösterilmez.</summary>
        public bool VadeBos { get; set; }
        public string? GibAciklama { get; set; }
        public List<string> GibUyarilari { get; set; } = new();
    }
}
