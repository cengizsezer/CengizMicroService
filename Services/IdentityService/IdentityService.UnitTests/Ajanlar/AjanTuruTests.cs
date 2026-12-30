using System.IdentityModel.Tokens.Jwt;
using IdentityService.Application.Models.Agent;
using IdentityService.Domain.Entities;

namespace IdentityService.UnitTests.Ajanlar
{
    public class AjanTuruTests
    {
        [Theory]
        [InlineData(null, "Orka", 8 * 60)]
        [InlineData("Orka", "Orka", 8 * 60)]
        [InlineData("Beyanname", "Beyanname", 10)]
        public async Task Tur_tokena_yazilir(string? istenen, string beklenen, int dakika)
        {
            using var db = AjanTestKurulumu.Db();
            var saat = new SahteSaat();
            var s = AjanTestKurulumu.Servis(db, saat);
            var y = await s.OlusturAsync(new YeniAjanIstegi { Ad = "Ofis", Tur = istenen }, 1);
            var t = (await s.TokenUretAsync(y.Anahtar))!;
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(t.Token);
            Assert.Equal(beklenen, jwt.Claims.Single(c => c.Type == "ajan_turu").Value);
            Assert.Equal(saat.GetUtcNow().UtcDateTime.AddMinutes(dakika), t.GecerlilikBitisiUtc);
            Assert.Equal(beklenen, (await s.ListeleAsync()).Single().Tur);
        }

        [Fact]
        public async Task Bilinmeyen_tur_reddedilir()
        {
            using var db = AjanTestKurulumu.Db();
            await Assert.ThrowsAsync<ArgumentException>(() => AjanTestKurulumu.Servis(db, new SahteSaat()).OlusturAsync(new YeniAjanIstegi { Ad = "x", Tur = "Admin" }, 1));
            Assert.Equal("Orka", new Ajan().Tur);
        }
    }
}
