using CatalogService.Api.Features.Payroll.Configuration;
using CatalogService.Api.Features.Payroll.Enums;

using CatalogService.Api.Features.Payroll.Parametreler;

namespace CatalogService.Api.Features.Payroll.Services.Models
{
    // Çalışan tarafı teşvik: AÜ GV istisnasından sonra kalan vergiye uygulanan oran + DV istisnası
    // + (26322, 15921, 02828) sigortalı hissesinin karşılanması.
    // Kural tablosundan yalnızca Resolve ile çözülür; motor kanun kodunu bilmez.
    public class PayrollEmployeeTaxIncentive
    {
        public static readonly PayrollEmployeeTaxIncentive None = new();

        public decimal IncomeTaxIncentiveRate { get; init; }
        public bool IsStampTaxExempt { get; init; }

        /// <summary>GV ve DV teşvikinin uygulandığı brüt ücret üst sınırı (asgari ücret × 40). null: sınırsız.</summary>
        public decimal? WageCeiling { get; init; }

        /// <summary>Karşılanan sigortalı kalemleri (SGK / İSP), asgari ücret tabanında — net artar.</summary>
        public TesvikKalemleri EmployeeCoveredItems { get; init; }

        public static PayrollEmployeeTaxIncentive Resolve(
            BordroParametreSeti set, CozulmusTesvik tesvik, PayrollArGeEgitimDurumu egitimDurumu, bool sigortaliKurallariUygulanir,
            decimal? ucretTavani = null)
        {
            var kural = tesvik.Kural;
            var sigortali = sigortaliKurallariUygulanir
                ? tesvik.Kalemler & TesvikKalemleri.Sigortali
                : TesvikKalemleri.Yok;

            if (kural.Gv == GvTesvikTuru.Yok && !kural.DvMuaf && sigortali == TesvikKalemleri.Yok)
                return None;

            return new()
            {
                IncomeTaxIncentiveRate = kural.Gv switch
                {
                    GvTesvikTuru.Tam => set.Oran("g4691"),
                    GvTesvikTuru.EgitimeGore => egitimDurumu switch
                    {
                        PayrollArGeEgitimDurumu.Doktora95 => set.Oran("gDok"),
                        PayrollArGeEgitimDurumu.YuksekLisans90 => set.Oran("gYl"),
                        _ => set.Oran("gDig")
                    },
                    _ => 0m
                },
                IsStampTaxExempt = kural.DvMuaf,
                WageCeiling = kural.Gv != GvTesvikTuru.Yok || kural.DvMuaf ? ucretTavani : null,
                EmployeeCoveredItems = sigortali
            };
        }
    }
}
