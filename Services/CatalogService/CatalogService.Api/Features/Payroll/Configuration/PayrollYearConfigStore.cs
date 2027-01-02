using CatalogService.Api.Features.Payroll.Entities;
using CatalogService.Api.Features.Payroll.Enums;
using CatalogService.Api.Features.Payroll.Parametreler;

namespace CatalogService.Api.Features.Payroll.Configuration
{
    /// <summary>
    /// Motorun kullandığı entity biçimindeki yıl paketi. Burada değer YOK: hepsi
    /// <see cref="BordroParametreSeti"/>'nden kurulur.
    /// </summary>
    public static class PayrollYearConfigStore
    {
        public static readonly IReadOnlyDictionary<int, PayrollYearConfig> All =
            KodBordroParametreleri.Tumu.Values.Where(x => x.BordroVar).ToDictionary(x => x.Yil, Kur);

        public static PayrollYearConfig Get(int year)
        {
            if (!All.TryGetValue(year, out var config))
                throw new InvalidOperationException($"'{year}' yılı için payroll konfigürasyonu tanımlı değil.");

            return config;
        }

        public static IReadOnlyList<int> SupportedYears => All.Keys.OrderBy(y => y).ToList();

        public static PayrollYearConfig Kur(BordroParametreSeti s) => new()
        {
            RetiredSgdpEmployerRate = s.OranBul("sgdpV"),
            IncomeTaxIncentiveCeilingMultiplier = s.Bul("kat40"),
            Parameter = new PayrollParameter
            {
                Year = s.Yil,
                IsActive = true,
                SgkEmployeeRate = s.Oran("sgkI"),
                UnemploymentEmployeeRate = s.Oran("ispI"),
                RetiredSgkEmployeeRate = s.Oran("sgdpI"),
                RetiredUnemploymentEmployeeRate = s.Oran("sgdpIsp"),
                StampTaxRate = s.Oran("dv"),
                BesEmployeeRate = s.Oran("bes"),
                MinimumWageGrossAmount = s["au"],
                SgkEmployerMYORate = s.Oran("myo"),
                SgkEmployerGSSRate = s.Oran("gss"),
                SgkEmployerKVSKRate = s.Oran("kvsk"),
                UnemploymentEmployerRate = s.Oran("ispV"),
                SgkCeilingMultiplier = s["kat"],
                Incentive05510TreasuryRate = s.Oran("tes"),
                Incentive05510ManufacturingRate = s.Oran("tesI"),
            },
            TaxBrackets = new List<PayrollTaxBracket>
            {
                new() { Year = s.Yil, Order = 1, MinAmount = 0m, MaxAmount = s["d1"], TaxRate = s.Oran("o1") },
                new() { Year = s.Yil, Order = 2, MinAmount = s["d1"], MaxAmount = s["d2"], TaxRate = s.Oran("o2") },
                new() { Year = s.Yil, Order = 3, MinAmount = s["d2"], MaxAmount = s["d3"], TaxRate = s.Oran("o3") },
                new() { Year = s.Yil, Order = 4, MinAmount = s["d3"], MaxAmount = s["d4"], TaxRate = s.Oran("o4") },
                new() { Year = s.Yil, Order = 5, MinAmount = s["d4"], MaxAmount = null, TaxRate = s.Oran("o5") },
            },
            DisabilityExemptions = new List<PayrollDisabilityExemption>
            {
                new() { Year = s.Yil, DisabilityType = PayrollDisabilityType.None, MonthlyExemptionAmount = 0m },
                new() { Year = s.Yil, DisabilityType = PayrollDisabilityType.FirstDegree, MonthlyExemptionAmount = s["e1"] },
                new() { Year = s.Yil, DisabilityType = PayrollDisabilityType.SecondDegree, MonthlyExemptionAmount = s["e2"] },
                new() { Year = s.Yil, DisabilityType = PayrollDisabilityType.ThirdDegree, MonthlyExemptionAmount = s["e3"] },
            },
        };
    }
}
