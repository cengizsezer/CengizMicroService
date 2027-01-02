using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CatalogService.Api.Features.Payroll.Commands.CalculatePayroll;
using CatalogService.Api.Features.Payroll.Dtos.Requests;
using CatalogService.Api.Features.Payroll.Enums;
using CatalogService.Api.Features.Payroll.Queries.GetPayrollLawTypes;
using CatalogService.Api.Features.Payroll.Services;
using ClosedXML.Excel;

namespace CatalogService.UnitTests.Payroll
{
    /// <summary>
    /// 2024-2026 sonuçlarını kuruşu kuruşuna sabitler. Beklenen dosya (<c>Veri/bordro-sabit-sonuclar.tsv</c>),
    /// değerler tek parametre setine taşınmadan ÖNCEKİ kodla üretildi. Her satır: senaryo, bütün cevabın özeti,
    /// okunur toplamlar. Mevzuat bilerek değişmedikçe yeniden üretilmez
    /// (<c>BORDRO_SABIT_YAZ=1</c> ortam değişkeniyle yazar). Tutarlar uydurmadır.
    /// </summary>
    public class BordroSabitSonucTests
    {
        private static string Dosya([CallerFilePath] string bu = "") =>
            Path.Combine(Path.GetDirectoryName(bu)!, "Veri", "bordro-sabit-sonuclar.tsv");

        private sealed class OndalikYalin : JsonConverter<decimal>
        {
            public override decimal Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => r.GetDecimal();
            public override void Write(Utf8JsonWriter w, decimal v, JsonSerializerOptions o) =>
                w.WriteStringValue(v.ToString("0.##############", CultureInfo.InvariantCulture));
        }

        private static readonly JsonSerializerOptions Json = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new OndalikYalin() }
        };

        private static string Ozet(object o)
        {
            var dugum = JsonSerializer.SerializeToNode(o, o.GetType(), Json);
            // Dosya üretildikten sonra eklenen alan; sonucu değil yalnız etiketi besler.
            if ((dugum as JsonObject)?["KarDagitimi"] is JsonObject kd) kd.Remove("IstisnaOrani");
            var metin = dugum!.ToJsonString(Json);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(metin)))[..20];
        }

        private static string S(decimal? v) => (v ?? 0m).ToString("0.00", CultureInfo.InvariantCulture);

        private static readonly string[] Kanunlar26 =
            { "00000", "05510", "04691", "05746", "05746-TEKMER", "14857", "06111", "15921", "YATIRIM", "03294", "02828", "05225", "TURIZM", "ISG", "MANUEL" };
        private static readonly string[] KanunlarEski = { "00000", "05510", "04691", "05746", "14857", "06111", "YATIRIM", "02828" };
        private static readonly decimal[] Tutarlar =
            { 0m, 12345.67m, 20002.50m, 26005.50m, 33030m, 47500.55m, 100000m, 198000m, 300000m, 750000.01m, 1400000m, 6000000m };

        public static IEnumerable<(string Ad, CalculatePayrollCommand Komut)> Senaryolar()
        {
            foreach (var yil in new[] { 2024, 2025, 2026 })
            foreach (var tip in new[] { PayrollCalculationType.GrossToNet, PayrollCalculationType.NetToGross })
            foreach (var cal in new[] { PayrollEmployeeType.Normal, PayrollEmployeeType.Retired, PayrollEmployeeType.Honorarium })
            foreach (var kanun in cal == PayrollEmployeeType.Honorarium ? new[] { "00000" } : yil == 2026 ? Kanunlar26 : KanunlarEski)
            foreach (var engel in new[] { 0, 1, 2, 3 })
            for (var i = 0; i < Tutarlar.Length; i++)
            {
                if (yil == 2026 && kanun == "14857" && engel == 0) continue;
                // Anahtarlar tutara göre döner: her düğme her kanunda açık ve kapalı görülür.
                var n = i + engel * 5;
                var yan = yil == 2026 && cal != PayrollEmployeeType.Honorarium && n % 3 != 0;
                var k = new CalculatePayrollCommand
                {
                    Year = yil, CalculationType = tip, EmployeeType = cal, LawCode = kanun,
                    DisabilityType = (PayrollDisabilityType)engel,
                    IncludeMinimumWageExemption = n % 4 != 1, IncludeStampTax = n % 7 != 3,
                    HasMandatoryBes = n % 2 == 0, IsManufacturingSector = n % 3 == 1, IncludeEmployerCost = true,
                    PreviousCumulativeTaxBase = n % 5 == 2 ? 185000.40m : 0m, StartMonth = n % 6 == 4 ? 4 : 1,
                    ArGeEgitimDurumu = (PayrollArGeEgitimDurumu)(n % 3),
                    TesvikAltSecimi = kanun is "YATIRIM" or "05225" ? 1 + n % 2 : null,
                    TurizmKonaklamaOnayi = true, TurizmPrimGunu = n % 2 == 0 ? 30 : 17, IsgDestegiTutari = 1234.56m,
                    ManuelTesvikTuru = (PayrollManuelTesvikTuru)(1 + n % 2), ManuelTesvikDegeri = n % 2 == 0 ? 7.5m : 2500m,
                    YolYemek = yan ? new PayrollYolYemekDto
                    {
                        GunSayisi = 20 + n % 4, YemekGunlukTutar = 260m + 45.5m * (n % 5), YolGunlukTutar = 110m + 65m * (n % 3),
                        YemekOdemeSekli = n % 2 == 0 ? PayrollYanHakOdemeSekli.Kart : PayrollYanHakOdemeSekli.Nakit,
                        YolOdemeSekli = n % 4 < 2 ? PayrollYanHakOdemeSekli.Kart : PayrollYanHakOdemeSekli.Nakit
                    } : null,
                };
                k.Months.Add(new PayrollMonthInputDto { Month = k.StartMonth, Amount = Tutarlar[i] });
                // Yıl içinde zam.
                if (n % 3 == 0) k.Months.Add(new PayrollMonthInputDto { Month = 7, Amount = Math.Round(Tutarlar[i] * 1.27m, 2) });
                yield return ($"{yil}|{tip}|{cal}|{kanun}|engel{engel}|{Tutarlar[i].ToString(CultureInfo.InvariantCulture)}", k);
            }
        }

        private static string HucreOzeti(byte[] xlsx)
        {
            using var wb = new XLWorkbook(new MemoryStream(xlsx));
            var sb = new StringBuilder();
            foreach (var ws in wb.Worksheets)
            foreach (var h in ws.CellsUsed())
                sb.Append(h.Address).Append('=').Append(h.GetFormattedString(CultureInfo.InvariantCulture)).Append('\n');
            return Ozet(new { M = sb.ToString() });
        }

        private static List<string> Uret()
        {
            var satirlar = new List<string>();
            var isleyici = new CalculatePayrollCommandHandler(new PayrollCalculationEngine());
            var excel = new PayrollCalculationExportService();
            var sira = 0;
            foreach (var (ad, k) in Senaryolar())
            {
                var r = isleyici.Handle(k, default).Result;
                satirlar.Add(r.HonorariumTotals is { } h && k.EmployeeType == PayrollEmployeeType.Honorarium
                    ? $"{ad}\t{Ozet(r)}\t{S(h.TotalGrossHonorarium)}\t{S(h.TotalNetHonorarium)}\t"
                    : $"{ad}\t{Ozet(r)}\t{S(r.Totals!.TotalGrossSalary)}\t{S(r.Totals.TotalNetSalary)}\t{S(r.Totals.TotalEmployerCost)}");
                if (sira++ % 97 != 0) continue;
                var istek = new CalculatePayrollRequest { Year = k.Year, LawCode = k.LawCode, IncludeEmployerCost = true, HasMandatoryBes = k.HasMandatoryBes, DisabilityType = k.DisabilityType, TesvikAltSecimi = k.TesvikAltSecimi, YolYemek = k.YolYemek };
                satirlar.Add($"excel|{ad}\t{HucreOzeti(excel.ExportToExcel(r, istek))}");
            }

            foreach (var yil in new[] { 2024, 2025, 2026 })
                satirlar.Add($"kanunlar|{yil}\t{Ozet(new GetPayrollLawTypesQueryHandler().Handle(new GetPayrollLawTypesQuery { Year = yil }, default).Result)}");

            var kar = new DistributionComparisonService();
            var karExcel = new DistributionExportService();
            foreach (var yil in new[] { 2023, 2024, 2025, 2026 })
            foreach (var stopaj in new[] { 0.05m, 0.10m, 0.15m })
            foreach (var brut in new[] { 0m, 150000.55m, 380000m, 800000m, 1900000m, 1900000.01m, 3000000.02m, 4300000.01m, 5300000m, 5300000.01m, 9000000m, 12345678.91m })
            {
                var r = kar.Compare(yil, brut, Math.Round(brut * 0.31m, 2), Math.Round(brut * 0.69m, 2), stopaj);
                satirlar.Add($"kar|{yil}|{stopaj.ToString(CultureInfo.InvariantCulture)}|{brut.ToString(CultureInfo.InvariantCulture)}\t{Ozet(r)}\t{S(r.KarDagitimi.F_GelirVergisi)}\t{S(r.KarDagitimi.NetVergiMaliyeti)}\t{S(r.NetFark)}");
                if (brut == 9000000m)
                    satirlar.Add($"kar-excel|{yil}|{stopaj.ToString(CultureInfo.InvariantCulture)}\t{HucreOzeti(karExcel.ExportToExcel(r, stopaj, yil))}");
            }
            return satirlar;
        }

        [Fact]
        public void Sonuclar_2024_2026_kurusu_kurusuna_ayni()
        {
            var simdi = Uret();
            if (Environment.GetEnvironmentVariable("BORDRO_SABIT_YAZ") == "1")
                File.WriteAllText(Dosya(), string.Join('\n', simdi) + "\n");

            var beklenen = File.ReadAllText(Dosya()).Replace("\r", "").TrimEnd('\n').Split('\n');
            Assert.True(beklenen.Length > 4000, $"Senaryo dosyası eksik: {beklenen.Length}");
            Assert.Equal(beklenen.Length, simdi.Count);
            var farklar = beklenen.Zip(simdi).Where(x => x.First != x.Second).ToList();
            Assert.True(farklar.Count == 0,
                $"{farklar.Count} senaryo değişti:\n" + string.Join('\n', farklar.Take(8).Select(f => $"önce  {f.First}\nşimdi {f.Second}")));
        }
    }
}
