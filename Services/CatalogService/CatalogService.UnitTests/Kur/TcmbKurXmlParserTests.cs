using System.Globalization;
using CatalogService.Api.Features.Kur.Services;
using static CatalogService.UnitTests.Kur.KurTestOrtami;

namespace CatalogService.UnitTests.Kur
{
    public class TcmbKurXmlParserTests
    {
        /// <summary>
        /// TCMB today.xml yapısının kırpılmış kopyası (eleman/attribute adları ve boş eleman
        /// biçimi gerçek dosyadaki gibi; kur değerleri örnektir).
        /// </summary>
        private const string OrnekXml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <?xml-stylesheet type="text/xsl" href="isokur.xsl"?>
            <Tarih_Date Tarih="11.12.2026" Date="12/11/2026"  Bulten_No="2026/235" >
                <Currency CrossOrder="0" Kod="USD" CurrencyCode="USD">
                    <Unit>1</Unit>
                    <Isim>ABD DOLARI</Isim>
                    <CurrencyName>US DOLLAR</CurrencyName>
                    <ForexBuying>42.6512</ForexBuying>
                    <ForexSelling>42.7281</ForexSelling>
                    <BanknoteBuying>42.6213</BanknoteBuying>
                    <BanknoteSelling>42.7922</BanknoteSelling>
                    <CrossRateUSD/>
                    <CrossRateOther/>
                </Currency>
                <Currency CrossOrder="12" Kod="JPY" CurrencyCode="JPY">
                    <Unit>100</Unit>
                    <Isim>JAPON YENİ</Isim>
                    <CurrencyName>JAPENESE YEN</CurrencyName>
                    <ForexBuying>27.4103</ForexBuying>
                    <ForexSelling>27.5918</ForexSelling>
                    <BanknoteBuying>27.2870</BanknoteBuying>
                    <BanknoteSelling>27.7639</BanknoteSelling>
                    <CrossRateUSD>155.41</CrossRateUSD>
                    <CrossRateOther/>
                </Currency>
                <Currency CrossOrder="15" Kod="RON" CurrencyCode="RON">
                    <Unit>1</Unit>
                    <Isim>RUMEN LEYİ</Isim>
                    <CurrencyName>NEW LEU</CurrencyName>
                    <ForexBuying>9.7341</ForexBuying>
                    <ForexSelling>9.8610</ForexSelling>
                    <BanknoteBuying></BanknoteBuying>
                    <BanknoteSelling></BanknoteSelling>
                    <CrossRateUSD>4.3712</CrossRateUSD>
                    <CrossRateOther/>
                </Currency>
                <Currency CrossOrder="18" Kod="XDR" CurrencyCode="XDR">
                    <Unit>1</Unit>
                    <Isim>ÖZEL ÇEKME HAKKI (SDR)                            </Isim>
                    <CurrencyName>SPECIAL DRAWING RIGHT (SDR)                       </CurrencyName>
                    <ForexBuying>58.2345</ForexBuying>
                    <ForexSelling/>
                    <BanknoteBuying/>
                    <BanknoteSelling/>
                    <CrossRateUSD/>
                    <CrossRateOther>1.3654</CrossRateOther>
                </Currency>
            </Tarih_Date>
            """;

        [Fact]
        public void Tarih_ve_bulten_no_attributelardan_okunur()
        {
            var b = TcmbKurXmlParser.Parse(OrnekXml);

            Assert.Equal(G(2026, 12, 11), b.Tarih);
            Assert.Equal("2026/235", b.BultenNo);
        }

        [Fact]
        public void Doviz_ve_efektif_kurlar_okunur()
        {
            var usd = TcmbKurXmlParser.Parse(OrnekXml).Kurlar.Single(k => k.DovizKodu == "USD");

            Assert.Equal("ABD DOLARI", usd.DovizCinsi);
            Assert.Equal(1, usd.Birim);
            Assert.Equal(42.6512m, usd.DovizAlis);
            Assert.Equal(42.7281m, usd.DovizSatis);
            Assert.Equal(42.6213m, usd.EfektifAlis);
            Assert.Equal(42.7922m, usd.EfektifSatis);
        }

        [Fact]
        public void Birim_yuz_olan_doviz_birimiyle_okunur()
            => Assert.Equal(100, TcmbKurXmlParser.Parse(OrnekXml).Kurlar.Single(k => k.DovizKodu == "JPY").Birim);

        [Fact]
        public void Efektifi_olmayan_dovizde_efektif_null()
        {
            var ron = TcmbKurXmlParser.Parse(OrnekXml).Kurlar.Single(k => k.DovizKodu == "RON");

            Assert.Equal(9.7341m, ron.DovizAlis);
            Assert.Null(ron.EfektifAlis);
            Assert.Null(ron.EfektifSatis);
        }

        [Fact]
        public void Doviz_satisi_bos_olan_doviz_atlanir_ve_bildirilir()
        {
            var b = TcmbKurXmlParser.Parse(OrnekXml);

            Assert.DoesNotContain(b.Kurlar, k => k.DovizKodu == "XDR");
            Assert.Equal(new[] { "XDR" }, b.Atlananlar);
            Assert.Equal(3, b.Kurlar.Count);
        }

        [Fact]
        public void Turkce_kulturde_de_nokta_ondalik_okunur()
        {
            var onceki = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
                var usd = TcmbKurXmlParser.Parse(OrnekXml).Kurlar.Single(k => k.DovizKodu == "USD");
                Assert.Equal(42.6512m, usd.DovizAlis);
            }
            finally
            {
                CultureInfo.CurrentCulture = onceki;
            }
        }

        [Theory]
        [InlineData("<html><body>Bakım</body>")]
        [InlineData("<Tarih_Date Bulten_No=\"2026/1\"></Tarih_Date>")]
        [InlineData("<Tarih_Date Tarih=\"11.12.2026\"></Tarih_Date>")]
        public void Gecersiz_yanit_FormatException_firlatir(string xml)
            => Assert.Throws<FormatException>(() => TcmbKurXmlParser.Parse(xml));
    }
}
