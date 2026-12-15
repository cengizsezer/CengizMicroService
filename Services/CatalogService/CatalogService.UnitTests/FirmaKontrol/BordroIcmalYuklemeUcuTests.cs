using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Controllers;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CatalogService.UnitTests.FirmaKontrol
{
    /// <summary>
    /// POST {firmaId}/bordro-icmal ucunun dosya kapısı. Controller gerçek servisle (InMemory)
    /// kurulur; bordro dışındaki servisler bu uçta kullanılmadığı için null verilir.
    /// </summary>
    public class BordroIcmalYuklemeUcuTests
    {
        private const int FirmaId = 1;
        private const int Yil = 2026;

        private static readonly string OrnekDosya = Path.Combine(
            AppContext.BaseDirectory, "TestData", "BordroMutabakat", "ornek-bordro-icmali-2026.xlsx");

        private static (FirmaKontrolController Ctrl, string DbAdi) Kur()
        {
            var ad = $"bordro-uc-{Guid.NewGuid()}";
            using (var db = Context(ad))
            {
                db.Firmalar.Add(new Firma { Id = FirmaId, Unvan = "Örnek A.Ş.", KisaAd = "Örnek" });
                db.SaveChanges();
            }

            var ctrl = new FirmaKontrolController(
                null!, null!, null!, null!, null!,
                new BordroMutabakatService(Context(ad)),
                NullLogger<FirmaKontrolController>.Instance);
            return (ctrl, ad);
        }

        private static CatalogContext Context(string ad) =>
            new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(ad).Options,
                new FixedTenantAccessor("201"));

        private static IFormFile Dosya(byte[] icerik, string ad) =>
            new FormFile(new MemoryStream(icerik), 0, icerik.Length, "file", ad);

        [Theory]
        [InlineData("icmal.xls")]
        [InlineData("ICMAL.XLS")]
        [InlineData("icmal.csv")]
        [InlineData("icmal")]
        public async Task Xlsx_disi_uzanti_415_ve_acik_mesajla_reddedilir_hicbir_sey_kaydedilmez(string dosyaAdi)
        {
            var (ctrl, ad) = Kur();
            // İçerik geçerli bir .xlsx bile olsa uzantı belirleyicidir.
            var sonuc = await ctrl.YukleBordroIcmal(FirmaId, Yil, Dosya(File.ReadAllBytes(OrnekDosya), dosyaAdi), default);

            var obj = Assert.IsType<ObjectResult>(sonuc.Result);
            Assert.Equal(StatusCodes.Status415UnsupportedMediaType, obj.StatusCode);
            var mesaj = obj.Value!.GetType().GetProperty("mesaj")!.GetValue(obj.Value) as string;
            Assert.Equal(
                "Bu ekran yalnız .xlsx kabul ediyor; dosyayı Excel'de .xlsx olarak kaydedip tekrar yükleyin.",
                mesaj);

            await using var db = Context(ad);
            Assert.Equal(0, await db.BordroIcmalAylari.CountAsync());
        }

        [Theory]
        [InlineData("ornek-bordro-icmali-2026.xlsx")]
        [InlineData("ORNEK.XLSX")]
        public async Task Xlsx_kabul_edilir(string dosyaAdi)
        {
            var (ctrl, ad) = Kur();
            var sonuc = await ctrl.YukleBordroIcmal(FirmaId, Yil, Dosya(File.ReadAllBytes(OrnekDosya), dosyaAdi), default);

            var ok = Assert.IsType<OkObjectResult>(sonuc.Result);
            Assert.True(Assert.IsType<BordroIcmalYuklemeSonucuDto>(ok.Value).Basarili);

            await using var db = Context(ad);
            Assert.Equal(12, await db.BordroIcmalAylari.CountAsync());
        }
    }
}
