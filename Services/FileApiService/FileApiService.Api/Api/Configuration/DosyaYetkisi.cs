using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace FileApiService.Api.Api.Configuration
{
    /// <summary>
    /// Dosya servisinin giriş ve kiracı kuralları. Gateway de token istiyor; servis portu gateway'i atlayarak
    /// erişilebildiği için denetim burada ayrıca yapılır.
    /// </summary>
    public static class DosyaYetkisi
    {
        /// <summary>Kullanıcı ya da ofis programı (ajan). Yalnız genel yüklemede kullanılır.</summary>
        public const string KullaniciVeyaAjan = "KullaniciVeyaAjan";

        /// <summary>
        /// İnsan + <c>perm=AjanYonetimi.Edit</c>; CatalogService'teki aynı adlı politikayla aynı kural. Program paketi
        /// yükleme ve Resmî Gazete belgesi ekleme bunu ister.
        /// </summary>
        public const string YonetimiDuzenle = "AjanYonetimiDuzenle";

        /// <summary>Token'daki kiracı no; adını IdentityService belirliyor.</summary>
        public const string KiraciClaim = "tn";
        public const string AjanIdClaim = "ajan_id";

        /// <summary>
        /// <c>/uploads</c> ile yüklenen genel dosyalar. Kayıtta sahibi yazmadığı için bunlarda kiracı denetimi
        /// yapılamıyor; yalnız giriş aranır.
        /// </summary>
        public const string GenelSahip = "GENERIC";

        /// <summary>Resmî Gazete belgeleri: giriş yapan herkes açar, genel silme ucu silemez.</summary>
        public const string ResmiGazeteSahibi = "RESMIGAZETE";

        public static IServiceCollection AddDosyaYetkisi(this IServiceCollection services, IConfiguration configuration)
        {
            var jwt = configuration.GetSection("Jwt");
            var anahtar = jwt["SigningKey"];
            if (string.IsNullOrWhiteSpace(anahtar))
                throw new InvalidOperationException("Jwt:SigningKey tanımlı değil; dosya servisi giriş denetimi olmadan açılmaz.");

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
            {
                o.RequireHttpsMetadata = false; // TLS nginx'te bitiyor
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt["Issuer"],
                    ValidateAudience = true,
                    ValidAudience = jwt["Audience"],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(anahtar)),
                    ValidateLifetime = true
                };
            });

            services.AddAuthorization(o =>
            {
                var insan = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .RequireAssertion(c => !c.User.HasClaim(x => x.Type == AjanIdClaim))
                    .Build();
                o.DefaultPolicy = insan;
                // Yetkisi yazılmamış yeni bir uç da kapalı doğar.
                o.FallbackPolicy = insan;
                // Beyanname programı PDF'lerini CatalogService'e yükler; buraya giremez.
                o.AddPolicy(YonetimiDuzenle, p => p.Combine(insan).RequireClaim("perm", "AjanYonetimi.Edit"));
                o.AddPolicy(KullaniciVeyaAjan, p => p.RequireAuthenticatedUser().RequireAssertion(c => !c.User.HasClaim("ajan_turu", "Beyanname")));
            });
            return services;
        }

        /// <summary>CORS önce: tarayıcının ön isteği (OPTIONS) token taşımaz, 401 almamalı.</summary>
        public static IApplicationBuilder UseDosyaYetkisi(this IApplicationBuilder app, string corsPolitikasi) =>
            app.UseCors(corsPolitikasi).UseAuthentication().UseAuthorization();

        public static bool KendiKiracisi(ClaimsPrincipal kullanici, string? companyId)
        {
            var kiraci = kullanici.FindFirst(KiraciClaim)?.Value?.Trim();
            return !string.IsNullOrEmpty(kiraci) && string.Equals(kiraci, companyId?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static bool KayitAcik(ClaimsPrincipal kullanici, string? companyId) =>
            companyId == GenelSahip || KendiKiracisi(kullanici, companyId);
    }
}
