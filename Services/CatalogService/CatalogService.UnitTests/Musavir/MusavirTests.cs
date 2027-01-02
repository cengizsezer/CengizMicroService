using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using CatalogService.Api.Features.Ajanlar;
using CatalogService.Api.Features.Musavir;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using CatalogService.UnitTests.Muhasebe;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CatalogService.UnitTests.Musavir
{
    /// <summary>Başlangıç verisi depodaki gerçek JSON'dan okunur; sayıları ve durumları da burada sınanır.</summary>
    public class MusavirTests
    {
        private readonly string _ad = $"musavir-{Guid.NewGuid():N}";
        private static readonly MusavirSeed.Kok Veri = MusavirSeed.Oku(AppContext.BaseDirectory);

        private CatalogContext Db() => new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(_ad).Options, new FixedTenantAccessor("500"));
        private MusavirService Servis(CatalogContext db) => new(db, TestSaati.Gun(new(2027, 1, 2)), new SabitKullanici());

        private async Task<MusavirDto> Kur()
        {
            await using var db = Db();
            await MusavirSeed.SeedAsync(db, Veri);
            return await Servis(db).HepsiAsync();
        }

        private static IEnumerable<MusavirKalemDto> Kalemler(MusavirDto d) => d.Bolumler.SelectMany(b => b.Kartlar).SelectMany(k => k.Kalemler);

        [Fact]
        public async Task Baslangic_verisi_14_bolum_133_kalem_17_belge()
        {
            var d = await Kur();
            Assert.Equal(new[] { 2026, 2027 }, d.Yillar.Select(y => y.Yil));
            Assert.Equal(14, d.Bolumler.Count);
            Assert.Equal(17, d.Belgeler.Count);
            Assert.All(d.Belgeler, b => Assert.True(MusavirService.AdresGecerli(b.Adres), b.Adres));
            Assert.Equal(133, Kalemler(d).Count());
            Assert.Equal(4, Kalemler(d).Count(k => k.AnaAd is not null));

            var y27 = Kalemler(d).Select(k => (k.Ad, D: k.Degerler.Single(x => x.Yil == 2027))).ToList();
            Assert.Equal(128, y27.Count(x => x.D.Durum == MusavirDurum.Kesin));
            Assert.Equal(3, y27.Count(x => x.D.Durum == MusavirDurum.TeyitEt));
            Assert.Equal(new[] { "Kıdem tazminatı tavanı", "Günlük yemek bedeli, SGK" }, y27.Where(x => x.D.Durum == MusavirDurum.Bekleniyor).Select(x => x.Ad));
            Assert.All(y27, x => Assert.True(x.D.Durum == MusavirDurum.Bekleniyor || x.D.Sayi is not null || x.D.Metin is not null, x.Ad));

            // Boş 2026 tutarları tahminle doldurulmadı, teyit edilmiş gibi de gösterilmez.
            Assert.Contains(Kalemler(d), k => k.Degerler.Single(x => x.Yil == 2026) is { Sayi: null, Metin: null });
            Assert.All(Kalemler(d), k => Assert.Null(k.Degerler.Single(x => x.Yil == 2026).Durum));
        }

        [Fact]
        public void Mockupa_ozel_cumle_yok()
        {
            var metin = string.Join('\n', Veri.Bolumler.SelectMany(b => b.Kartlar).Concat(Veri.GenelKartlar)
                .SelectMany(k => (k.Icerik?.Values ?? Enumerable.Empty<string>()).Append(k.Baslik).Concat(k.Kalemler?.Select(s => s.Ad + s.Madde) ?? [])));
            foreach (var yasak in new[] { "mockup", "gönderdiğin", "özdoğru", "görsel" })
                Assert.DoesNotContain(yasak, metin, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Yeniden_seed_eklemez_ve_elle_duzeltileni_ezmez()
        {
            var d = await Kur();
            var kalem = Kalemler(d).First();
            var kart = d.Bolumler.SelectMany(b => b.Kartlar).First(k => k.Tur == MusavirKartTuru.Tablo);
            await using (var db = Db())
            {
                await Servis(db).DegerKaydetAsync(kalem.Id, 2027, new("1.234,50", MusavirDurum.TeyitEt, null));
                await Servis(db).IcerikKaydetAsync(kart.Id, 2027, new("A | B\n1 | 2"));
            }
            await using (var db = Db()) Assert.Equal(0, await MusavirSeed.SeedAsync(db, Veri));
            await using (var db = Db())
            {
                var s = await Servis(db).HepsiAsync();
                Assert.Equal(1234.50m, Kalemler(s).Single(k => k.Id == kalem.Id).Degerler.Single(x => x.Yil == 2027).Sayi);
                Assert.Equal("A | B\n1 | 2", s.Bolumler.SelectMany(b => b.Kartlar).Single(k => k.Id == kart.Id).Icerikler.Single(i => i.Yil == 2027).Metin);
            }
        }

        [Fact]
        public async Task Duzeltme_eski_degeri_kullaniciyi_ve_zamani_saklar()
        {
            var kalem = Kalemler(await Kur()).Single(k => k.Ad == "Fatura düzenleme sınırı");
            await using var db = Db();
            var s = Servis(db);
            await s.DegerKaydetAsync(kalem.Id, 2027, new("16.000", MusavirDurum.TeyitEt, null));
            await s.DegerKaydetAsync(kalem.Id, 2027, new("16.000", MusavirDurum.TeyitEt, null)); // aynı kayıt geçmişe yazılmaz
            await s.DegerKaydetAsync(kalem.Id, 2027, new(" %50 ", MusavirDurum.Kesin, null));

            var g = await s.GecmisAsync(kalem.Id, null);
            Assert.Equal(new[] { ("16.000", "%50"), ("15.000", "16.000") }, g.Select(x => (x.Eski!, x.Yeni!)));
            Assert.Equal((MusavirDurum.Kesin, MusavirDurum.TeyitEt), (g[1].EskiDurum, g[1].YeniDurum));
            Assert.All(g, x => Assert.Equal(new SabitKullanici().UserName, x.Kullanici));
            Assert.All(g, x => Assert.Equal(new DateTime(2027, 1, 2, 12, 0, 0), x.ZamanUtc));
            // 2026 değeri etkilenmez.
            Assert.Equal(12000m, Kalemler(await s.HepsiAsync()).Single(k => k.Id == kalem.Id).Degerler.Single(x => x.Yil == 2026).Sayi);
        }

        [Theory]
        [InlineData("12.5")]
        [InlineData("1.23.456")]
        [InlineData("1,234")]
        public async Task Belirsiz_sayi_reddedilir(string deger)
        {
            var kalem = Kalemler(await Kur()).First();
            await using var db = Db();
            await Assert.ThrowsAsync<MusavirException>(() => Servis(db).DegerKaydetAsync(kalem.Id, 2027, new(deger, MusavirDurum.Kesin, null)));
            await Assert.ThrowsAsync<MusavirException>(() => Servis(db).DegerKaydetAsync(kalem.Id, 2027, new("", MusavirDurum.Kesin, null)));
            await Assert.ThrowsAsync<MusavirException>(() => Servis(db).DegerKaydetAsync(kalem.Id, 2040, new("1", MusavirDurum.Kesin, null)));
            Assert.Empty(db.MusavirGecmisi);
        }

        [Theory]
        [InlineData("37218933", 37218933)]
        [InlineData("37.218.933", 37218933)]
        [InlineData("1.011,1", 1011.1)]
        public void Sayi_cozulur(string girdi, double beklenen) => Assert.Equal(((decimal?)beklenen, null), MusavirService.Coz(girdi));

        [Theory]
        [InlineData("4.610 – 7.354")]
        [InlineData("Binde 20")]
        [InlineData("01.01.2028")]
        public void Metin_deger_metin_kalir(string girdi) => Assert.Equal((null, girdi), MusavirService.Coz(girdi));

        [Fact]
        public async Task Yeni_yil_kod_gerektirmeden_eklenir()
        {
            await Kur();
            await using var db = Db();
            var s = Servis(db);
            await Assert.ThrowsAsync<MusavirException>(() => s.YilEkleAsync(new(2030, null)));
            await s.YilEkleAsync(new(2028, 20m));
            var d = await s.HepsiAsync();
            Assert.Equal(new[] { 2026, 2027, 2028 }, d.Yillar.Select(y => y.Yil));
            Assert.All(Kalemler(d), k => Assert.Equal(MusavirDurum.Bekleniyor, k.Degerler.Single(x => x.Yil == 2028).Durum));
            await s.DegerKaydetAsync(Kalemler(d).First().Id, 2028, new("90.000", MusavirDurum.Kesin, null));
            Assert.Equal(0, await MusavirSeed.SeedAsync(db, Veri));
        }

        [Fact]
        public async Task Yabanci_belge_adresi_reddedilir_adres_degisince_eski_pdf_birakilir()
        {
            var d = await Kur();
            var b = d.Belgeler[0];
            await using var db = Db();
            var s = Servis(db);
            foreach (var adres in new[] { "https://ornek.com/a.pdf", "http://www.resmigazete.gov.tr/a.pdf", "https://www.resmigazete.gov.tr@ornek.com/a.pdf",
                         "https://www.resmigazete.gov.tr/a.htm", "javascript:alert(1)" })
                Assert.Equal("adres", (await Assert.ThrowsAsync<MusavirException>(
                    () => s.BelgeKaydetAsync(null, new("YENI", b.BolumId, 2027, "Yeni", null, null, adres)))).Field);

            Assert.Equal(7, (await s.DosyaBaglaAsync(b.Id, 7)).DosyaId);
            Assert.Equal(7, (await s.BelgeKaydetAsync(b.Id, new(b.Kod, b.BolumId, 2027, "Ad düzeltildi", null, null, b.Adres))).DosyaId);
            Assert.Null((await s.BelgeKaydetAsync(b.Id, new(b.Kod, b.BolumId, 2027, b.Ad, null, null, "https://www.resmigazete.gov.tr/baska.pdf"))).DosyaId);
        }

        // ── Yetki: gerçek controller, gerçek politikalar; yalnız kimlik başlıktan gelir ──

        [Fact]
        public async Task Girissiz_ve_ajan_duzeltemez_yonetici_isleri_izin_ister()
        {
            var kalem = Kalemler(await Kur()).First();
            var b = WebApplication.CreateBuilder();
            b.Logging.ClearProviders();
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Services.AddControllers().ConfigureApplicationPartManager(m =>
            {
                m.ApplicationParts.Clear();
                m.ApplicationParts.Add(new AssemblyPart(typeof(MusavirController).Assembly));
                m.FeatureProviders.Clear();
                m.FeatureProviders.Add(new YalnizMusavir());
            });
            b.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, BaslikKimligi>("Test", null);
            b.Services.AddAuthorization(AjanPolitikalari.Ekle);
            b.Services.AddScoped(_ => Db());
            b.Services.AddScoped(sp => Servis(sp.GetRequiredService<CatalogContext>()));
            await using var app = b.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            await app.StartAsync();

            async Task<HttpStatusCode> Iste(HttpMethod yontem, string yol, string? kim, object? govde = null)
            {
                using var c = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
                if (kim is not null) c.DefaultRequestHeaders.Add("Kim", kim);
                return (await c.SendAsync(new(yontem, "/api/catalog/musavir" + yol) { Content = govde is null ? null : JsonContent.Create(govde) })).StatusCode;
            }

            var duzelt = $"/kalem/{kalem.Id}/2027";
            object deger = new { deger = "99", durum = 2 }, yil = new { yil = 2028 }, dosya = new { dosyaId = 5 };
            Assert.Equal(HttpStatusCode.Unauthorized, await Iste(HttpMethod.Get, "", null));
            Assert.Equal(HttpStatusCode.Unauthorized, await Iste(HttpMethod.Put, duzelt, null, deger));
            Assert.Equal(HttpStatusCode.Forbidden, await Iste(HttpMethod.Put, duzelt, "ajan", deger));
            await using (var db = Db()) Assert.Empty(db.MusavirGecmisi);

            Assert.Equal(HttpStatusCode.OK, await Iste(HttpMethod.Get, "", "kullanici"));
            Assert.Equal(HttpStatusCode.OK, await Iste(HttpMethod.Put, duzelt, "kullanici", deger));
            Assert.Equal(HttpStatusCode.Forbidden, await Iste(HttpMethod.Post, "/yil", "kullanici", yil));
            Assert.Equal(HttpStatusCode.Forbidden, await Iste(HttpMethod.Put, "/belge/1/dosya", "kullanici", dosya));
            Assert.Equal(HttpStatusCode.OK, await Iste(HttpMethod.Post, "/yil", "yonetici", yil));
            Assert.Equal(HttpStatusCode.BadRequest, await Iste(HttpMethod.Post, "/yil", "yonetici", yil));
        }

        private sealed class YalnizMusavir : ControllerFeatureProvider
        {
            protected override bool IsController(System.Reflection.TypeInfo t) => t.AsType() == typeof(MusavirController);
        }

        private sealed class BaslikKimligi(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e)
            : AuthenticationHandler<AuthenticationSchemeOptions>(o, l, e)
        {
            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                var kim = Request.Headers["Kim"].ToString();
                if (kim == "") return Task.FromResult(AuthenticateResult.NoResult());
                var c = new List<Claim> { new(ClaimTypes.NameIdentifier, "1") };
                if (kim == "ajan") { c.Add(new(AjanKimligi.TipClaim, AjanKimligi.AjanTipi)); c.Add(new(AjanKimligi.AjanIdClaim, "7")); }
                if (kim == "yonetici") c.Add(new(AjanPolitikalari.IzinClaim, "AjanYonetimi.Edit"));
                return Task.FromResult(AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(c, "Test")), "Test")));
            }
        }
    }
}
