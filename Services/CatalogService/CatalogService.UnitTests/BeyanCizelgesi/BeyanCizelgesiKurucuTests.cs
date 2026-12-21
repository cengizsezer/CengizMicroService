using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Features.BeyanCizelgesi.Dtos;
using CatalogService.Api.Features.BeyanCizelgesi.Services;
using CatalogService.Api.Features.Firmalar.Domain;
using Xunit;

namespace CatalogService.UnitTests.BeyanCizelgesi
{
    /// <summary>Beyan Çizelgesi kuralları: 3 aylık muhtasar, varsayılan var/yok, e-defter "hayır", yüzde paydası.</summary>
    public class BeyanCizelgesiKurucuTests
    {
        private static readonly IReadOnlyDictionary<(int, string), bool> AyarYok = new Dictionary<(int, string), bool>();
        private static readonly IReadOnlyDictionary<int, string> NotYok = new Dictionary<int, string>();

        private static BeyanCizelgesiKurucu.FirmaBilgi Firma(int id = 1, MuhtasarDonemi muhtasar = MuhtasarDonemi.Aylik, bool? eDefter = true, string unvan = "ÖRNEK A.Ş.")
            => new(id, unvan, muhtasar, eDefter);

        private static BeyanDurumKaydi Kayit(string kod, BeyanDurumu durum, int firmaId = 1, int ay = 3)
            => new() { FirmaId = firmaId, Yil = 2026, Ay = ay, BeyanKodu = kod, Durum = durum };

        private static CizelgeDto Kur(int ay, IReadOnlyList<BeyanCizelgesiKurucu.FirmaBilgi> firmalar,
                                      IReadOnlyDictionary<(int, string), bool>? ayarlar = null,
                                      params BeyanDurumKaydi[] kayitlar)
            => BeyanCizelgesiKurucu.Kur(2026, ay, firmalar, ayarlar ?? AyarYok, kayitlar, NotYok);

        private static HucreDto Hucre(CizelgeDto c, string kod, int firmaId = 1)
            => c.Satirlar.Single(s => s.FirmaId == firmaId).Hucreler.Single(h => h.Kod == kod);

        // ── 3 aylık muhtasar ────────────────────────────────────────────────────

        [Theory]
        [InlineData(1, BeyanDurumu.BuDonemYok)]
        [InlineData(2, BeyanDurumu.BuDonemYok)]
        [InlineData(3, BeyanDurumu.Bekliyor)]
        [InlineData(4, BeyanDurumu.BuDonemYok)]
        [InlineData(5, BeyanDurumu.BuDonemYok)]
        [InlineData(6, BeyanDurumu.Bekliyor)]
        [InlineData(7, BeyanDurumu.BuDonemYok)]
        [InlineData(8, BeyanDurumu.BuDonemYok)]
        [InlineData(9, BeyanDurumu.Bekliyor)]
        [InlineData(10, BeyanDurumu.BuDonemYok)]
        [InlineData(11, BeyanDurumu.BuDonemYok)]
        [InlineData(12, BeyanDurumu.Bekliyor)]
        public void Uc_aylik_muhtasarda_1003A_ceyrek_disi_aylarda_otomatik_bu_donem_yok(int ay, BeyanDurumu beklenen)
        {
            var c = Kur(ay, new[] { Firma(muhtasar: MuhtasarDonemi.UcAylik) });

            var h = Hucre(c, BeyanKolonlari.Muhtasar1003A);
            Assert.True(h.Var);
            Assert.True(h.Otomatik);
            Assert.Equal(beklenen, h.Durum);
        }

        [Theory]
        [InlineData(MuhtasarDonemi.Aylik)]
        [InlineData(MuhtasarDonemi.Belirsiz)]
        public void Aylik_ya_da_secilmemis_muhtasarda_1003A_her_ay_bekliyor(MuhtasarDonemi muhtasar)
        {
            foreach (var ay in Enumerable.Range(1, 12))
                Assert.Equal(BeyanDurumu.Bekliyor, Hucre(Kur(ay, new[] { Firma(muhtasar: muhtasar) }), BeyanKolonlari.Muhtasar1003A).Durum);
        }

        [Fact]
        public void Uc_aylik_muhtasar_yalniz_1003A_yi_etkiler()
        {
            var c = Kur(1, new[] { Firma(muhtasar: MuhtasarDonemi.UcAylik) });

            foreach (var kod in new[] { BeyanKolonlari.Kdv1, BeyanKolonlari.Kdv2, BeyanKolonlari.Damga, BeyanKolonlari.EDefter })
                Assert.Equal(BeyanDurumu.Bekliyor, Hucre(c, kod).Durum);
        }

        [Fact]
        public void Otomatik_bu_donem_yok_kayitla_degistirilebilir()
        {
            // Kullanıcı çeyrek dışı ayda 1003A'yı "bekliyor"a ya da "verildi"ye çevirirse kayıt oluşur ve o geçerlidir.
            var firmalar = new[] { Firma(muhtasar: MuhtasarDonemi.UcAylik) };

            var bekliyor = Hucre(Kur(1, firmalar, null, Kayit(BeyanKolonlari.Muhtasar1003A, BeyanDurumu.Bekliyor, ay: 1)), BeyanKolonlari.Muhtasar1003A);
            Assert.Equal(BeyanDurumu.Bekliyor, bekliyor.Durum);
            Assert.False(bekliyor.Otomatik);

            var verildi = Hucre(Kur(1, firmalar, null, Kayit(BeyanKolonlari.Muhtasar1003A, BeyanDurumu.Verildi, ay: 1)), BeyanKolonlari.Muhtasar1003A);
            Assert.Equal(BeyanDurumu.Verildi, verildi.Durum);
        }

        // ── Varsayılan var / yok ────────────────────────────────────────────────

        [Fact]
        public void Kdv2_Gekap_ve_1003B_varsayilan_yok_digerleri_var()
        {
            var c = Kur(3, new[] { Firma() });

            Assert.False(Hucre(c, BeyanKolonlari.Kdv2).Var);
            Assert.False(Hucre(c, BeyanKolonlari.Gekap).Var);
            Assert.False(Hucre(c, BeyanKolonlari.B1003B).Var);
            foreach (var kod in new[] { BeyanKolonlari.Kdv1, BeyanKolonlari.Muhtasar1003A, BeyanKolonlari.Damga, BeyanKolonlari.EDefter })
                Assert.True(Hucre(c, kod).Var);
        }

        [Fact]
        public void Ayar_kaydi_varsayilani_ezer_iki_yonde()
        {
            var ayarlar = new Dictionary<(int, string), bool>
            {
                [(1, BeyanKolonlari.Kdv2)] = true,     // varsayılanı yok → var
                [(1, BeyanKolonlari.Damga)] = false    // varsayılanı var → yok
            };
            var c = Kur(3, new[] { Firma(), Firma(2, unvan: "BAŞKA LTD.") }, ayarlar);

            Assert.True(Hucre(c, BeyanKolonlari.Kdv2).Var);
            Assert.False(Hucre(c, BeyanKolonlari.Damga).Var);
            // Ayar firmaya özgü: öteki firma varsayılanda kalır.
            Assert.False(Hucre(c, BeyanKolonlari.Kdv2, firmaId: 2).Var);
            Assert.True(Hucre(c, BeyanKolonlari.Damga, firmaId: 2).Var);
        }

        // ── E-Defter ────────────────────────────────────────────────────────────

        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        [InlineData(null, true)]   // sicilde girilmemiş: var sayılır
        public void E_defter_sutunu_sicildeki_e_defter_bilgisine_gore(bool? eDefter, bool beklenenVar)
            => Assert.Equal(beklenenVar, Hucre(Kur(3, new[] { Firma(eDefter: eDefter) }), BeyanKolonlari.EDefter).Var);

        [Fact]
        public void E_defter_hayir_iken_ayarla_acilabilir_evet_iken_ayarla_kapatilabilir()
        {
            Assert.True(BeyanCizelgesiKurucu.FirmadaVarMi(BeyanKolonlari.EDefter, eDefter: false, ayar: true));
            Assert.False(BeyanCizelgesiKurucu.FirmadaVarMi(BeyanKolonlari.EDefter, eDefter: true, ayar: false)); // GİS gibi
        }

        [Fact]
        public void E_defter_bilgisi_yalniz_e_defter_sutununu_etkiler()
        {
            var c = Kur(3, new[] { Firma(eDefter: false) });
            Assert.True(Hucre(c, BeyanKolonlari.Kdv1).Var);
            Assert.True(Hucre(c, BeyanKolonlari.Damga).Var);
        }

        // ── Sayaçlar ve yüzde paydası ───────────────────────────────────────────

        [Fact]
        public void Yuzde_paydasina_bu_donem_yok_ve_firmada_olmayan_hucre_girmez()
        {
            // Açık hücreler: KDV1, KDV2 (ayarla açık), 1003A, Damga, E-Defter (5). Gekap/1003B yok.
            var c = Kur(3, new[] { Firma() }, new Dictionary<(int, string), bool> { [(1, BeyanKolonlari.Kdv2)] = true },
                Kayit(BeyanKolonlari.Kdv1, BeyanDurumu.Verildi),
                Kayit(BeyanKolonlari.Kdv2, BeyanDurumu.Taslak),
                Kayit(BeyanKolonlari.Muhtasar1003A, BeyanDurumu.Problem),
                Kayit(BeyanKolonlari.Damga, BeyanDurumu.BuDonemYok),
                Kayit(BeyanKolonlari.Gekap, BeyanDurumu.Verildi));   // firmada yok: sayılmaz

            var o = c.Ozet;
            Assert.Equal(1, o.Verildi);
            Assert.Equal(1, o.Taslak);
            Assert.Equal(1, o.Problem);
            Assert.Equal(1, o.BuDonemYok);
            Assert.Equal(1, o.Bekliyor);                       // E-Defter
            Assert.Equal(4, o.Payda);                          // 5 açık − 1 BuDonemYok
            Assert.Equal(25, o.Yuzde);

            // Firmada olmayan hücrenin geçmiş kaydı gösterilir ama sayılmaz.
            var gekap = Hucre(c, BeyanKolonlari.Gekap);
            Assert.False(gekap.Var);
            Assert.Equal(BeyanDurumu.Verildi, gekap.Durum);
        }

        [Fact]
        public void Otomatik_bu_donem_yok_da_paydaya_girmez()
        {
            var c = Kur(1, new[] { Firma(muhtasar: MuhtasarDonemi.UcAylik) });

            Assert.Equal(1, c.Ozet.BuDonemYok);
            Assert.Equal(3, c.Ozet.Payda);   // açık: KDV1, 1003A, Damga, E-Defter (4) − 1 BuDonemYok
            var kolon = c.Kolonlar.Single(k => k.Kod == BeyanKolonlari.Muhtasar1003A).Sayac;
            Assert.Equal(0, kolon.Payda);
            Assert.Equal(0, kolon.Yuzde);   // payda 0 → 0, bölme hatası yok
        }

        [Fact]
        public void Sutun_ilerlemesi_verildi_bolu_payda()
        {
            var firmalar = Enumerable.Range(1, 4).Select(i => Firma(i, unvan: $"F{i}")).ToArray();
            var c = Kur(3, firmalar, null,
                Kayit(BeyanKolonlari.Kdv1, BeyanDurumu.Verildi, firmaId: 1),
                Kayit(BeyanKolonlari.Kdv1, BeyanDurumu.Verildi, firmaId: 2),
                Kayit(BeyanKolonlari.Kdv1, BeyanDurumu.BuDonemYok, firmaId: 3));

            var kdv1 = c.Kolonlar.Single(k => k.Kod == BeyanKolonlari.Kdv1).Sayac;
            Assert.Equal(2, kdv1.Verildi);
            Assert.Equal(3, kdv1.Payda);     // 4 firma − 1 BuDonemYok
            Assert.Equal(67, kdv1.Yuzde);
            Assert.Equal(0, c.Kolonlar.Single(k => k.Kod == BeyanKolonlari.Gekap).Sayac.Payda);
        }

        [Fact]
        public void Bos_cizelgede_yuzde_sifir()
        {
            var c = Kur(3, Array.Empty<BeyanCizelgesiKurucu.FirmaBilgi>());
            Assert.Equal(0, c.Ozet.Payda);
            Assert.Equal(0, c.Ozet.Yuzde);
            Assert.Equal(BeyanKolonlari.Hepsi.Select(k => k.Kod), c.Kolonlar.Select(k => k.Kod));
        }

        // ── Filtre bayrakları, sıra, döngü ──────────────────────────────────────

        [Fact]
        public void Eksik_ve_problem_bayraklari_yalniz_acik_hucrelerden()
        {
            var tamam = new[] { BeyanKolonlari.Kdv1, BeyanKolonlari.Muhtasar1003A, BeyanKolonlari.Damga, BeyanKolonlari.EDefter }
                        .Select(k => Kayit(k, BeyanDurumu.Verildi)).ToList();
            tamam.Add(Kayit(BeyanKolonlari.Gekap, BeyanDurumu.Problem));    // firmada yok: bayrak kaldırmaz
            var c = Kur(3, new[] { Firma(), Firma(2, unvan: "B") }, null,
                tamam.Append(Kayit(BeyanKolonlari.Kdv1, BeyanDurumu.Problem, firmaId: 2)).ToArray());

            var s1 = c.Satirlar.Single(s => s.FirmaId == 1);
            Assert.False(s1.EksikVar);
            Assert.False(s1.ProblemVar);
            var s2 = c.Satirlar.Single(s => s.FirmaId == 2);
            Assert.True(s2.EksikVar);
            Assert.True(s2.ProblemVar);
        }

        [Fact]
        public void Bu_donem_yok_eksik_sayilmaz()
        {
            var kayitlar = new[] { BeyanKolonlari.Kdv1, BeyanKolonlari.Damga, BeyanKolonlari.EDefter }
                           .Select(k => Kayit(k, BeyanDurumu.Verildi, ay: 1)).ToArray();
            var c = Kur(1, new[] { Firma(muhtasar: MuhtasarDonemi.UcAylik) }, null, kayitlar);
            Assert.False(c.Satirlar.Single().EksikVar);   // 1003A otomatik BuDonemYok
        }

        [Fact]
        public void Satirlar_unvana_gore_turkce_sirali()
        {
            var c = Kur(3, new[] { Firma(1, unvan: "Zeytin"), Firma(2, unvan: "Çınar"), Firma(3, unvan: "Ilgaz"), Firma(4, unvan: "İnci") });
            Assert.Equal(new[] { "Çınar", "Ilgaz", "İnci", "Zeytin" }, c.Satirlar.Select(s => s.Unvan));
        }

        [Fact]
        public void Tiklama_dongusu()
        {
            var d = BeyanDurumu.Bekliyor;
            var sira = new List<BeyanDurumu>();
            for (var i = 0; i < 5; i++) sira.Add(d = BeyanCizelgesiKurucu.Sonraki(d));
            Assert.Equal(new[] { BeyanDurumu.Taslak, BeyanDurumu.Verildi, BeyanDurumu.Problem, BeyanDurumu.BuDonemYok, BeyanDurumu.Bekliyor }, sira);
        }

        [Fact]
        public void Baska_ayin_kaydi_karismaz()
        {
            var c = Kur(3, new[] { Firma() }, null, Kayit(BeyanKolonlari.Kdv1, BeyanDurumu.Verildi, ay: 2));
            Assert.Equal(BeyanDurumu.Bekliyor, Hucre(c, BeyanKolonlari.Kdv1).Durum);
        }
    }
}
