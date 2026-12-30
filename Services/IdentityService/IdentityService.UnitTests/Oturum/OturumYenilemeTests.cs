using EventBus.Base.Abstraction;
using EventBus.Base.Events;
using IdentityService.Application.Models;
using IdentityService.Application.Models.Agent;
using IdentityService.Application.Services;
using IdentityService.Application.Services.Agent;
using IdentityService.Controllers;
using IdentityService.Domain.Entities;
using IdentityService.Persistence;
using IdentityService.UnitTests.Ajanlar;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using KimlikServisi = IdentityService.Application.Services.IdentityService;

namespace IdentityService.UnitTests.Oturum
{
    /// <summary>
    /// Yenileme token'ı yalnız sahibine ve yalnız bir kez çalışır. İstekler gerçek uçlara
    /// HTTP ile, istemcilerin gönderdiği gövdelerle atılıyor; veritabanı bellekte SQLite.
    /// </summary>
    public sealed class OturumYenilemeTests : IAsyncLifetime
    {
        private const string Parola = "Deneme.1234";
        private readonly SqliteConnection _baglanti = new("Data Source=:memory:");
        private readonly AraIslem _ara = new();
        private WebApplication _app = null!;
        private HttpClient _http = null!;

        public async Task InitializeAsync()
        {
            await _baglanti.OpenAsync();
            var b = WebApplication.CreateBuilder();
            b.Logging.ClearProviders();
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Configuration.AddConfiguration(AjanTestKurulumu.Ayarlar());
            b.Services.AddDbContext<IdentityDbContext>(o => o.UseSqlite(_baglanti).AddInterceptors(_ara));
            b.Services.AddIdentityCore<User>().AddRoles<IdentityRole<int>>()
                .AddEntityFrameworkStores<IdentityDbContext>().AddSignInManager<SignInManager<User>>();
            b.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
            b.Services.AddAuthorization(AjanYetkileri.Ekle);
            b.Services.AddScoped<IIdentityService, KimlikServisi>();
            b.Services.AddSingleton(TimeProvider.System);
            b.Services.AddScoped<IPasswordHasher<Ajan>, PasswordHasher<Ajan>>();
            b.Services.AddScoped<IAjanKimlikServisi, AjanKimlikServisi>();
            b.Services.AddSingleton<IEventBus, SessizEventBus>();
            b.Services.AddRateLimiter(AjanHizSiniri.Ekle);
            b.Services.AddControllers().AddApplicationPart(typeof(AuthController).Assembly);

            _app = b.Build();
            _app.UseRateLimiter();
            _app.UseAuthentication();
            _app.UseAuthorization();
            _app.MapControllers();

            using (var s = _app.Services.CreateScope())
            {
                var db = s.ServiceProvider.GetRequiredService<IdentityDbContext>();
                await db.Database.EnsureCreatedAsync();
                var firma = new Tenant { FirmaNo = "900", Ad = "Deneme" };
                db.Add(firma);
                await db.SaveChangesAsync();
                var kullanicilar = s.ServiceProvider.GetRequiredService<UserManager<User>>();
                foreach (var ad in new[] { "yetkili", "siradan" })
                {
                    var u = new User { UserName = ad, Email = ad + "@example.com", LegacyRole = "User" };
                    Assert.True((await kullanicilar.CreateAsync(u, Parola)).Succeeded);
                    db.Add(new UserTenant { UserId = u.Id, TenantId = firma.Id });
                }
                await db.SaveChangesAsync();
            }

            await _app.StartAsync();
            _http = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
        }

        public async Task DisposeAsync()
        {
            _http.Dispose();
            await _app.DisposeAsync();
            await _baglanti.DisposeAsync();
        }

        private async Task<LoginResponseModel> GirisAsync(string ad)
        {
            var r = await _http.PostAsJsonAsync("/api/auth/login", new { Username = ad, Password = Parola, RefreshToken = "" });
            r.EnsureSuccessStatusCode();
            return (await r.Content.ReadFromJsonAsync<LoginResponseModel>())!;
        }

        private Task<HttpResponseMessage> YenileAsync(string ad, string token)
            => _http.PostAsJsonAsync("/api/auth/refresh-token", new { UserName = ad, RefreshToken = token });

        private Task<HttpResponseMessage> FirmaSecAsync(string ad, string token)
            => _http.PostAsJsonAsync("/api/auth/select-tenant", new { UserName = ad, TenantNo = "900", RefreshToken = token });

        private async Task<T> DbAsync<T>(Func<IdentityDbContext, Task<T>> is_)
        {
            using var s = _app.Services.CreateScope();
            return await is_(s.ServiceProvider.GetRequiredService<IdentityDbContext>());
        }

        private Task<int> TokenSayisiAsync() => DbAsync(db => db.RefreshTokens.CountAsync());

        [Fact]
        public async Task Baskasinin_adiyla_yenilenemez()
        {
            var token = (await GirisAsync("siradan")).RefreshToken;

            var r = await YenileAsync("yetkili", token);

            Assert.False(r.IsSuccessStatusCode);
            Assert.Equal(1, await TokenSayisiAsync()); // kimseye yeni token yazılmadı
            Assert.True((await YenileAsync("siradan", token)).IsSuccessStatusCode); // sahibinin token'ı harcanmadı
        }

        [Fact]
        public async Task Sahibi_yeniler_ama_ayni_token_ikinci_kez_gecmez()
        {
            var eski = (await GirisAsync("siradan")).RefreshToken;

            var r = await YenileAsync("siradan", eski);
            r.EnsureSuccessStatusCode();
            var yeni = (await r.Content.ReadFromJsonAsync<LoginResponseModel>())!.RefreshToken;

            Assert.NotEqual(eski, yeni);
            Assert.False((await YenileAsync("siradan", eski)).IsSuccessStatusCode);
            Assert.False((await FirmaSecAsync("siradan", eski)).IsSuccessStatusCode);
            Assert.True((await FirmaSecAsync("siradan", yeni)).IsSuccessStatusCode);
        }

        [Fact]
        public async Task Ayni_anda_gelen_iki_istekten_yalniz_biri_gecer()
        {
            var token = (await GirisAsync("siradan")).RefreshToken;
            // İlk istek token'ı okuduktan sonra, "kullanıldı" yazmadan hemen önce ikincisi araya girer.
            HttpResponseMessage? ikinci = null;
            _ara.Bir = async () => ikinci = await YenileAsync("siradan", token);

            var ilk = await YenileAsync("siradan", token);

            Assert.True(ikinci!.IsSuccessStatusCode);
            Assert.False(ilk.IsSuccessStatusCode);
            Assert.Equal(2, await TokenSayisiAsync()); // giriş + tek yenileme
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Iptal_edilen_ya_da_suresi_dolan_token_gecmez(bool iptal)
        {
            var token = (await GirisAsync("siradan")).RefreshToken;
            await DbAsync(db => iptal
                ? db.RefreshTokens.ExecuteUpdateAsync(x => x.SetProperty(t => t.IsRevoked, true))
                : db.RefreshTokens.ExecuteUpdateAsync(x => x.SetProperty(t => t.ExpiresAtUtc, DateTime.UtcNow.AddSeconds(-1))));

            Assert.False((await YenileAsync("siradan", token)).IsSuccessStatusCode);
            Assert.False((await FirmaSecAsync("siradan", token)).IsSuccessStatusCode);
            Assert.NotEqual("", (await GirisAsync("siradan")).RefreshToken); // yeniden giriş açık
        }

        /// <summary>WebApp: giriş, firma seçimi, access token bitince aynı refresh token'la yeniden firma seçimi.</summary>
        [Fact]
        public async Task WebApp_akisi_calisir()
        {
            var giris = await GirisAsync("siradan");
            var secim = await FirmaSecAsync("siradan", giris.RefreshToken);
            secim.EnsureSuccessStatusCode();
            var oturum = (await secim.Content.ReadFromJsonAsync<LoginResponseModel>())!;
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(oturum.Token);
            Assert.Equal("900", jwt.Claims.Single(c => c.Type == "tn").Value);

            for (var i = 0; i < 2; i++) // RefreshTokenCorridor bunu her 401'de yapar
            {
                var r = await FirmaSecAsync("siradan", oturum.RefreshToken);
                r.EnsureSuccessStatusCode();
                Assert.NotEqual("", (await r.Content.ReadFromJsonAsync<LoginResponseModel>())!.Token);
            }
        }

        /// <summary>PkfRobot ve Beyanname İndirici refresh token kullanmaz; kullanıcı token'larının iptali onları etkilemez.</summary>
        [Theory]
        [InlineData(Ajan.OrkaTuru)]
        [InlineData(Ajan.BeyannameTuru)]
        public async Task Ajanlar_kullanici_tokenlari_iptal_edilse_de_token_alir(string tur)
        {
            await GirisAsync("siradan");
            string anahtar;
            using (var s = _app.Services.CreateScope())
                anahtar = (await s.ServiceProvider.GetRequiredService<IAjanKimlikServisi>()
                    .OlusturAsync(new YeniAjanIstegi { Ad = "Deneme", Tur = tur }, 1)).Anahtar;
            await DbAsync(db => db.RefreshTokens.ExecuteUpdateAsync(x => x.SetProperty(t => t.IsRevoked, true)));

            var r = await _http.PostAsJsonAsync("/api/auth/agent/token", new { AjanAnahtari = anahtar });

            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.NotEqual("", (await r.Content.ReadFromJsonAsync<AjanTokenYaniti>())!.Token);
        }

        /// <summary>Düzeltme şema değiştirmiyor: açılışta uygulanacak migration doğmamalı. Veritabanına bağlanmaz.</summary>
        [Fact]
        public void Migration_gerekmiyor()
        {
            using var db = new IdentityDbContext(new DbContextOptionsBuilder<IdentityDbContext>()
                .UseSqlServer("Server=yok;Database=yok").Options);
            Assert.False(db.Database.HasPendingModelChanges());
        }

        private sealed class AraIslem : SaveChangesInterceptor
        {
            public Func<Task>? Bir { get; set; }

            public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
                DbContextEventData e, InterceptionResult<int> r, CancellationToken ct = default)
            {
                var bir = Bir;
                Bir = null;
                if (bir is not null) await bir();
                return r;
            }
        }

        private sealed class SessizEventBus : IEventBus
        {
            public void Publish(IntegrationEvent @event) { }
            public void Subscribe<T, TH>() where T : IntegrationEvent where TH : IIntegrationEventHandler<T> { }
            public void UnSubscribe<T, TH>() where T : IntegrationEvent where TH : IIntegrationEventHandler<T> { }
        }
    }
}
