using CatalogService.Api.Features.Payroll.Dtos.Shared;
using CatalogService.Api.Features.Payroll.Services.Interfaces;

using CatalogService.Api.Features.Payroll.Parametreler;

namespace CatalogService.Api.Features.Payroll.Services
{
    public class DistributionComparisonService : IDistributionComparisonService
    {
        private readonly IBordroParametreKaynagi _parametreler;

        public DistributionComparisonService(IBordroParametreKaynagi? parametreler = null) =>
            _parametreler = parametreler ?? KodBordroParametreKaynagi.Ornek;

        public DistributionComparisonResultDto Compare(
            int year,
            decimal yillikBrut,
            decimal yillikVergiMaliyeti,
            decimal yillikNet,
            decimal stopajOrani)
        {
            if (_parametreler.Bul(year) is not { } set)
                throw new PayrollGirdiHatasi(BordroYilMesaji.HesapYok(year));
            var beyanSiniri = set["bey"];

            var huzurHakki = BuildHuzurHakki(yillikBrut, yillikVergiMaliyeti, yillikNet, set.Oran("gec"));
            var karDagitimi = BuildKarDagitimi(yillikBrut, stopajOrani, beyanSiniri, set);

            var hhMaliyeti = huzurHakki.G_NetVergiMaliyeti;
            var kdMaliyeti = karDagitimi.NetVergiMaliyeti;

            AvantajliYontem avantajli;
            if (Math.Abs(hhMaliyeti - kdMaliyeti) < 0.01m)
                avantajli = AvantajliYontem.Esit;
            else
                avantajli = hhMaliyeti < kdMaliyeti
                    ? AvantajliYontem.HuzurHakki
                    : AvantajliYontem.KarDagitimi;

            return new DistributionComparisonResultDto
            {
                Year = year,
                StopajOrani = stopajOrani,
                BeyanSiniri = beyanSiniri,
                HuzurHakki = huzurHakki,
                KarDagitimi = karDagitimi,
                AvantajliYontem = avantajli,
                NetFark = Round2(Math.Abs(hhMaliyeti - kdMaliyeti))
            };
        }

        private HuzurHakkiBreakdownDto BuildHuzurHakki(
            decimal yillikBrut,
            decimal yillikVergiMaliyeti,
            decimal yillikNet,
            decimal geciciVergiOrani)
        {
            var a = Round2(yillikBrut);
            var b = Round2(yillikVergiMaliyeti);
            var c = a == 0 ? 0m : Round2(b / a * 100m);
            var d = Round2(yillikNet);
            var e = geciciVergiOrani;
            var f = Round2(a * e);
            var g = Round2(b - f);

            return new HuzurHakkiBreakdownDto
            {
                A_YillikBrut = a,
                B_VergiMaliyeti = b,
                C_OrtalamaVergiOrani = c,
                D_NetEleGecen = d,
                E_GeciciVergiOrani = e,
                F_GeciciVergiAvantaji = f,
                G_NetVergiMaliyeti = g
            };
        }

        private KarDagitimiBreakdownDto BuildKarDagitimi(
            decimal yillikBrut,
            decimal stopajOrani,
            decimal beyanSiniri,
            BordroParametreSeti set)
        {
            var a = Round2(yillikBrut);
            var b = Round2(a * stopajOrani);
            var c = Round2(a - b);

            var istisna = set.Oran("ist");
            var d = Round2(a * istisna);
            var e = Round2(a * (1m - istisna));

            decimal f;
            decimal ortVergiOrani;
            decimal g;
            decimal netVergiMaliyeti;

            // GVK mükerrer 86: brüt kar dağıtımı beyan sınırını AŞARSA yıllık beyanname
            // verilir. Sınıra eşit olan beyan vermez → karşılaştırma ">" (">=" değil).
            if (a > beyanSiniri)
            {
                // Beyan var → ücret dışı tarifeyle artan oranlı vergi.
                f = UcretDisiVergi(e, set);
                ortVergiOrani = e == 0 ? 0m : Round2(f / e * 100m);
                g = Round2(f - b);
                netVergiMaliyeti = f;
            }
            else
            {
                // Beyan yok → stopaj (B) nihai vergidir.
                f = 0m;
                ortVergiOrani = 0m;
                g = 0m;
                netVergiMaliyeti = b;
            }

            return new KarDagitimiBreakdownDto
            {
                A_BrutKarDagitimi = a,
                StopajOrani = stopajOrani,
                B_Stopaj = b,
                C_NetEleGecen = c,
                IstisnaOrani = istisna,
                D_YuzdeElliIstisna = d,
                E_BeyanaTabiGelir = e,
                F_GelirVergisi = f,
                OrtalamaVergiOrani = ortVergiOrani,
                G_IlaveVergi = g,
                NetVergiMaliyeti = netVergiMaliyeti
            };
        }

        private static decimal Round2(decimal value)
            => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        /// <summary>Kâr dağıtımı (ücret dışı gelir) artan oranlı gelir vergisi.</summary>
        private static decimal UcretDisiVergi(decimal matrah, BordroParametreSeti set)
        {
            if (matrah <= 0m) return 0m;

            decimal vergi = 0m, alt = 0m;
            for (var i = 1; i <= 5 && matrah > alt; i++)
            {
                var ust = i == 5 ? matrah : Math.Min(matrah, set[$"x{i}"]);
                vergi += (ust - alt) * set.Oran($"w{i}");
                alt = ust;
            }
            return Round2(vergi);
        }
    }
}
