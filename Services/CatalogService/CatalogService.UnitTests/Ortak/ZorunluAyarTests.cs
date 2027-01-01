using Microsoft.Extensions.Configuration;
using ZorunluAyar = global::Ortak.ZorunluAyar;

namespace CatalogService.UnitTests.OrtakTests
{
    /// <summary>Sır eksikse servis açılmaz ve nedenini söyler; değeri hiçbir iletide geçmez. Değerler uydurma.</summary>
    public class ZorunluAyarTests
    {
        private const string Anahtar = "uydurma-imza-anahtari-0123456789abcdef", Sql = "Server=s;Initial Catalog=d;User ID=sa;Password=";

        private static string? Dene(string? anahtar, string? baglanti)
        {
            var c = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = anahtar, ["ConnectionStrings:DatabaseConnection"] = baglanti }).Build();
            return Record.Exception(() => ZorunluAyar.Denetle(c, "Deneme", imza: true, veritabani: true))?.Message;
        }

        [Theory]
        [InlineData(Sql + "Uydurma-1;Encrypt=False")]
        [InlineData("Server=yerel;Initial Catalog=d;Integrated Security=True;")]
        public void Tamsa_acilir(string baglanti) => Assert.Null(Dene(Anahtar, baglanti));

        [Theory]
        [InlineData(null, Sql + "x", "Jwt__SigningKey")]
        [InlineData("  ", Sql + "x", "Jwt__SigningKey")]
        [InlineData("kisa-uydurma", Sql + "x", "çok kısa")]
        [InlineData(Anahtar, "", "ConnectionStrings__DatabaseConnection")]
        [InlineData(Anahtar, Sql + ";Encrypt=False", "SA_PASSWORD")]
        [InlineData(Anahtar, Sql + "gizli\"parca;x", "okunamadı")]
        public void Eksikse_nedenini_yazar_degeri_yazmaz(string? anahtar, string baglanti, string neden)
        {
            var m = Dene(anahtar, baglanti);
            Assert.StartsWith("Deneme açılmıyor.", m);
            Assert.Contains(neden, m);
            foreach (var x in new[] { Anahtar, "kisa-uydurma", "gizli" }) Assert.DoesNotContain(x, m);
        }
    }
}
