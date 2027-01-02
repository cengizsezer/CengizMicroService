using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CatalogService.Api.Features.Ajanlar;
using CatalogService.Api.Features.BeyannameIndirme;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using CatalogService.UnitTests.Ajanlar;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CatalogService.UnitTests.BeyannameIndirme
{
    public class IndirmeServisiTests
    {
        private const string Vkn1 = "9990000005", Vkn2 = "9990000013";   // uydurma, kontrol hanesi geçerli
        private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4 uydurma");
        private static readonly DateOnly Bas = new(2026, 12, 1), Bit = new(2026, 12, 29);

        private sealed class Ortam
        {
            public readonly SahteSaat Saat = new(new DateTimeOffset(2026, 12, 29, 9, 0, 0, TimeSpan.Zero));
            public readonly string Ad = $"indirme-{Guid.NewGuid():N}";
            public readonly BeyannameAjanDurumu Ajan;
            public readonly BeyannameFirmaErisimi Erisim = new(new ConfigurationBuilder().Build());
            public Ortam()
            {
                Ajan = new(Saat);
                using var db = Db();
                db.Firmalar.AddRange(
                    new Firma { Id = 1, KisaAd = "Bir", Unvan = "Bir A.Ş.", VergiKimlikNo = Vkn1 },
                    new Firma { Id = 2, KisaAd = "İki", Unvan = "İki A.Ş.", VergiKimlikNo = Vkn2 },
                    new Firma { Id = 3, KisaAd = "Vknsiz", Unvan = "Vknsiz", VergiKimlikNo = "" },
                    new Firma { Id = 4, KisaAd = "Pasif", Unvan = "Pasif", VergiKimlikNo = "9990000021", Aktif = false });
                db.SaveChanges();
            }
            public CatalogContext Db() => new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(Ad).Options, new FixedTenantAccessor("500"));
            // Her çağrı ayrı istek gibi: yeni context.
            public IndirmeServisi S() { var db = Db(); return new(db, Erisim, Ajan, Saat, new(db, Erisim, Saat), NullLogger<IndirmeServisi>.Instance); }
            public Task<YoklamaYaniti> Yokla(string ajan = "9", Guid? calisan = null) => S().YoklaAsync(ajan, new("OFIS", "1.0", calisan, null), default);
            public async Task<Guid> Baslat(params int[] firmalar) => await S().BaslatAsync(Kisi(), new(Bas, Bit, firmalar.ToList()), default);
            public Task<bool> Belge(Guid is_, int firma, string anahtar, bool tahakkuk = false, byte[]? pdf = null, string ajan = "9", string tur = "KDV1", string donem = "2026-11") =>
                S().BelgeEkleAsync(ajan, is_, firma, new(anahtar, tur, donem, tahakkuk, new DateTime(2026, 12, 25, 10, 11, 12), null), pdf ?? Pdf, default);
        }

        private static ClaimsPrincipal Kisi(string tn = "500", string ad = "Ayşe Deneme", params Claim[] ek) =>
            new(new ClaimsIdentity(new Claim[] { new("sub", "42"), new("name", ad), new("tn", tn) }.Concat(ek), "Test"));

        [Fact]
        public async Task Bastan_sona_kim_baslatti_ve_kim_indirdi_kayitli()
        {
            var o = new Ortam();
            Assert.False((await o.S().EkranAsync(Kisi(), Bas, Bit, default)).ProgramBagli);
            var id = await o.Baslat(1, 2);

            var paket = (await o.Yokla()).Is!;
            Assert.Equal((id, Bas, Bit), (paket.IsId, paket.Baslangic, paket.Bitis));
            Assert.Equal(new[] { Vkn1, Vkn2 }, paket.Firmalar.Select(f => f.Vkn).Order());
            Assert.True(await o.Belge(id, 1, "a"));
            Assert.True(await o.Belge(id, 1, "b", tahakkuk: true));
            Assert.False(await o.Belge(id, 1, "a"));   // yeniden yükleme zararsız
            await o.S().FirmaBildirAsync("9", id, 1, new(IndirmeFirmaDurumu.Tamam, null, 2, 0, 0), default);
            await o.S().FirmaBildirAsync("9", id, 2, new(IndirmeFirmaDurumu.Bulunamadi, "Kayıt bulunamadı", 0, 0, 0), default);
            await o.S().BitirAsync("9", id, new(true, null), default);

            var e = await o.S().EkranAsync(Kisi(), Bas, Bit, default);
            Assert.True(e.ProgramBagli);
            Assert.Equal((IndirmeDurumu.Tamamlandi, "Ayşe Deneme"), (e.Is!.Durum, e.Is.BaslatanAd));
            Assert.Equal(2, e.Belgeler.Count);
            Assert.Equal(new[] { true, true, false }, e.Firmalar.OrderBy(f => f.Id).Select(f => f.VknVar));
            Assert.DoesNotContain(Vkn1, JsonSerializer.Serialize(e));

            var (ad, pdf) = await o.S().BelgeAsync(Kisi(ad: "Mehmet Deneme"), e.Belgeler[0].Id, default);
            Assert.Equal("Bir 2026-11 KDV1 beyanname.pdf", ad);
            Assert.Equal(Pdf, pdf);
            using var zip = new ZipArchive(new MemoryStream(await o.S().ZipAsync(Kisi(), e.Belgeler.Select(b => b.Id).ToList(), default)));
            Assert.Equal(new[] { "Bir/2026-11/KDV1 beyanname.pdf", "Bir/2026-11/KDV1 tahakkuk.pdf" }, zip.Entries.Select(x => x.FullName).Order());
            using var db = o.Db();
            Assert.Equal(new[] { ("Ayşe Deneme", true), ("Ayşe Deneme", true), ("Mehmet Deneme", false) }, db.BelgeErisimleri.AsEnumerable().Select(x => (x.KullaniciAd, x.Toplu)).Order());
        }

        [Theory]
        [InlineData("1.1.1", true)]
        [InlineData("1.2.0", true)]
        [InlineData("1.1.0", false)]   // eski program 11 haneli numarada bütün işi reddeder
        [InlineData(null, false)]
        public async Task Sahis_firmasi_TC_ile_yalniz_yeni_programa_gider(string? surum, bool gider)
        {
            var o = new Ortam();
            using (var db = o.Db())
            {
                db.Firmalar.Add(new Firma { Id = 5, KisaAd = "Şahıs", Unvan = "Örnek Şahıs", VergiKimlikNo = "10000000146" });
                db.Firmalar.Add(new Firma { Id = 6, KisaAd = "Bozuk", Unvan = "Bozuk", VergiKimlikNo = "10000000147" });
                await db.SaveChangesAsync();
            }
            await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Baslat(6));
            await o.Baslat(1, 5);
            var paket = (await o.S().YoklaAsync("9", new("OFIS", surum, null, null), default)).Is!;
            Assert.Equal(gider ? new[] { Vkn1, "10000000146" } : new[] { Vkn1 }, paket.Firmalar.Select(f => f.Vkn));
            var is_ = (await o.S().EkranAsync(Kisi(), Bas, Bit, default)).Is!;
            Assert.Equal(gider, is_.Firmalar.Single(f => f.FirmaId == 5).Durum == IndirmeFirmaDurumu.Bekliyor);
        }

        [Fact]
        public async Task Zipte_duzeltme_ayri_ad_alir()
        {
            var o = new Ortam();
            var id = await o.Baslat(1);
            await o.Yokla();
            await o.Belge(id, 1, "a"); await o.Belge(id, 1, "b"); await o.Belge(id, 1, "c");
            var idler = (await o.S().EkranAsync(Kisi(), Bas, Bit, default)).Belgeler.Select(b => b.Id).ToList();
            using var zip = new ZipArchive(new MemoryStream(await o.S().ZipAsync(Kisi(), idler, default)));
            Assert.Equal(3, zip.Entries.Select(x => x.FullName).Distinct().Count());
        }

        [Fact]
        public async Task Zipte_her_sgk_fisi_numarasiyla_durur()
        {
            var o = new Ortam();
            var id = await o.Baslat(1);
            await o.Yokla();
            for (var i = 1; i <= 3; i++)
                Assert.True(await o.S().BelgeEkleAsync("9", id, 1, new($"SGK|2026-11|Merkez|20261215102400|S{i}-3", "SGK", "2026-11", true, new(2026, 12, 15, 10, 24, 0), null), Pdf, default));
            var idler = (await o.S().EkranAsync(Kisi(), Bas, Bit, default)).Belgeler.Select(b => b.Id).ToList();
            using var zip = new ZipArchive(new MemoryStream(await o.S().ZipAsync(Kisi(), idler, default)));
            Assert.Equal(new[] { "Bir/2026-11/SGK tahakkuk 1.pdf", "Bir/2026-11/SGK tahakkuk 2.pdf", "Bir/2026-11/SGK tahakkuk 3.pdf" }, zip.Entries.Select(x => x.FullName));
        }

        [Fact]
        public async Task Baska_kiracinin_kullanicisi_firma_ve_belge_goremez()
        {
            var o = new Ortam();
            var id = await o.Baslat(1);
            await o.Yokla();
            await o.Belge(id, 1, "a");
            var belge = (await o.S().EkranAsync(Kisi(), Bas, Bit, default)).Belgeler[0].Id;

            var yabanci = Kisi("201");
            var e = await o.S().EkranAsync(yabanci, Bas, Bit, default);
            Assert.False(e.Yetkili);
            Assert.Empty(e.Firmalar); Assert.Empty(e.Belgeler); Assert.Null(e.Is);
            Assert.Equal(404, (await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.S().BelgeAsync(yabanci, belge, default))).Kod);
            Assert.Equal(404, (await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.S().ZipAsync(yabanci, new() { belge }, default))).Kod);
            Assert.Equal(403, (await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.S().BaslatAsync(yabanci, new(Bas, Bit, new() { 1 }), default))).Kod);
            Assert.Equal(403, (await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.S().IptalAsync(yabanci, id, default))).Kod);
            Assert.True(o.Erisim.Gorebilir(Kisi("201", "x", new Claim(ClaimTypes.Role, "pkf"))));
            Assert.False(o.Erisim.Gorebilir(Kisi("500", "x", new Claim("ajan_id", "1"))));
        }

        [Fact]
        public async Task Gecersiz_istek_reddedilir()
        {
            var o = new Ortam();
            async Task Red(DateOnly b, DateOnly s, params int[] f) => await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.S().BaslatAsync(Kisi(), new(b, s, f.ToList()), default));
            await Red(Bas, Bit);
            await Red(Bas, Bit, 3);
            await Red(Bas, Bit, 1, 4);
            await Red(Bas, Bit, 99);
            await Red(Bit, Bas, 1);
            await Red(Bas, Bit.AddDays(1), 1);
            await Red(new(2026, 1, 1), Bit, 1);
            for (var i = 0; i < IndirmeServisi.EnFazlaSirada; i++) await o.Baslat(1);
            await Red(Bas, Bit, 1);
        }

        [Fact]
        public async Task Isler_sirayla_verilir_iptal_programi_durdurur()
        {
            var o = new Ortam();
            var bir = await o.Baslat(1);
            o.Saat.Ilerle(TimeSpan.FromSeconds(1));
            var iki = await o.Baslat(2);
            Assert.Equal(bir, (await o.Yokla()).Is!.IsId);
            Assert.False((await o.Yokla(calisan: bir)).Birak);
            await o.S().IptalAsync(Kisi(), bir, default);
            Assert.True((await o.Yokla(calisan: bir)).Birak);
            Assert.Equal(409, (await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Belge(bir, 1, "a"))).Kod);
            await o.S().BitirAsync("9", bir, new(true, null), default);
            using var db = o.Db();
            var x = db.IndirmeIsleri.Single(i => i.Id == bir);
            Assert.Equal((IndirmeDurumu.IptalEdildi, "Ayşe Deneme"), (x.Durum, x.IptalEdenAd));
            Assert.Equal(iki, (await o.Yokla()).Is!.IsId);
        }

        [Fact]
        public async Task Kopan_is_siraya_doner_uc_denemeden_sonra_birakilir()
        {
            var o = new Ortam();
            var id = await o.Baslat(1);
            for (var i = 0; i < IndirmeServisi.EnFazlaDeneme; i++)
            {
                Assert.Equal(id, (await o.Yokla()).Is!.IsId);
                o.Saat.Ilerle(IndirmeServisi.KopmaSuresi + TimeSpan.FromSeconds(1));
            }
            Assert.Null((await o.Yokla()).Is);
            Assert.Equal(IndirmeDurumu.Basarisiz, (await o.S().EkranAsync(Kisi(), Bas, Bit, default)).Is!.Durum);
        }

        [Fact]
        public async Task Yeniden_baslayan_program_ayni_isi_geri_alir_baska_program_alamaz()
        {
            var o = new Ortam();
            var id = await o.Baslat(1);
            await o.Yokla();
            Assert.Null((await o.Yokla("8")).Is);
            Assert.Equal(404, (await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Belge(id, 1, "a", ajan: "8"))).Kod);
            Assert.Equal(id, (await o.Yokla()).Is!.IsId);
        }

        [Fact]
        public async Task Gecersiz_belge_reddedilir()
        {
            var o = new Ortam();
            var id = await o.Baslat(1);
            await o.Yokla();
            await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Belge(id, 1, "a", pdf: Encoding.ASCII.GetBytes("<html>")));
            await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Belge(id, 1, "a", tur: "../x"));
            await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Belge(id, 1, "a", donem: "2026-13"));
            await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Belge(id, 2, "a"));   // işte olmayan firma
        }

        [Fact]
        public async Task Program_susunca_bagli_gorunmez()
        {
            var o = new Ortam();
            await o.Yokla();
            Assert.Equal("OFIS", o.Ajan.BagliMakine());
            o.Saat.Ilerle(BeyannameAjanDurumu.Esik + TimeSpan.FromSeconds(1));
            Assert.Null(o.Ajan.BagliMakine());
        }

        // ── Gerçek HTTP hattı: politikalar ve program sınırı ──

        private sealed class BaslikGirisi : AuthenticationHandler<AuthenticationSchemeOptions>
        {
            public BaslikGirisi(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, System.Text.Encodings.Web.UrlEncoder e) : base(o, l, e) { }
            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                Claim[]? c = Request.Headers.Authorization.ToString() switch
                {
                    "insan" => new Claim[] { new("sub", "42"), new("name", "Ayşe"), new("tn", "500") },
                    "orka" => new Claim[] { new("ajan_id", "7") },
                    "beyan" => new Claim[] { new("ajan_id", "9"), new("ajan_turu", "Beyanname") },
                    _ => null
                };
                return Task.FromResult(c is null ? AuthenticateResult.NoResult() : AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(c, "t")), Scheme.Name)));
            }
        }

        private sealed class YalnizBuDilim : ControllerFeatureProvider
        {
            protected override bool IsController(System.Reflection.TypeInfo t) => t.Namespace == typeof(BeyannameIndirmeController).Namespace && base.IsController(t);
        }

        [Fact]
        public async Task Http_kapilari()
        {
            var o = new Ortam();
            var b = WebApplication.CreateBuilder();
            b.Logging.ClearProviders();
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Services.AddAuthentication("t").AddScheme<AuthenticationSchemeOptions, BaslikGirisi>("t", _ => { });
            b.Services.AddAuthorization(AjanPolitikalari.Ekle);
            b.Services.AddScoped(_ => o.S());
            b.Services.AddScoped(_ => new TakipBaglayici(o.Db(), o.Erisim, o.Saat));
            b.Services.AddControllers().ConfigureApplicationPartManager(m =>
            {
                m.FeatureProviders.Clear();
                m.ApplicationParts.Clear();
                m.ApplicationParts.Add(new AssemblyPart(typeof(BeyannameIndirmeController).Assembly));
                m.FeatureProviders.Add(new YalnizBuDilim());
            });
            await using var app = b.Build();
            app.UseAuthentication().UseAuthorization();
            app.UseBeyannameAjanSiniri();
            app.MapControllers();
            app.MapGet("/yetkisiz-eski-uc", () => "ok");
            await app.StartAsync();
            using var http = new HttpClient { BaseAddress = new(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) };
            const string Kok = "/api/catalog/beyanname-indirme";
            async Task<HttpResponseMessage> Git(string? kim, HttpMethod m, string yol, HttpContent? govde = null)
            {
                var r = new HttpRequestMessage(m, yol) { Content = govde };
                if (kim is not null) r.Headers.TryAddWithoutValidation("Authorization", kim);
                return await http.SendAsync(r);
            }
            var ekran = $"{Kok}?baslangic=2026-12-01&bitis=2026-12-29";
            JsonContent Yoklama() => JsonContent.Create(new { makine = "OFIS", surum = "1" });

            Assert.Equal(HttpStatusCode.Unauthorized, (await Git(null, HttpMethod.Get, ekran)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Git("insan", HttpMethod.Get, ekran)).StatusCode);
            foreach (var ajan in new[] { "orka", "beyan" }) Assert.Equal(HttpStatusCode.Forbidden, (await Git(ajan, HttpMethod.Get, ekran)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Git(null, HttpMethod.Get, Kok + "/takip")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Git("insan", HttpMethod.Get, Kok + "/takip")).StatusCode);
            foreach (var ajan in new[] { "orka", "beyan" }) Assert.Equal(HttpStatusCode.Forbidden, (await Git(ajan, HttpMethod.Post, Kok + "/takip", JsonContent.Create(new { belgeIdler = Array.Empty<Guid>() }))).StatusCode);
            foreach (var kim in new[] { "insan", "orka" }) Assert.Equal(HttpStatusCode.Forbidden, (await Git(kim, HttpMethod.Post, Kok + "/ajan/yokla", Yoklama())).StatusCode);
            // [Authorize] taşımayan eski uçlar: beyanname programına kapalı, ORKA ajanı için davranış değişmedi.
            Assert.Equal(HttpStatusCode.Forbidden, (await Git("beyan", HttpMethod.Get, "/yetkisiz-eski-uc")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Git("orka", HttpMethod.Get, "/yetkisiz-eski-uc")).StatusCode);

            var is_ = await Git("insan", HttpMethod.Post, Kok + "/is", JsonContent.Create(new { baslangic = "2026-12-01", bitis = "2026-12-29", firmaIdler = new[] { 1 } }));
            Assert.Equal(HttpStatusCode.OK, is_.StatusCode);
            var y = await (await Git("beyan", HttpMethod.Post, Kok + "/ajan/yokla", Yoklama())).Content.ReadFromJsonAsync<YoklamaYaniti>();
            var govde = new ByteArrayContent(Pdf) { Headers = { ContentType = new MediaTypeHeaderValue("application/pdf") } };
            var yukle = await Git("beyan", HttpMethod.Post, $"{Kok}/ajan/is/{y!.Is!.IsId}/firma/1/belge?anahtar=a&tur=KDV1&donem=2026-11&tahakkuk=false&yuklemeZamani=2026-12-25T10:11:12", govde);
            Assert.Equal(HttpStatusCode.OK, yukle.StatusCode);
            using var db = o.Db();
            var belge = db.IndirilenBelgeler.Single();
            Assert.Equal(new DateTime(2026, 12, 25, 10, 11, 12), belge.YuklemeZamani);
            var indir = await Git("insan", HttpMethod.Get, $"{Kok}/belge/{belge.Id}");
            Assert.Equal(Pdf, await indir.Content.ReadAsByteArrayAsync());
            foreach (var kim in new[] { "orka", "beyan" }) Assert.Equal(HttpStatusCode.Forbidden, (await Git(kim, HttpMethod.Get, $"{Kok}/belge/{belge.Id}")).StatusCode);
        }

        [Fact]
        public async Task Politikalar_ajan_turlerini_ayirir()
        {
            var s = new ServiceCollection();
            s.AddLogging();
            s.AddAuthorization(AjanPolitikalari.Ekle);
            var y = s.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
            ClaimsPrincipal A(string? tur) => new(new ClaimsIdentity(tur is null ? new Claim[] { new("ajan_id", "1") } : new Claim[] { new("ajan_id", "1"), new("ajan_turu", tur) }, "t"));
            async Task<(bool, bool)> Bak(string? tur) => ((await y.AuthorizeAsync(A(tur), null, AjanPolitikalari.YalnizAjan)).Succeeded, (await y.AuthorizeAsync(A(tur), null, AjanPolitikalari.YalnizBeyannameAjani)).Succeeded);
            Assert.Equal((true, false), await Bak(null));     // sürümü eski ORKA token'ı
            Assert.Equal((true, false), await Bak("Orka"));
            Assert.Equal((false, true), await Bak("Beyanname"));
        }
    }
}
