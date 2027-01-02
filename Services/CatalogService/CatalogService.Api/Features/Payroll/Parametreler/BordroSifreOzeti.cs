using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CatalogService.Api.Features.Payroll.Parametreler
{
    /// <summary>
    /// <c>v1-{tekrar}-{tuz hex}-{özet hex}</c> (PBKDF2-SHA256). Yalnız harf, rakam ve '-': Jenkins'in .env
    /// denetiminden geçer, docker-compose'ta '$' kaçışı gerekmez. Özeti <c>araclar/bordro-sifre-ozeti.ps1</c> üretir.
    /// </summary>
    public static class BordroSifreOzeti
    {
        public const int Tekrar = 600_000;
        private const int EnAzTekrar = 100_000;
        private const int EnCokTekrar = 5_000_000;

        public static string Uret(string sifre, byte[]? tuz = null, int tekrar = Tekrar)
        {
            tuz ??= RandomNumberGenerator.GetBytes(16);
            return $"v1-{tekrar}-{Convert.ToHexString(tuz)}-{Convert.ToHexString(Hesapla(sifre, tuz, tekrar, 32))}".ToLowerInvariant();
        }

        public static bool Gecerli(string? ozet) => Coz(ozet) is not null;

        public static bool Dogrula(string sifre, string? ozet) =>
            Coz(ozet) is { } o && CryptographicOperations.FixedTimeEquals(Hesapla(sifre, o.Tuz, o.Tekrar, o.Ozet.Length), o.Ozet);

        private static byte[] Hesapla(string sifre, byte[] tuz, int tekrar, int boy) =>
            Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(sifre), tuz, tekrar, HashAlgorithmName.SHA256, boy);

        private static (int Tekrar, byte[] Tuz, byte[] Ozet)? Coz(string? metin)
        {
            var p = metin?.Trim().Split('-');
            if (p is not { Length: 4 } || p[0] != "v1") return null;
            if (!int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out var tekrar)
                || tekrar is < EnAzTekrar or > EnCokTekrar) return null;
            try
            {
                var tuz = Convert.FromHexString(p[2]);
                var ozet = Convert.FromHexString(p[3]);
                return tuz.Length >= 16 && ozet.Length == 32 ? (tekrar, tuz, ozet) : null;
            }
            catch (FormatException) { return null; }
        }
    }
}
