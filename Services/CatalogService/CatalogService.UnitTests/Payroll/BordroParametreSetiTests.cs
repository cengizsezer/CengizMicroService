using System.Text.Json;
using CatalogService.Api.Features.Payroll.Commands.CalculatePayroll;
using CatalogService.Api.Features.Payroll.Configuration;
using CatalogService.Api.Features.Payroll.Enums;
using CatalogService.Api.Features.Payroll.Parametreler;
using CatalogService.Api.Features.Payroll.Queries.GetPayrollLawTypes;
using CatalogService.Api.Features.Payroll.Services;

namespace CatalogService.UnitTests.Payroll
{
    /// <summary>Hesabın okuduğu set ile ekranın gösterdiği 85 alanın aynı olduğunu sınar.</summary>
    public class BordroParametreSetiTests
    {
        private sealed class Kaynak(BordroParametreSeti set) : IBordroParametreKaynagi
        {
            public BordroParametreSeti? Bul(int yil) => yil == set.Yil ? set : null;
            public IReadOnlyList<int> Yillar => new[] { set.Yil };
        }

        private static readonly BordroParametreSeti Set26 = KodBordroParametreleri.Tumu[2026];

        [Fact]
        public void Alan_listesi_85_ve_2026_setinde_hepsi_dolu()
        {
            Assert.Equal(85, BordroParametreAlanlari.Tumu.Count);
            Assert.Equal(85, BordroParametreAlanlari.Tumu.Select(x => x.Anahtar).Distinct().Count());
            Assert.Equal(BordroParametreAlanlari.Tumu.Select(x => x.Anahtar).Order(), Set26.Degerler.Keys.Order());
            Assert.Equal(new[] { 2023, 2024, 2025, 2026 }, KodBordroParametreKaynagi.Ornek.Yillar);
            Assert.Equal(new[] { 2024, 2025, 2026 }, PayrollYearConfigStore.SupportedYears);
        }

        // Stopaj seçenekleri istekle gelir; sunucu hesabı değil, ekranın seçenek düğmelerini besler.
        private static readonly string[] YalnizSecenek = { "st1", "st2", "st3" };

        private static readonly List<CalculatePayrollCommand> Komutlar = BordroSabitSonucTests.Senaryolar()
            .Where(x => x.Komut.Year == 2026 && x.Komut.CalculationType == PayrollCalculationType.GrossToNet)
            .Select(x => x.Komut).ToList();

        /// <summary>Bütün 2026 senaryolarının tek metne indirgenmiş sonucu.</summary>
        private static string Sonuc(BordroParametreSeti set)
        {
            var kaynak = new Kaynak(set);
            var isleyici = new CalculatePayrollCommandHandler(new PayrollCalculationEngine(), kaynak);
            var s = new System.Text.StringBuilder();
            s.Append(JsonSerializer.Serialize(new GetPayrollLawTypesQueryHandler(kaynak).Handle(new GetPayrollLawTypesQuery { Year = 2026 }, default).Result));
            foreach (var k in Komutlar)
            {
                try { s.Append(JsonSerializer.Serialize(isleyici.Handle(k, default).Result)); }
                catch (PayrollGirdiHatasi h) { s.Append(h.Message); } // teşvik "yok" yapıldı
            }
            var kar = new DistributionComparisonService(kaynak);
            foreach (var brut in new[] { 5250000m, 5300000.01m, 11000000m, 30000000m })
                s.Append(JsonSerializer.Serialize(kar.Compare(2026, brut, 0m, 0m, 0.15m)));
            return s.ToString();
        }

        [Fact]
        public void Her_alan_degisince_hesap_degisir()
        {
            var asil = Sonuc(Set26);
            var etkisiz = new List<string>();
            foreach (var a in BordroParametreAlanlari.Tumu.Where(x => !YalnizSecenek.Contains(x.Anahtar)))
            {
                var v = Set26[a.Anahtar];
                var yeni = a.Birim switch
                {
                    BordroParametreBirimi.VarYok => 0m,
                    BordroParametreBirimi.Ay => a.Anahtar == "turB" ? 6m : 11m,
                    BordroParametreBirimi.Tutar => v == 0 ? 10m : v * 0.97m,
                    BordroParametreBirimi.Kat => v * 0.9m,
                    _ => v == 0 ? 1m : v * 0.9m
                };
                if (Sonuc(Set26.Ile(a.Anahtar, yeni)) == asil) etkisiz.Add(a.Anahtar);
            }
            Assert.True(etkisiz.Count == 0, "Hesabı etkilemeyen alanlar: " + string.Join(", ", etkisiz));
        }

        [Fact]
        public void Yazilar_setteki_orani_gosterir()
        {
            var set = Set26.Ile("k50", 62.5m).Ile("ist", 40m);
            Assert.Equal("05225 – Kültür yatırımı/girişimi (Yatırım dönemi %62,5)",
                PayrollTesvikKurallari.Bul("05225", set)!.Coz(1).Etiket);
            Assert.Equal(0.40m, new DistributionComparisonService(new Kaynak(set)).Compare(2026, 100m, 0, 0, 0.15m).KarDagitimi.IstisnaOrani);
        }

        [Theory]
        [InlineData(2027)]
        [InlineData(2022)]
        public async Task Onaysiz_yil_anlasilir_mesajla_reddedilir_2026ya_dusmez(int yil)
        {
            var mesaj = BordroYilMesaji.HesapYok(yil);
            var k = new CalculatePayrollCommand { Year = yil, Months = new() { new() { Month = 1, Amount = 50000m } } };
            Assert.Equal(mesaj, (await Assert.ThrowsAsync<PayrollGirdiHatasi>(
                () => new CalculatePayrollCommandHandler(new PayrollCalculationEngine()).Handle(k, default))).Message);
            Assert.Equal(mesaj, (await Assert.ThrowsAsync<PayrollGirdiHatasi>(
                () => new GetPayrollLawTypesQueryHandler().Handle(new GetPayrollLawTypesQuery { Year = yil }, default))).Message);
            Assert.Equal(mesaj, Assert.Throws<PayrollGirdiHatasi>(
                () => new DistributionComparisonService().Compare(yil, 1000000m, 0, 0, 0.15m)).Message);
        }
    }
}
