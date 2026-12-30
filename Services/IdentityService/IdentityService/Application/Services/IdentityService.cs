using IdentityService.Application.Models;
using IdentityService.Application.Models.Register;
using IdentityService.Domain.Entities;
using IdentityService.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace IdentityService.Application.Services
{
    public class IdentityService : IIdentityService
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;
        private readonly IdentityDbContext _context;
        private readonly IConfiguration _configuration;

        public IdentityService(
            UserManager<User> userManager,
            SignInManager<User> signInManager,
            IdentityDbContext context,
            IConfiguration configuration)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _configuration = configuration;
        }

         //1) LOGIN: yalnızca kullanıcıyı doğrula + refresh üret + firma listesini dön
         //(Access token'ı tenant seçimiyle üreteceğiz.)
        public async Task<LoginResponseModel?> LoginAsync(LoginRequestModel model)
        {
            Console.WriteLine($"[ID] DB = {_context.Database.GetDbConnection().DataSource}/{_context.Database.GetDbConnection().Database}");

            var user = await _userManager.Users
                .Include(u => u.UserTenants).ThenInclude(ut => ut.Tenant)
                .FirstOrDefaultAsync(u => u.UserName == model.Username);

            if (user is null) return null;

            var check = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);
            if (!check.Succeeded) return null;

            // Refresh – cihaz/IP eklemek istersen parametre al.
            var refreshToken = new RefreshToken
            {
                UserId = user.Id,
                Token = GenerateRefreshToken(),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(14),
                DeviceId = "web",
                IpAddress = null
            };
            _context.RefreshTokens.Add(refreshToken);
            await _context.SaveChangesAsync();

            var firms = user.UserTenants
                .Select(ut => new FirmaDto
                {
                    Ad = ut.Tenant.Ad,
                    Vkn = ut.Tenant.Vkn ?? "",
                    FirmaNo = ut.Tenant.FirmaNo
                })
                .ToList();

            return new LoginResponseModel
            {
                Username = user.UserName!,
                Token = "", // tenant seçince üretilecek
                RefreshToken = refreshToken.Token,
                Role = "", // legacy alan (kullanılmıyor)
                Firmalar = firms
            };
        }

        // 2) Kullanıcının firma listesi



        public async Task<List<FirmaDto>> GetUserFirmsAsync(int userId)
        {
            return await _context.UserTenants
                .Where(x => x.UserId == userId)
                .Select(x => new FirmaDto
                {
                    Ad = x.Tenant.Ad,
                    Vkn = x.Tenant.Vkn ?? "",
                    FirmaNo = x.Tenant.FirmaNo
                })
                .ToListAsync();
        }

        // 3) REGISTER: basit hali
        public async Task<RegisterResult> RegisterAsync(RegisterRequestModel model)
        {
            // 🔍 1) UserName kontrolü
            var existingByUsername = await _userManager.FindByNameAsync(model.UserName);
            if (existingByUsername != null)
            {
                return new RegisterResult(
                    Success: false,
                    UserId: default,
                    Email: model.Email,
                    FullName: model.UserName,
                    ErrorMessage: "Bu kullanıcı adı zaten kullanılıyor."
                );
            }

            // 🔍 2) Email kontrolü
            var existingByEmail = await _userManager.FindByEmailAsync(model.Email);
            if (existingByEmail != null)
            {
                return new RegisterResult(
                    Success: false,
                    UserId: default,
                    Email: model.Email,
                    FullName: model.UserName,
                    ErrorMessage: "Bu e-posta adresiyle zaten kayıt olunmuş."
                );
            }

            // 🆕 3) User nesnesini oluştur
            var user = new User
            {
                UserName = model.UserName,
                Email = model.Email,
                LegacyRole = model.Role ?? "User"
            };

            // 🔐 4) Identity kullanarak kullanıcı oluştur
            var result = await _userManager.CreateAsync(user, model.Password);

            if (!result.Succeeded)
            {
                // Identity error’larını Türkçeye çevirme (opsiyon ama tavsiye ederim)
                var error = MapIdentityErrors(result.Errors);

                return new RegisterResult(
                    Success: false,
                    UserId: default,
                    Email: model.Email,
                    FullName: model.UserName,
                    ErrorMessage: error
                );
            }

            // 🎉 5) Başarılı dönüş
            return new RegisterResult(
                Success: true,
                UserId: user.Id,
                Email: user.Email!,
                FullName: user.UserName,
                ErrorMessage: null
            );
        }
        private string MapIdentityErrors(IEnumerable<IdentityError> errors)
        {
            var messages = new List<string>();

            foreach (var err in errors)
            {
                switch (err.Code)
                {
                    case "DuplicateUserName":
                        messages.Add("Bu kullanıcı adı zaten kullanılıyor.");
                        break;

                    case "DuplicateEmail":
                        messages.Add("Bu e-posta adresi zaten kayıtlı.");
                        break;

                    case "PasswordTooShort":
                        messages.Add("Şifre çok kısa. Minimum uzunluk şartını sağlamıyor.");
                        break;

                    case "PasswordRequiresNonAlphanumeric":
                        messages.Add("Şifre en az bir özel karakter içermelidir.");
                        break;

                    case "PasswordRequiresDigit":
                        messages.Add("Şifre en az bir rakam içermelidir.");
                        break;

                    case "PasswordRequiresLower":
                        messages.Add("Şifre en az bir küçük harf içermelidir.");
                        break;

                    case "PasswordRequiresUpper":
                        messages.Add("Şifre en az bir büyük harf içermelidir.");
                        break;

                    default:
                        messages.Add(err.Description); // fallback
                        break;
                }
            }

            return string.Join(" ", messages);
        }


        // 4) REFRESH: rotasyon + reuse koruması (minimum)
        public async Task<LoginResponseModel> RefreshTokenAsync(RefreshTokenRequestModel model)
        {
            var rt = await _context.RefreshTokens
                .FirstOrDefaultAsync(x =>
                    x.Token == model.RefreshToken &&
                    !x.IsRevoked &&
                    !x.IsUsed &&
                    x.ExpiresAtUtc > DateTime.UtcNow);

            if (rt is null) throw new UnauthorizedAccessException("Refresh token geçersiz veya süresi dolmuş.");

            var user = await _userManager.FindByNameAsync(model.UserName)
                       ?? throw new UnauthorizedAccessException();

            // Token yalnız sahibine çalışır; adı istek yazıyor, güvenilmez.
            if (user.Id != rt.UserId) throw new UnauthorizedAccessException("Kullanıcı / token eşleşmiyor.");

            // reuse engelle: aynı anda gelen ikinci istek burada düşer (IsUsed eşzamanlılık alanı)
            rt.IsUsed = true;
            try { await _context.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { throw new UnauthorizedAccessException("Refresh token zaten kullanılmış."); }

            // yeni refresh üret
            var newRt = new RefreshToken
            {
                UserId = user.Id,
                Token = GenerateRefreshToken(),
                ExpiresAtUtc = DateTime.UtcNow.AddDays(14),
                DeviceId = rt.DeviceId,
                IpAddress = rt.IpAddress
            };
            _context.RefreshTokens.Add(newRt);
            await _context.SaveChangesAsync();

            // Access token tenant seçimi ile verilecek; burada boş bırakıyoruz.
            return new LoginResponseModel
            {
                Username = user.UserName!,
                Token = "",
                RefreshToken = newRt.Token,
                Role = user.LegacyRole // legacy
            };
        }

        // 5) TENANT SEÇ: asıl access token'ı üret
        public async Task<LoginResponseModel> SelectTenantAsync(int userId, string tenantNo)
        {
            var user = await _userManager.Users
                .Include(u => u.UserTenants)
                    .ThenInclude(ut => ut.Tenant)
                .Include(u => u.UserTenants)
                    .ThenInclude(ut => ut.Roles)
                        .ThenInclude(utr => utr.Role)
                            .ThenInclude(r => r.Permissions)
                                .ThenInclude(rp => rp.Permission)
                .FirstOrDefaultAsync(u => u.Id == userId)
                ?? throw new UnauthorizedAccessException();

            var membership = user.UserTenants.FirstOrDefault(x => x.Tenant.FirmaNo == tenantNo);
            if (membership is null)
                throw new UnauthorizedAccessException("Bu firmaya erişiminiz yok.");

            var roles = membership.Roles.Select(r => r.Role.Name).Distinct().ToList();
            // Eğer henüz rol/izin tablosunu seed etmediysen aşağıdaki satır, legacy tekli role alanını da ekler
            if (!roles.Any() && !string.IsNullOrWhiteSpace(user.LegacyRole))
                roles.Add(user.LegacyRole);

            var perms = membership.Roles
                .SelectMany(r => r.Role.Permissions.Select(p => p.Permission.Key))
                .Distinct()
                .ToList();

            // Legacy tekli role için basit default izinler (opsiyonel)
            if (!perms.Any() && roles.Contains("MaliIsler"))
                perms.AddRange(new[] { "Expense.View", "Expense.Edit", "Beyanname.View" });
            if (!perms.Any() && roles.Contains("Ilkyardim"))
                perms.Add("Ilkyardim.View");

            var access = GenerateJwtToken(user, tenantNo, roles, perms);

            // En güncel geçerli refresh'i döndür (UI saklıyorsa gerek yok)
            var lastRefresh = await _context.RefreshTokens
                .Where(x => x.UserId == user.Id && !x.IsRevoked && !x.IsUsed && x.ExpiresAtUtc > DateTime.UtcNow)
                .OrderByDescending(x => x.Id)
                .Select(x => x.Token)
                .FirstOrDefaultAsync() ?? "";

            return new LoginResponseModel
            {
                Username = user.UserName!,
                Token = access,
                RefreshToken = lastRefresh,
                Role = user.LegacyRole, // legacy
                Firmalar = user.UserTenants.Select(ut => new FirmaDto
                {
                    Ad = ut.Tenant.Ad,
                    Vkn = ut.Tenant.Vkn ?? "",
                    FirmaNo = ut.Tenant.FirmaNo
                }).ToList()
            };
        }

        // ==== PRIVATE HELPERS ====

        // Yeni: tenant + role + permission claim'li token
        //private string GenerateJwtToken(User user, string tenantNo, IEnumerable<string> roles, IEnumerable<string> permissions)
        //{
            
        //    var claims = new List<Claim>
        //    {
        //        new(ClaimTypes.NameIdentifier, user.Id.ToString()),
        //        new(ClaimTypes.Name, user.UserName!),
        //        new("tn", tenantNo)
        //    };

        //    foreach (var r in roles) claims.Add(new Claim(ClaimTypes.Role, r));
        //    foreach (var p in permissions) claims.Add(new Claim("perm", p));

        //    //var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
        //    var signingKey = _configuration["Jwt:SigningKey"]
        //         ?? _configuration["Jwt:Key"]; // (opsiyonel fallback)
        //    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey!));
        //    var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        //    var token = new JwtSecurityToken(
        //        issuer: _configuration["Jwt:Issuer"],
        //        audience: _configuration["Jwt:Audience"],
        //        claims: claims,
        //        expires: DateTime.UtcNow.AddMinutes(20), // kısa ömürlü access
        //        signingCredentials: creds
        //    );

        //    return new JwtSecurityTokenHandler().WriteToken(token);
        //}

        private string GenerateJwtToken(
    User user,
    string tenantNo,
    IEnumerable<string> roles,
    IEnumerable<string> permissions)
        {
            var claims = new List<Claim>
    {
        // Standart kimlik claim'leri
        new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
        new(JwtRegisteredClaimNames.UniqueName, user.UserName ?? string.Empty),
        new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),

        // .NET’in beklediği kimlik claim’leri
        new(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new(ClaimTypes.Name, user.UserName ?? string.Empty),

        // Multi-tenant işaretin
        new("tn", tenantNo)
    };

            // 🔑 Roller: Hem ClaimTypes.Role hem de "role"
            foreach (var r in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, r)); // [Authorize(Roles="…")]
                claims.Add(new Claim("role", r));          // Ocelot RouteClaimsRequirement "role"
            }

            // İzinler
            foreach (var p in permissions)
                claims.Add(new Claim("perm", p));

            // İmza anahtarı
            var signingKey = _configuration["Jwt:SigningKey"] ?? _configuration["Jwt:Key"];
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey!));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                notBefore: DateTime.UtcNow,
                expires: DateTime.UtcNow.AddMinutes(20),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
        private static string GenerateRefreshToken()
            => Convert.ToBase64String(Guid.NewGuid().ToByteArray());
    }
}
