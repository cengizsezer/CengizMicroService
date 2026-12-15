using WebApp.Shared.Dto.Kur;

namespace WebApp.UnitTests.Anasayfa
{
    /// <summary>Kur Masası biçimleri: TCMB tablosu görünümü (Türkçe virgül, 4/5 hane, birim, tire).</summary>
    public class KurBicimTests
    {
        [Theory]
        [InlineData("42.6512", "42,6512")]
        [InlineData("42.65120", "42,6512")]     // DB decimal(18,5) sondaki sıfırla gelir → yine 4 hane
        [InlineData("1.23456", "1,23456")]      // 5. hane dolu → 5 hane
        [InlineData("27.5", "27,5000")]         // en az 4 hane
        [InlineData("1234.5678", "1.234,5678")] // binlik ayracı nokta
        [InlineData("0.00012", "0,00012")]
        public void Sayi_turkce_virgullu_ve_4_ya_da_5_hanelidir(string girdi, string beklenen)
            => Assert.Equal(beklenen, KurBicim.Sayi(decimal.Parse(girdi, System.Globalization.CultureInfo.InvariantCulture)));

        [Fact]
        public void Efektif_yoksa_tire()
            => Assert.Equal("—", KurBicim.Sayi(null));

        [Theory]
        [InlineData("USD", 1, "USD")]
        [InlineData("JPY", 100, "JPY (100)")]
        public void Birimi_birden_buyuk_dovizde_kodun_yanina_birim_yazilir(string kod, int birim, string beklenen)
            => Assert.Equal(beklenen, KurBicim.Kod(kod, birim));

        [Fact]
        public void Varsayilan_gorunum_USD_EUR_GBP_CHF_sirasiyla_gelir_tum_dovizler_TCMB_sirasini_korur()
        {
            var satirlar = new[] { "USD", "AUD", "DKK", "EUR", "GBP", "CHF", "JPY" }
                .Select(k => new KurSatiriDto { DovizKodu = k }).ToList();

            Assert.Equal(new[] { "USD", "EUR", "GBP", "CHF" },
                KurBicim.Gorunen(satirlar, hepsi: false).Select(s => s.DovizKodu));
            Assert.Equal(satirlar.Select(s => s.DovizKodu),
                KurBicim.Gorunen(satirlar, hepsi: true).Select(s => s.DovizKodu));
        }

        [Fact]
        public void Uzun_tarih_gun_adiyla()
            => Assert.Equal("11 Aralık 2026 Cuma", KurBicim.UzunTarih(new DateOnly(2026, 12, 11)));

        [Fact]
        public void Cekilme_bulten_gunuyse_yalniz_saat_degilse_tarihiyle_Istanbul_saatinde()
        {
            var ayniGun = new DateTimeOffset(2026, 12, 11, 15, 35, 0, TimeSpan.FromHours(3));
            var sonra = new DateTimeOffset(2026, 12, 13, 9, 10, 0, TimeSpan.FromHours(3));

            Assert.Equal("15:35", KurBicim.Cekilme(new DateOnly(2026, 12, 11), ayniGun));
            Assert.Equal("13.12.2026 09:10", KurBicim.Cekilme(new DateOnly(2026, 12, 11), sonra));
        }

        [Fact]
        public void Geriye_notu_hafta_sonu_tatil_ve_bugun_icin_ayri()
        {
            var bugun = new DateOnly(2026, 12, 14);

            Assert.Null(KurBicim.GeriyeNotu(new DateOnly(2026, 12, 11), new DateOnly(2026, 12, 11), bugun));
            Assert.Equal("13.12.2026 hafta sonu → 11.12.2026 bülteni",
                KurBicim.GeriyeNotu(new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 11), bugun));
            Assert.Equal("29.05.2026 tatil → 25.05.2026 bülteni",
                KurBicim.GeriyeNotu(new DateOnly(2026, 5, 29), new DateOnly(2026, 5, 25), bugun));
            Assert.Equal("14.12.2026 bugünün bülteni henüz yayımlanmadı → 11.12.2026 bülteni",
                KurBicim.GeriyeNotu(bugun, new DateOnly(2026, 12, 11), bugun));
        }

        [Theory]
        [InlineData(3, true)]
        [InlineData(6, true)]
        [InlineData(9, true)]
        [InlineData(12, false)]
        [InlineData(1, false)]
        public void Gecici_etiketi_Mart_Haziran_Eylulde(int ay, bool beklenen)
            => Assert.Equal(beklenen, KurBicim.GeciciDonemSonu(ay));

        [Fact]
        public void Istanbul_bugunu_UTC_artı_3()
        {
            Assert.Equal(new DateOnly(2026, 12, 14), KurBicim.IstanbulBugun(new DateTime(2026, 12, 13, 21, 30, 0, DateTimeKind.Utc)));
            Assert.Equal(new DateOnly(2026, 12, 13), KurBicim.IstanbulBugun(new DateTime(2026, 12, 13, 20, 59, 0, DateTimeKind.Utc)));
        }

        [Fact]
        public void Ay_sonu_segmenti_dogru_kuru_secer()
        {
            var s = new KurSatiriDto { DovizAlis = 1m, DovizSatis = 2m, EfektifAlis = null };

            Assert.Equal(1m, KurBicim.Deger(s, KurTuru.DovizAlis));
            Assert.Equal(2m, KurBicim.Deger(s, KurTuru.DovizSatis));
            Assert.Null(KurBicim.Deger(s, KurTuru.EfektifAlis));
        }
    }
}
