using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Features.BeyanCizelgesi.Dtos;
using CatalogService.Api.Features.BeyanCizelgesi.Services;
using CatalogService.Api.Features.FirmaBilgileri.Domain;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace CatalogService.UnitTests.BeyanCizelgesi
{
    /// <summary>Kayıtlar yalnız varsayılandan sapma: varsayılana dönen durum/ayar silinir; firmada olmayan hücre yazılamaz.</summary>
    public class BeyanCizelgesiServiceTests
    {
        private const int AylikFirma = 1;
        private const int UcAylikFirma = 2;
        private const int EDefterHayirFirma = 3;
        private const int PasifFirma = 4;

        private readonly InMemoryDatabaseRoot _kok = new();
        private readonly string _ad = $"beyan-{Guid.NewGuid():N}";

        private CatalogContext Db()
            => new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(_ad, _kok).Options,
                   new FixedTenantAccessor("test"));

        private static BeyanCizelgesiService Servis(CatalogContext db) => new(db, TestSaati.Gun(new DateTime(2026, 4, 2)));

        private async Task KurAsync()
        {
            await using var db = Db();
            db.Firmalar.AddRange(
                new Firma { Id = AylikFirma, Unvan = "AYLIK A.Ş.", KisaAd = "AYLIK", Aktif = true, MuhtasarDonemi = MuhtasarDonemi.Aylik },
                new Firma { Id = UcAylikFirma, Unvan = "ÜÇ AYLIK LTD.", KisaAd = "UC", Aktif = true, MuhtasarDonemi = MuhtasarDonemi.UcAylik },
                new Firma { Id = EDefterHayirFirma, Unvan = "DEFTERSİZ", KisaAd = "DS", Aktif = true },
                new Firma { Id = PasifFirma, Unvan = "PASİF", KisaAd = "P", Aktif = false });
            db.FirmaSicilBilgileri.Add(new FirmaSicilBilgisi { FirmaId = EDefterHayirFirma, EDefter = false });
            await db.SaveChangesAsync();
        }

        private static DurumKaydetDto Durum(int firmaId, string kod, BeyanDurumu durum, int ay = 3)
            => new() { FirmaId = firmaId, Yil = 2026, Ay = ay, BeyanKodu = kod, Durum = durum };

        [Fact]
        public async Task Cizelge_yalniz_aktif_firmalar_ve_sicildeki_e_defter()
        {
            await KurAsync();
            await using var db = Db();

            var c = await Servis(db).CizelgeAsync(2026, 3);

            Assert.DoesNotContain(c.Satirlar, s => s.FirmaId == PasifFirma);
            Assert.Equal(3, c.Satirlar.Count);
            var ds = c.Satirlar.Single(s => s.FirmaId == EDefterHayirFirma);
            Assert.False(ds.EDefter);
            Assert.False(ds.Hucreler.Single(h => h.Kod == BeyanKolonlari.EDefter).Var);
            Assert.Equal("3 Aylık", c.Satirlar.Single(s => s.FirmaId == UcAylikFirma).Muhtasar);
        }

        [Fact]
        public async Task Durum_guncellenir_bekliyora_donunce_kayit_silinir()
        {
            await KurAsync();
            await using (var db = Db()) await Servis(db).DurumKaydetAsync(Durum(AylikFirma, BeyanKolonlari.Kdv1, BeyanDurumu.Taslak));
            await using (var db = Db()) await Servis(db).DurumKaydetAsync(Durum(AylikFirma, BeyanKolonlari.Kdv1, BeyanDurumu.Verildi));

            await using (var db = Db())
                Assert.Equal(BeyanDurumu.Verildi, Assert.Single(await db.BeyanDurumlari.ToListAsync()).Durum);

            await using (var db = Db()) await Servis(db).DurumKaydetAsync(Durum(AylikFirma, BeyanKolonlari.Kdv1, BeyanDurumu.Bekliyor));
            await using (var db = Db()) Assert.Empty(await db.BeyanDurumlari.ToListAsync());
        }

        [Fact]
        public async Task Uc_aylikta_ceyrek_disi_1003A_bekliyor_kaydi_saklanir_bu_donem_yok_silinir()
        {
            await KurAsync();
            var istek = Durum(UcAylikFirma, BeyanKolonlari.Muhtasar1003A, BeyanDurumu.Bekliyor, ay: 1);

            await using (var db = Db())
            {
                var sonuc = await Servis(db).DurumKaydetAsync(istek);
                Assert.False(sonuc.Hucre.Otomatik);
            }
            await using (var db = Db())
                Assert.Equal(BeyanDurumu.Bekliyor, Assert.Single(await db.BeyanDurumlari.ToListAsync()).Durum);

            // Döngüde BuDonemYok'a gelince varsayılana dönülmüş olur: kayıt silinir.
            await using (var db = Db()) await Servis(db).DurumKaydetAsync(Durum(UcAylikFirma, BeyanKolonlari.Muhtasar1003A, BeyanDurumu.BuDonemYok, ay: 1));
            await using (var db = Db()) Assert.Empty(await db.BeyanDurumlari.ToListAsync());
        }

        [Fact]
        public async Task Firmada_olmayan_beyanname_yazilamaz()
        {
            await KurAsync();
            await using var db = Db();

            var ex1 = await Assert.ThrowsAsync<BeyanCizelgesiException>(() =>
                Servis(db).DurumKaydetAsync(Durum(AylikFirma, BeyanKolonlari.Gekap, BeyanDurumu.Verildi)));
            Assert.Equal("beyanKodu", ex1.Field);
            await Assert.ThrowsAsync<BeyanCizelgesiException>(() =>
                Servis(db).DurumKaydetAsync(Durum(EDefterHayirFirma, BeyanKolonlari.EDefter, BeyanDurumu.Verildi)));
        }

        // ── Firma kartı: "Verdiği beyannameler" ─────────────────────────────────

        private static FirmaBeyanAyarlariKaydetDto KartIstegi(MuhtasarDonemi muhtasar, params (string Kod, bool Var)[] b)
            => new() { MuhtasarDonemi = muhtasar, Beyannameler = b.Select(x => new AyarKaydetDto { BeyanKodu = x.Kod, Var = x.Var }).ToList() };

        [Fact]
        public async Task Firma_karti_varsayilanlar_ve_sicilden_e_defter()
        {
            await KurAsync();
            await using var db = Db();

            var a = await Servis(db).FirmaAyarlariAsync(AylikFirma);
            Assert.Equal(MuhtasarDonemi.Aylik, a.MuhtasarDonemi);
            Assert.Equal(BeyanKolonlari.Hepsi.Select(k => k.Kod), a.Beyannameler.Select(b => b.Kod));
            Assert.All(a.Beyannameler, b => Assert.False(b.Elle));
            Assert.False(a.Beyannameler.Single(b => b.Kod == BeyanKolonlari.Kdv2).Var);
            Assert.True(a.Beyannameler.Single(b => b.Kod == BeyanKolonlari.Kdv1).Var);
            Assert.True(a.Beyannameler.Single(b => b.Kod == BeyanKolonlari.EDefter).Var);    // sicil yok → var

            var ds = await Servis(db).FirmaAyarlariAsync(EDefterHayirFirma);
            Assert.False(ds.SicilEDefter);
            var e = ds.Beyannameler.Single(b => b.Kod == BeyanKolonlari.EDefter);
            Assert.False(e.Var);
            Assert.False(e.VarsayilanVar);
        }

        [Fact]
        public async Task Firma_karti_kaydet_muhtasari_firmaya_yazar_yalniz_sapmalari_saklar()
        {
            await KurAsync();
            await using (var db = Db())
            {
                var sonuc = await Servis(db).FirmaAyarlariKaydetAsync(AylikFirma, KartIstegi(MuhtasarDonemi.UcAylik,
                    (BeyanKolonlari.Kdv1, true),      // varsayılan → kayıt yok
                    (BeyanKolonlari.Kdv2, true),      // sapma
                    (BeyanKolonlari.Damga, false),    // sapma
                    (BeyanKolonlari.Gekap, false)));  // varsayılan → kayıt yok

                Assert.Equal(MuhtasarDonemi.UcAylik, sonuc.MuhtasarDonemi);
                Assert.True(sonuc.Beyannameler.Single(b => b.Kod == BeyanKolonlari.Kdv2).Elle);
                Assert.False(sonuc.Beyannameler.Single(b => b.Kod == BeyanKolonlari.Kdv1).Elle);
            }

            await using (var db = Db())
            {
                Assert.Equal(MuhtasarDonemi.UcAylik, (await db.Firmalar.SingleAsync(f => f.Id == AylikFirma)).MuhtasarDonemi);
                var ayarlar = await db.BeyanFirmaAyarlari.OrderBy(x => x.BeyanKodu).ToListAsync();
                Assert.Equal(new[] { BeyanKolonlari.Damga, BeyanKolonlari.Kdv2 }, ayarlar.Select(x => x.BeyanKodu));
            }

            // Varsayılana dönüş kayıtları siler; gönderilmeyen kod değişmez.
            await using (var db = Db())
                await Servis(db).FirmaAyarlariKaydetAsync(AylikFirma, KartIstegi(MuhtasarDonemi.UcAylik, (BeyanKolonlari.Kdv2, false)));
            await using (var db = Db())
                Assert.Equal(BeyanKolonlari.Damga, Assert.Single(await db.BeyanFirmaAyarlari.ToListAsync()).BeyanKodu);
        }

        [Fact]
        public async Task Firma_karti_e_defter_sicile_esitse_kayit_tutmaz_farkliysa_tutar()
        {
            await KurAsync();
            await using (var db = Db())
                await Servis(db).FirmaAyarlariKaydetAsync(EDefterHayirFirma, KartIstegi(MuhtasarDonemi.Belirsiz, (BeyanKolonlari.EDefter, false)));
            await using (var db = Db()) Assert.Empty(await db.BeyanFirmaAyarlari.ToListAsync());

            await using (var db = Db())
                await Servis(db).FirmaAyarlariKaydetAsync(EDefterHayirFirma, KartIstegi(MuhtasarDonemi.Belirsiz, (BeyanKolonlari.EDefter, true)));
            await using (var db = Db())
                Assert.True(Assert.Single(await db.BeyanFirmaAyarlari.ToListAsync()).Var);
        }

        [Fact]
        public async Task Firma_kartinda_acilan_beyanname_cizelgede_yazilabilir()
        {
            await KurAsync();
            await using (var db = Db())
                await Assert.ThrowsAsync<BeyanCizelgesiException>(() =>
                    Servis(db).DurumKaydetAsync(Durum(AylikFirma, BeyanKolonlari.Gekap, BeyanDurumu.Verildi)));

            await using (var db = Db())
                await Servis(db).FirmaAyarlariKaydetAsync(AylikFirma, KartIstegi(MuhtasarDonemi.Aylik, (BeyanKolonlari.Gekap, true)));
            await using (var db = Db())
                await Servis(db).DurumKaydetAsync(Durum(AylikFirma, BeyanKolonlari.Gekap, BeyanDurumu.Verildi));

            await using (var db = Db())
                Assert.Equal(BeyanDurumu.Verildi, Assert.Single(await db.BeyanDurumlari.ToListAsync()).Durum);
        }

        [Fact]
        public async Task Firma_kartinda_yok_yapilinca_gecmis_durum_kayitlari_silinmez_sayilmaz()
        {
            await KurAsync();
            await using (var db = Db())
            {
                await Servis(db).DurumKaydetAsync(Durum(AylikFirma, BeyanKolonlari.Damga, BeyanDurumu.Verildi, ay: 2));
                await Servis(db).DurumKaydetAsync(Durum(AylikFirma, BeyanKolonlari.Damga, BeyanDurumu.Problem, ay: 3));
            }

            await using (var db = Db())
                await Servis(db).FirmaAyarlariKaydetAsync(AylikFirma, KartIstegi(MuhtasarDonemi.Aylik, (BeyanKolonlari.Damga, false)));

            await using (var db = Db())
            {
                Assert.Equal(2, await db.BeyanDurumlari.CountAsync());
                var c = await Servis(db).CizelgeAsync(2026, 3);
                var damga = c.Satirlar.Single(x => x.FirmaId == AylikFirma).Hucreler.Single(h => h.Kod == BeyanKolonlari.Damga);
                Assert.False(damga.Var);
                Assert.Equal(BeyanDurumu.Problem, damga.Durum);                                    // gösterilir
                Assert.Equal(0, c.Kolonlar.Single(k => k.Kod == BeyanKolonlari.Damga).Sayac.Problem);   // sayılmaz
            }

            // Yeniden "var" yapılınca kayıt geri sayılır.
            await using (var db = Db())
                await Servis(db).FirmaAyarlariKaydetAsync(AylikFirma, KartIstegi(MuhtasarDonemi.Aylik, (BeyanKolonlari.Damga, true)));
            await using (var db = Db())
                Assert.Equal(1, (await Servis(db).CizelgeAsync(2026, 3)).Kolonlar.Single(k => k.Kod == BeyanKolonlari.Damga).Sayac.Problem);
        }

        [Fact]
        public async Task Firma_karti_gecersiz_istekler()
        {
            await KurAsync();
            await using var db = Db();

            var ex1 = await Assert.ThrowsAsync<BeyanCizelgesiException>(() =>
                Servis(db).FirmaAyarlariKaydetAsync(AylikFirma, KartIstegi((MuhtasarDonemi)9)));
            Assert.Equal("muhtasarDonemi", ex1.Field);
            var ex2 = await Assert.ThrowsAsync<BeyanCizelgesiException>(() =>
                Servis(db).FirmaAyarlariKaydetAsync(AylikFirma, KartIstegi(MuhtasarDonemi.Aylik, ("KDV9", true))));
            Assert.Equal("beyanKodu", ex2.Field);
            var ex3 = await Assert.ThrowsAsync<BeyanCizelgesiException>(() => Servis(db).FirmaAyarlariAsync(99));
            Assert.Equal(404, ex3.Durum);
        }

        [Fact]
        public async Task Excel_cizelgeyle_ayni_ayi_uretir()
        {
            await KurAsync();
            await using var db = Db();

            var (icerik, ad) = await Servis(db).ExcelAsync(2026, 11);

            Assert.Equal("Beyan Cizelgesi 2026-11.xlsx", ad);
            using var wb = new ClosedXML.Excel.XLWorkbook(new MemoryStream(icerik));
            Assert.Equal("BEYAN ÇİZELGESİ — KASIM 2026 DÖNEMİ", wb.Worksheet(1).Cell(1, 1).GetString());
        }

        [Fact]
        public async Task Not_kaydedilir_bos_metin_siler()
        {
            await KurAsync();
            var istek = new NotKaydetDto { FirmaId = AylikFirma, Yil = 2026, Ay = 3, Metin = "  tahakkuk bekleniyor " };

            await using (var db = Db()) await Servis(db).NotKaydetAsync(istek);
            await using (var db = Db())
                Assert.Equal("tahakkuk bekleniyor", (await Servis(db).CizelgeAsync(2026, 3)).Satirlar.Single(s => s.FirmaId == AylikFirma).Not);

            await using (var db = Db()) await Servis(db).NotKaydetAsync(new NotKaydetDto { FirmaId = AylikFirma, Yil = 2026, Ay = 3, Metin = " " });
            await using (var db = Db()) Assert.Empty(await db.BeyanFirmaNotlari.ToListAsync());
        }

        [Theory]
        [InlineData("KDV3")]
        [InlineData("")]
        public async Task Gecersiz_kod_reddedilir(string kod)
        {
            await KurAsync();
            await using var db = Db();
            var ex = await Assert.ThrowsAsync<BeyanCizelgesiException>(() => Servis(db).DurumKaydetAsync(Durum(AylikFirma, kod, BeyanDurumu.Taslak)));
            Assert.Equal("beyanKodu", ex.Field);
        }

        [Fact]
        public async Task Olmayan_firma_404()
        {
            await KurAsync();
            await using var db = Db();
            var ex = await Assert.ThrowsAsync<BeyanCizelgesiException>(() => Servis(db).DurumKaydetAsync(Durum(99, BeyanKolonlari.Kdv1, BeyanDurumu.Taslak)));
            Assert.Equal(404, ex.Durum);
        }
    }
}
