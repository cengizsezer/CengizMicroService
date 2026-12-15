using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using ClosedXML.Excel;

namespace CatalogService.UnitTests.FirmaKontrol
{
    public class BordroIcmalExcelParserTests
    {
        private static readonly string OrnekDosya = Path.Combine(
            AppContext.BaseDirectory, "TestData", "BordroMutabakat", "ornek-bordro-icmali-2026.xlsx");

        private static BordroIcmalParseSonucu OrnekParse()
        {
            using var fs = File.OpenRead(OrnekDosya);
            return BordroIcmalExcelParser.Parse(fs);
        }

        // ---------------- Örnek dosya ----------------

        [Fact]
        public void Ornek_dosya_12_ay_hatasiz_uyarisiz_toplam_satiri_atlanir()
        {
            var s = OrnekParse();

            Assert.Empty(s.Hatalar);
            Assert.Empty(s.Uyarilar);
            Assert.Equal(Enumerable.Range(1, 12), s.Aylar.Select(a => a.Ay));
        }

        [Fact]
        public void Ornek_dosya_ocak_ve_aralik_degerleri()
        {
            var s = OrnekParse();

            Assert.Equal(
                new BordroIcmalAySatiri(1, 4, 393030.00m, 55024.20m, 3930.30m, 85484.03m, 7860.60m, 7860.60m,
                    33266.01m, 1980.30m, 298829.19m),
                s.Aylar.Single(a => a.Ay == 1));

            var aralik = s.Aylar.Single(a => a.Ay == 12);
            Assert.Equal(425030.00m, aralik.Brut);
            Assert.Equal(59504.20m, aralik.SgkIsci);
            Assert.Equal(4250.30m, aralik.IssizlikIsci);
            Assert.Equal(92444.03m, aralik.SgkIsveren);
            Assert.Equal(8500.60m, aralik.IssizlikIsveren);
            Assert.Equal(8500.60m, aralik.TesvikIndirimi);
            Assert.Equal(85358.70m, aralik.OdenecekGv);
            Assert.Equal(2223.18m, aralik.OdenecekDv);
            Assert.Equal(273693.62m, aralik.Net);
        }

        [Fact]
        public void Ornek_dosya_yil_toplamlari()
        {
            var s = OrnekParse();

            Assert.Equal(4908360.00m, s.Aylar.Sum(a => a.Brut));
            Assert.Equal(776240.31m, s.Aylar.Sum(a => a.OdenecekGv));
            Assert.Equal(25220.88m, s.Aylar.Sum(a => a.OdenecekDv));
            Assert.Equal(3370644.81m, s.Aylar.Sum(a => a.Net));
        }

        [Theory]
        [InlineData(9, 75341.88)]
        [InlineData(12, 87581.88)]
        public void Entegrasyon_parser_ciktisi_hesaplayiciya_360_beklenen(int ay, double beklenen360)
        {
            var s = OrnekParse();
            Assert.True(s.Gecerli);

            var sonuc = BordroMutabakatHesaplayici.Hesapla(
                s.Aylar, new BordroHesapEslemesi(), ay, TesvikKayitSekli.GiderdenDusulur,
                maasAyIcindeOdendi: false, mizanBakiyesi: _ => null);

            Assert.True(sonuc.Gecerli);
            Assert.Equal((decimal)beklenen360,
                sonuc.Satirlar.Single(x => x.HesapGrubu == MutabakatHesapGrubu.OdenecekVergiler360).Beklenen);
        }

        // ---------------- Bellekte üretilen dosyalar ----------------

        private static readonly string[] StandartBaslik =
        [
            "Ay", "Personel Sayısı", "Brüt Ücret", "SGK İşçi Payı", "İşsizlik İşçi Payı", "SGK İşveren Payı",
            "İşsizlik İşveren Payı", "5510 Teşvik İndirimi", "Ödenecek Gelir Vergisi", "Ödenecek Damga Vergisi", "Net Ödenecek"
        ];

        // Ocak (asgari ücretli + 60.000 + 120.000): net = brüt − işçi kesintileri − GV − DV tutar.
        private static object[] Ocak(object ay) =>
            [ay, 3, 213030.00, 29824.20, 2130.30, 46334.03, 4260.60, 4260.60, 14527.34, 864.80, 165683.36];

        private static object[] Subat(object ay) =>
            [ay, 3, 213030.00, 29824.20, 2130.30, 46334.03, 4260.60, 4260.60, 15227.34, 864.80, 164983.36];

        /// <summary>Başlık <paramref name="baslikSatiri"/>. satırda, veriler altında.</summary>
        private static BordroIcmalParseSonucu Uret(string[] baslik, IEnumerable<object?[]> satirlar,
            int baslikSatiri = 1, Action<XLWorkbook>? ek = null)
        {
            using var wb = new XLWorkbook();
            ek?.Invoke(wb);
            var ws = wb.Worksheets.Add("Sayfa");
            for (var c = 0; c < baslik.Length; c++) ws.Cell(baslikSatiri, c + 1).Value = baslik[c];
            var r = baslikSatiri + 1;
            foreach (var satir in satirlar)
            {
                for (var c = 0; c < satir.Length; c++)
                {
                    var cell = ws.Cell(r, c + 1);
                    switch (satir[c])
                    {
                        case null: break;
                        case string t when t.StartsWith('='): cell.FormulaA1 = t; break;
                        case string t: cell.Value = t; break;
                        case int i: cell.Value = i; break;
                        case double d: cell.Value = d; break;
                    }
                }
                r++;
            }
            var ms = new MemoryStream();
            wb.SaveAs(ms);
            ms.Position = 0;
            return BordroIcmalExcelParser.Parse(ms);
        }

        // (a)
        [Fact]
        public void Basliklar_farkli_sirada_ve_farkli_yazimla()
        {
            string[] baslik =
            [
                "BRÜT", "Gelir Vergisi", "AY", "net ücret", "SGK  İŞÇİ", "İşsizlik İşçi", "Sgk İşveren",
                "İŞSİZLİK İŞVEREN", "Damga Vergisi", "Teşvik", "Personel"
            ];
            object[] satir = [213030.00, 14527.34, 1, 165683.36, 29824.20, 2130.30, 46334.03, 4260.60, 864.80, 4260.60, 3];

            var s = Uret(baslik, [satir]);

            Assert.Empty(s.Hatalar);
            Assert.Empty(s.Uyarilar);
            Assert.Equal(
                new BordroIcmalAySatiri(1, 3, 213030.00m, 29824.20m, 2130.30m, 46334.03m, 4260.60m, 4260.60m,
                    14527.34m, 864.80m, 165683.36m),
                Assert.Single(s.Aylar));
        }

        [Fact]
        public void Hesaplanan_gelir_vergisi_odenecek_gv_sanilmaz()
        {
            // Ödenecek GV sütunu yok; "Hesaplanan Gelir Vergisi" içerme turunda da alınmamalı.
            var baslik = StandartBaslik.Select(b => b == "Ödenecek Gelir Vergisi" ? "Hesaplanan Gelir Vergisi" : b).ToArray();
            var s = Uret(baslik, [Ocak(1)]);

            Assert.False(s.Gecerli);
            Assert.Contains(s.Hatalar, h => h.Contains("Ödenecek Gelir Vergisi"));
        }

        // (b)
        [Fact]
        public void Zorunlu_sutun_eksik_hata_alani_adlandirir()
        {
            var baslik = StandartBaslik.Where(b => b != "SGK İşveren Payı").ToArray();
            var satir = Ocak(1).Where((_, i) => i != 5).ToArray();

            var s = Uret(baslik, [satir]);

            Assert.Empty(s.Aylar);
            var hata = Assert.Single(s.Hatalar);
            Assert.Contains("SGK İşveren Payı", hata);
            Assert.DoesNotContain("SGK İşçi Payı,", hata);
        }

        // (c)
        [Fact]
        public void Ay_adi_ve_tarih_bicimleriyle_ay()
        {
            var s = Uret(StandartBaslik,
            [
                Ocak("OCAK"), Subat("şubat"), Subat("2026/03"), Subat("04.2026"), Subat("Mayıs"),
            ]);

            Assert.Empty(s.Hatalar);
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, s.Aylar.Select(a => a.Ay));
        }

        [Fact]
        public void Ay_ve_ay_adi_ikisi_varsa_sayi_kullanilir()
        {
            string[] baslik = ["Ay", "Ay Adı", .. StandartBaslik.Skip(1)];
            object[] satir = [2, "Ocak", .. Subat(0).Skip(1)];

            var s = Uret(baslik, [satir]);

            Assert.Equal(2, Assert.Single(s.Aylar).Ay);
        }

        [Fact]
        public void Okunamayan_ay_hata()
        {
            var s = Uret(StandartBaslik, [Ocak("Onüçüncü")]);
            Assert.Contains(s.Hatalar, h => h.Contains("Satır 2") && h.Contains("ay okunamadı"));
        }

        // (d)
        [Fact]
        public void Metin_sayi_turkce_bicim()
        {
            // Brüt "1.234,56", SGK işçi "1234,56" → aynı değer; net makullük uyarısı bu testin konusu değil.
            object[] satir = [1, "3", "1.234,56", "1234,56", 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, "0,00"];
            var s = Uret(StandartBaslik, [satir]);

            Assert.Empty(s.Hatalar);
            var a = Assert.Single(s.Aylar);
            Assert.Equal(1234.56m, a.Brut);
            Assert.Equal(1234.56m, a.SgkIsci);
            Assert.Equal(3, a.PersonelSayisi);
        }

        [Fact]
        public void Okunamayan_sayi_satir_ve_sutunu_soyler()
        {
            var satir = Ocak(1);
            satir[2] = "abc";
            var s = Uret(StandartBaslik, [satir]);

            Assert.Empty(s.Aylar);
            Assert.Contains(s.Hatalar, h => h.Contains("Satır 2") && h.Contains("C sütunu") && h.Contains("Brüt Ücret"));
        }

        [Fact]
        public void Bos_tutar_sifir_sayilir()
        {
            object?[] satir = Ocak(1);
            satir[1] = null; // personel sayısı
            var s = Uret(StandartBaslik, [satir]);

            Assert.Equal(0, Assert.Single(s.Aylar).PersonelSayisi);
        }

        // (e)
        [Fact]
        public void Ayni_ay_iki_kez_hata()
        {
            var s = Uret(StandartBaslik, [Ocak(1), Ocak("Ocak")]);

            Assert.Empty(s.Aylar);
            Assert.Contains(s.Hatalar, h => h.Contains("Ocak") && h.Contains("birden fazla"));
        }

        // (f)
        [Fact]
        public void Tesvik_sutunu_yok_sifir_ve_uyari()
        {
            var baslik = StandartBaslik.Where(b => b != "5510 Teşvik İndirimi").ToArray();
            var satir = Ocak(1).Where((_, i) => i != 7).ToArray();

            var s = Uret(baslik, [satir]);

            Assert.Empty(s.Hatalar);
            Assert.Equal(0m, Assert.Single(s.Aylar).TesvikIndirimi);
            Assert.Contains("Teşvik sütunu yok, 0 kabul edildi.", s.Uyarilar);
        }

        // (g)
        [Fact]
        public void Net_tutmayan_ay_uyari()
        {
            var satir = Ocak(1);
            satir[10] = 165683.36 - 1500.00; // BES / avans kesintisi
            var s = Uret(StandartBaslik, [satir]);

            Assert.True(s.Gecerli);
            var u = Assert.Single(s.Uyarilar);
            Assert.Contains("Ocak ayında net, kesintilerle tutmuyor (fark 1.500,00 TL)", u);
        }

        // ---------------- Toplam satırı, başlık arama, sayfa seçimi ----------------

        [Fact]
        public void Toplam_satiri_formulle_atlanir_ve_tutuyorsa_uyari_yok()
        {
            object?[] toplam = ["Genel Toplam", null, "=SUM(C2:C3)", "=SUM(D2:D3)", "=SUM(E2:E3)", "=SUM(F2:F3)",
                "=SUM(G2:G3)", "=SUM(H2:H3)", "=SUM(I2:I3)", "=SUM(J2:J3)", "=SUM(K2:K3)"];
            var s = Uret(StandartBaslik, [Ocak(1), Subat(2), toplam]);

            Assert.Empty(s.Hatalar);
            Assert.Empty(s.Uyarilar);
            Assert.Equal(2, s.Aylar.Count);
        }

        [Fact]
        public void Toplam_satiri_tutmuyorsa_uyari()
        {
            object?[] toplam = ["Toplam", null, 999999.00, null, null, null, null, null, null, null, null];
            var s = Uret(StandartBaslik, [Ocak(1), Subat(2), toplam]);

            Assert.True(s.Gecerli);
            Assert.Contains(s.Uyarilar, u => u.Contains("Toplam satırı tutmuyor") && u.Contains("Brüt Ücret"));
        }

        [Fact]
        public void Bos_satirda_durur()
        {
            object?[] bos = new object?[StandartBaslik.Length];
            var s = Uret(StandartBaslik, [Ocak(1), bos, Subat(2)]);

            Assert.Equal(1, Assert.Single(s.Aylar).Ay);
        }

        [Fact]
        public void Baslik_ustte_baslik_satirlari_varken_bulunur_ve_baslik_icermeyen_sayfa_atlanir()
        {
            var s = Uret(StandartBaslik, [Ocak(1)], baslikSatiri: 7, ek: wb =>
            {
                var kapak = wb.Worksheets.Add("Kapak");
                kapak.Cell(1, 1).Value = "Firma A.Ş.";
                kapak.Cell(2, 1).Value = "Bordro İcmali 2026";
            });

            Assert.Empty(s.Hatalar);
            Assert.Single(s.Aylar);
        }

        [Fact]
        public void Baslik_ilk_15_satirda_yoksa_hata()
        {
            var s = Uret(StandartBaslik, [Ocak(1)], baslikSatiri: 16);
            Assert.Contains(s.Hatalar, h => h.Contains("Başlık satırı bulunamadı"));
        }

        [Fact]
        public void Excel_olmayan_dosya_hata()
        {
            using var ms = new MemoryStream("bu bir excel değil"u8.ToArray());
            var s = BordroIcmalExcelParser.Parse(ms);
            Assert.Contains(s.Hatalar, h => h.Contains("açılamadı"));
        }

        // ---------------- Kısa adaylar kelimeyle eşleşir ----------------

        private static readonly string[] AySizTutarBasliklari =
        [
            "Brüt", "SGK İşçi Payı", "İşsizlik İşçi Payı", "SGK İşveren Payı", "İşsizlik İşveren Payı",
            "5510 Teşvik İndirimi", "Ödenecek Gelir Vergisi", "Ödenecek Damga Vergisi", "Net Ödenecek"
        ];

        private static readonly object[] OcakTutarlari =
            [213030.00, 29824.20, 2130.30, 46334.03, 4260.60, 4260.60, 14527.34, 864.80, 165683.36];

        [Fact]
        public void Donem_ay_basligi_aya_esler_gun_sayisi_hicbir_alana_eslenmez()
        {
            // "Gün Sayısı" Ay'a eşlenseydi 30 geçersiz ay → hata; Personel'e eşlenseydi 30 kişi.
            string[] baslik = ["Dönem/Ay", "Gün Sayısı", .. AySizTutarBasliklari];
            object[] satir = [1, 30, .. OcakTutarlari];

            var s = Uret(baslik, [satir]);

            Assert.Empty(s.Hatalar);
            var a = Assert.Single(s.Aylar);
            Assert.Equal(1, a.Ay);
            Assert.Equal(0, a.PersonelSayisi);
            Assert.Equal(213030.00m, a.Brut);
        }

        [Fact]
        public void Ay_sutunu_yokken_gun_sayisi_ay_sayilmaz_baslik_bulunamaz()
        {
            string[] baslik = ["Gün Sayısı", .. AySizTutarBasliklari];
            object[] satir = [1, .. OcakTutarlari];

            var s = Uret(baslik, [satir]);

            Assert.Empty(s.Aylar);
            Assert.Contains(s.Hatalar, h => h.Contains("Başlık satırı bulunamadı"));
        }

        [Theory]
        [InlineData("Personel Sayısı")]
        [InlineData("Gün Sayısı")]
        [InlineData("Aylık Brüt")]
        [InlineData("Kayıt No")]
        public void Ay_icinde_harf_olarak_gecen_baslik_aya_eslenmez(string tuzak)
        {
            // Tek "ay adayı" bu başlık; Ay'a eşlenirse başlık satırı bulunurdu.
            string[] baslik = [tuzak, .. AySizTutarBasliklari.Skip(1)];
            object[] satir = [1, .. OcakTutarlari.Skip(1)];

            var s = Uret(baslik, [satir]);

            Assert.Contains(s.Hatalar, h => h.Contains("Başlık satırı bulunamadı"));
        }

        [Fact]
        public void Netlestirme_net_sayilmaz()
        {
            var baslik = StandartBaslik.Select(b => b == "Net Ödenecek" ? "Netleştirme" : b).ToArray();
            var s = Uret(baslik, [Ocak(1)]);

            Assert.Empty(s.Aylar);
            Assert.Contains(s.Hatalar, h => h.Contains("zorunlu sütun bulunamadı") && h.Contains("Net Ödenecek"));
        }

        [Fact]
        public void Kisa_aday_ayri_kelimeyse_eslesir()
        {
            // "Net (TL)" → "net tl": "net" ayrı kelime → Net; "GV Tutarı" → GV; "DV Tutarı" → DV.
            var baslik = StandartBaslik.Select(b => b switch
            {
                "Net Ödenecek" => "Net (TL)",
                "Ödenecek Gelir Vergisi" => "GV Tutarı",
                "Ödenecek Damga Vergisi" => "DV Tutarı",
                _ => b
            }).ToArray();

            var s = Uret(baslik, [Ocak(1)]);

            Assert.Empty(s.Hatalar);
            var a = Assert.Single(s.Aylar);
            Assert.Equal(165683.36m, a.Net);
            Assert.Equal(14527.34m, a.OdenecekGv);
            Assert.Equal(864.80m, a.OdenecekDv);
        }
    }
}
