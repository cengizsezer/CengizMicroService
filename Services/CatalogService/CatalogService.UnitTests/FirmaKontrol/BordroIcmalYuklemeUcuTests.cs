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

        private static readonly string LucaDosya = LucaUcretBordrosuParserTests.LucaDosya;

        [Theory]
        [InlineData("icmal.csv")]
        [InlineData("icmal")]
        [InlineData("icmal.ods")]
        public async Task Xlsx_xls_disi_uzanti_415_ve_acik_mesajla_reddedilir_hicbir_sey_kaydedilmez(string dosyaAdi)
        {
            var (ctrl, ad) = Kur();
            // İçerik geçerli bir .xlsx bile olsa uzantı belirleyicidir.
            var sonuc = await ctrl.YukleBordroIcmal(FirmaId, Yil, [Dosya(File.ReadAllBytes(OrnekDosya), dosyaAdi)], default);

            var obj = Assert.IsType<ObjectResult>(sonuc.Result);
            Assert.Equal(StatusCodes.Status415UnsupportedMediaType, obj.StatusCode);
            var mesaj = obj.Value!.GetType().GetProperty("mesaj")!.GetValue(obj.Value) as string;
            Assert.Equal(FirmaKontrolController.BordroIcmalUzantiMesaji, mesaj);

            await using var db = Context(ad);
            Assert.Equal(0, await db.BordroIcmalAylari.CountAsync());
        }

        [Theory]
        [InlineData("luca-aralik.xls")]
        [InlineData("LUCA.XLS")]
        public async Task Luca_xls_kabul_edilir_yalniz_o_ay_kaydedilir(string dosyaAdi)
        {
            var (ctrl, ad) = Kur();
            var sonuc = await ctrl.YukleBordroIcmal(FirmaId, Yil, [Dosya(File.ReadAllBytes(LucaDosya), dosyaAdi)], default);

            var ok = Assert.IsType<OkObjectResult>(sonuc.Result);
            var dto = Assert.IsType<BordroIcmalYuklemeSonucuDto>(ok.Value);
            Assert.True(dto.Basarili);
            var d = Assert.Single(dto.Dosyalar);
            Assert.Equal("LucaAylik", d.Bicim);
            Assert.Equal([12], d.Aylar);

            await using var db = Context(ad);
            Assert.Equal(12, (await db.BordroIcmalAylari.SingleAsync()).Ay);
        }

        [Fact]
        public async Task Cok_dosya_tek_istekte_her_biri_ayri_sonuc_alir()
        {
            var (ctrl, ad) = Kur();
            var sonuc = await ctrl.YukleBordroIcmal(FirmaId, Yil,
            [
                Dosya(File.ReadAllBytes(LucaDosya), "aralik.xls"),
                Dosya([1, 2, 3], "bozuk.xls"),
                Dosya([1, 2, 3], "notlar.csv"),
            ], default);

            var dto = Assert.IsType<BordroIcmalYuklemeSonucuDto>(Assert.IsType<OkObjectResult>(sonuc.Result).Value);
            Assert.Equal(["aralik.xls", "bozuk.xls", "notlar.csv"], dto.Dosyalar.Select(d => d.DosyaAdi));
            Assert.Equal([true, false, false], dto.Dosyalar.Select(d => d.Kaydedildi));

            await using var db = Context(ad);
            Assert.Equal(1, await db.BordroIcmalAylari.CountAsync());
        }

        [Fact]
        public async Task Hicbir_dosya_kaydedilmezse_400()
        {
            var (ctrl, _) = Kur();
            var sonuc = await ctrl.YukleBordroIcmal(FirmaId, 2025, [Dosya(File.ReadAllBytes(LucaDosya), "aralik.xls")], default);

            var dto = Assert.IsType<BordroIcmalYuklemeSonucuDto>(Assert.IsType<BadRequestObjectResult>(sonuc.Result).Value);
            Assert.False(dto.Basarili);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(13)]
        public async Task Tek_ay_silme_gecersiz_ay_400(int ay)
        {
            var (ctrl, _) = Kur();
            Assert.IsType<BadRequestObjectResult>(await ctrl.SilBordroIcmalAyi(FirmaId, ay, Yil, default));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(13)]
        public async Task Bordro_yok_gecersiz_ay_400(int ay)
        {
            var (ctrl, _) = Kur();
            Assert.IsType<BadRequestObjectResult>((await ctrl.BordroYokIsaretle(FirmaId, ay, Yil, default)).Result);
        }

        [Fact]
        public async Task Bordro_yok_ucu_ayi_isaretler_ve_icmali_doner()
        {
            var (ctrl, _) = Kur();
            var ok = Assert.IsType<OkObjectResult>((await ctrl.BordroYokIsaretle(FirmaId, 4, Yil, default)).Result);
            var icmal = Assert.IsType<BordroIcmalDto>(ok.Value);
            Assert.True(Assert.Single(icmal.Aylar, a => a.Ay == 4).BordroYok);
        }

        [Fact]
        public async Task Tek_ay_silme_yalniz_o_ayi_siler()
        {
            var (ctrl, ad) = Kur();
            await ctrl.YukleBordroIcmal(FirmaId, Yil, [Dosya(File.ReadAllBytes(OrnekDosya), "icmal.xlsx")], default);

            Assert.IsType<NoContentResult>(await ctrl.SilBordroIcmalAyi(FirmaId, 3, Yil, default));

            await using var db = Context(ad);
            var aylar = await db.BordroIcmalAylari.Select(a => a.Ay).OrderBy(a => a).ToListAsync();
            Assert.Equal(Enumerable.Range(1, 12).Where(m => m != 3), aylar);
        }

        [Theory]
        [InlineData("ornek-bordro-icmali-2026.xlsx")]
        [InlineData("ORNEK.XLSX")]
        public async Task Xlsx_kabul_edilir(string dosyaAdi)
        {
            var (ctrl, ad) = Kur();
            var sonuc = await ctrl.YukleBordroIcmal(FirmaId, Yil, [Dosya(File.ReadAllBytes(OrnekDosya), dosyaAdi)], default);

            var ok = Assert.IsType<OkObjectResult>(sonuc.Result);
            Assert.True(Assert.IsType<BordroIcmalYuklemeSonucuDto>(ok.Value).Basarili);

            await using var db = Context(ad);
            Assert.Equal(12, await db.BordroIcmalAylari.CountAsync());
        }
    }
}
