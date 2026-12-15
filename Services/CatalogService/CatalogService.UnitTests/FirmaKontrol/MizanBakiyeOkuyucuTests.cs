using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Domain;
using CatalogService.Api.Features.FirmaKontrol.Dtos;

namespace CatalogService.UnitTests.FirmaKontrol
{
    public class MizanBakiyeOkuyucuTests
    {
        private static readonly List<FirmaKontrolMizanSatir> Satirlar =
        [
            new() { Kod = "360", Bakiye = -38531.48m },
            new() { Kod = "361", Bakiye = -90048.53m },
            new() { Kod = "335", Bakiye = 0m },
        ];

        private static readonly List<MizanHamDugumDto> Dugumler =
        [
            // Ağaçtaki kök farklı bir değer taşısa da ana hesap Satir'dan okunmalı.
            new() { Kod = "361", Bakiye = -1m },
            new() { Kod = "360", Bakiye = -38531.48m },
            new() { Kod = "360 01", Bakiye = -37423.80m },
            new() { Kod = "360 02", Bakiye = -1107.68m },
            new() { Kod = "770 01 001", Bakiye = 2748360.00m },
        ];

        [Theory]
        [InlineData("360.01")]
        [InlineData("360 01")]
        [InlineData("360-01")]
        [InlineData(" 360 . 01 ")]
        public void Uc_ayirici_bicimi_ayni_alt_kirilimi_okur(string kod)
        {
            Assert.Equal(-37423.80m, MizanBakiyeOkuyucu.Oku(Satirlar, Dugumler, kod));
        }

        [Theory]
        [InlineData("360.01", "360 01")]
        [InlineData("360-01", "360 01")]
        [InlineData("770.01.001", "770 01 001")]
        [InlineData("120 1 a08", "120 1 A08")]
        [InlineData("  ", "")]
        public void Normalize_ayiricilari_tek_bosluga_indirir(string girdi, string beklenen)
        {
            Assert.Equal(beklenen, MizanBakiyeOkuyucu.Normalize(girdi));
        }

        [Fact]
        public void Uc_haneli_kod_satirdan_okunur_agac_kokunden_degil()
        {
            Assert.Equal(-90048.53m, MizanBakiyeOkuyucu.Oku(Satirlar, Dugumler, "361"));
        }

        [Fact]
        public void Derin_alt_kirilim_agactan_okunur()
        {
            Assert.Equal(2748360.00m, MizanBakiyeOkuyucu.Oku(Satirlar, Dugumler, "770.01.001"));
        }

        [Fact]
        public void Sifir_bakiyeli_hesap_null_degil_sifir_doner()
        {
            Assert.Equal(0m, MizanBakiyeOkuyucu.Oku(Satirlar, Dugumler, "335"));
        }

        [Theory]
        [InlineData("602")]      // ana hesap yok
        [InlineData("360.03")]   // alt kırılım yok
        [InlineData("770.01")]   // ara seviye düğüm ağaçta yok
        [InlineData("")]
        public void Bulunamayan_kod_null_doner(string kod)
        {
            Assert.Null(MizanBakiyeOkuyucu.Oku(Satirlar, Dugumler, kod));
        }

        [Fact]
        public void Ayni_kod_iki_kez_gelirse_hata_verir()
        {
            var ikiDonem = new List<FirmaKontrolMizanSatir>
            {
                new() { Kod = "361", Donem = 0, Bakiye = -1m },
                new() { Kod = "361", Donem = 1, Bakiye = -2m },
            };
            Assert.Throws<InvalidOperationException>(() => MizanBakiyeOkuyucu.Olustur(ikiDonem, []));

            var ayniDugum = new List<MizanHamDugumDto>
            {
                new() { Kod = "360 01", Bakiye = -1m },
                new() { Kod = "360.01", Bakiye = -2m },
            };
            Assert.Throws<InvalidOperationException>(() => MizanBakiyeOkuyucu.Olustur([], ayniDugum));
        }
    }
}
