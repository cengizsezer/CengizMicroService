namespace CatalogService.Api.Features.Declarations.Entities
{
    /// <summary>
    /// Tutar ve vadenin kaynağı. Amount/DueDate sütunları NOT NULL olduğu için "boş" bilgisi burada tutulur;
    /// 0 tutar ile okunamamış tutar böyle ayrılır.
    /// </summary>
    public enum AlanKaynagi : byte
    {
        /// <summary>Kullanıcı girdi; GİB belgesi değiştirmez.</summary>
        Elle = 0,
        /// <summary>Tahakkuk fişinden okundu.</summary>
        Gib = 1,
        /// <summary>Bilinmiyor (tahakkuk okunamadı ya da gelmedi); sütundaki değer yer tutucudur.</summary>
        Bos = 2
    }

    public class Declaration
    {
        public int Id { get; set; }

        public string TenantNo { get; set; } = default!;
        public string CompanyName { get; set; } = string.Empty;

        public string DeclarationType { get; set; } = string.Empty;
        public int Year { get; set; }
        public int Month { get; set; }

        public decimal Amount { get; set; }
        public DateTime DueDate { get; set; }

        public DeclarationStatus DeclarationStatus { get; set; } = DeclarationStatus.Draft;
        public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;

        public DateTime? PaymentDate { get; set; }
        public string? Note { get; set; }

        /// <summary>
        /// ESKİ bağ: dbo.CustomerCompanies (seed'li PKF grup listesi). Kod artık okumaz; kolon geçmiş kayıtlar ve
        /// geri dönüş için duruyor. Yeni kayıtlarda 0.
        /// </summary>
        public int CustomerCompanyId { get; set; }

        /// <summary>
        /// Firmalarım (dbo.Firmalar) bağı — AddDeclarationFirmaId migration'ı mevcut kayıtları VKN ile eşledi.
        /// Boşsa eşleşmeyen kayıttır; Takip'te "Eşleşmeyen firma" grubunda eski CompanyName ile görünür.
        /// </summary>
        public int? FirmaId { get; set; }

        /// <summary><see cref="Amount"/> nereden geldi. Eski kayıtların hepsi Elle: GİB belgesi onları ezmez.</summary>
        public AlanKaynagi TutarKaynagi { get; set; }

        /// <summary><see cref="DueDate"/> nereden geldi.</summary>
        public AlanKaynagi VadeKaynagi { get; set; }

        /// <summary>DueDate sütunu boş bırakılamıyor; <see cref="AlanKaynagi.Bos"/> iken bu yer tutucu yazılır, ekrana çıkmaz.</summary>
        public static readonly DateTime BosVade = new(1900, 1, 1);
    }
}
