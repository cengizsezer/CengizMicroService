using CatalogService.Api.Features.Payroll.Entities;
using CatalogService.Api.Features.Payroll.Parametreler;

namespace CatalogService.Api.Features.Payroll.Services.Models
{
    public class PayrollCalculationContext
    {
        /// <summary>Yol/yemek istisnalarının okunduğu set.</summary>
        public BordroParametreSeti? Parametreler { get; set; }

        /// <summary>15921: işverenin KVSK hissesinden karşılanan kısım (oran).</summary>
        public decimal KvskKapsami { get; set; }

        public PayrollParameter Parameter { get; set; } = default!;
        public List<PayrollTaxBracket> TaxBrackets { get; set; } = new();
        public PayrollDisabilityExemption? DisabilityExemption { get; set; }
        public bool IsManufacturingSector { get; set; }
        public PayrollEmployeeTaxIncentive EmployeeTaxIncentive { get; set; } = PayrollEmployeeTaxIncentive.None;

        /// <summary>Emekli çalışanda SGDP işveren oranı (2026+). null: işveren tarafında normal çalışan oranları.</summary>
        public decimal? RetiredSgdpEmployerRate { get; set; }
    }
}
