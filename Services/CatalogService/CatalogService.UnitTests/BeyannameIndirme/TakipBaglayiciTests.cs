using System.Security.Claims;
using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Features.BeyanCizelgesi.Dtos;
using CatalogService.Api.Features.BeyanCizelgesi.Services;
using CatalogService.Api.Features.BeyannameIndirme;
using CatalogService.Api.Features.Declarations;
using CatalogService.Api.Features.Declarations.Dtos;
using CatalogService.Api.Features.Declarations.Entities;
using CatalogService.Api.Features.Declarations.Services;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using CatalogService.UnitTests.Ajanlar;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using static CatalogService.UnitTests.BeyannameIndirme.TahakkukTestVerisi;

namespace CatalogService.UnitTests.BeyannameIndirme
{
    /// <summary>Program belgeyi yüklediği anda Takip, Özet ve Beyan Çizelgesi'nde ne olur. Bütün belgeler uydurma.</summary>
    public class TakipBaglayiciTests
    {
        private const string Vkn = "9990000005", Donem = "11/2026-11/2026";
        private static readonly DateTime Ilk = new(2026, 12, 21, 10, 0, 0);
        private static readonly byte[] Byn = Pdf(new[] { "KATMA DEGER VERGISI BEYANNAMESI", Vkn });

        private sealed class Ortam
        {
            private readonly string _ad = $"takip-{Guid.NewGuid():N}";
            private readonly SahteSaat _saat = new(new DateTimeOffset(2026, 12, 29, 9, 0, 0, TimeSpan.Zero));
            private readonly BeyannameFirmaErisimi _erisim = new(new ConfigurationBuilder().Build());
            private readonly Guid _is = Guid.NewGuid();

            public Ortam()
            {
                using var db = Db();
                BeyannameTuruSeed.SeedAsync(db).GetAwaiter().GetResult();
                db.Firmalar.AddRange(
                    new Firma { Id = 1, KisaAd = "Bir", Unvan = "Bir A.Ş.", VergiKimlikNo = Vkn },
                    new Firma { Id = 2, KisaAd = "İki", Unvan = "İki A.Ş.", VergiKimlikNo = "9990000013" });
                db.IndirmeIsleri.Add(new IndirmeIsi { Id = _is, Durum = IndirmeDurumu.Calisiyor, AjanId = "9", Firmalar = { new() { FirmaId = 1 }, new() { FirmaId = 2 } } });
                db.SaveChanges();
            }

            public CatalogContext Db() => new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(_ad).Options, new FixedTenantAccessor("500"));
            public TakipBaglayici Takip(CatalogContext? db = null) => new(db ?? Db(), _erisim, _saat);
            public BeyanCizelgesiService Cizelge() => new(Db(), _saat);

            /// <summary>Programın yaptığı yükleme; <paramref name="gun"/> yükleme tarihini kaydırır.</summary>
            public Task<bool> Yukle(string tur, bool tahakkuk, byte[] pdf, int gun = 0, string sube = "Merkez", int firma = 1, string donem = "2026-11")
            {
                var db = Db();
                var t = Ilk.AddDays(gun);
                return new IndirmeServisi(db, _erisim, new(_saat), _saat, Takip(db), NullLogger<IndirmeServisi>.Instance)
                    .BelgeEkleAsync("9", _is, firma, new($"{tur}|{donem}|{sube}|{t:yyyyMMddHHmmss}|{(tahakkuk ? "T" : "B")}", tur, donem, tahakkuk, t, null), pdf, default);
            }
            public Task<bool> YukleSgk(int no, int toplam, byte[] pdf, string? not = null)
            {
                var db = Db();
                return new IndirmeServisi(db, _erisim, new(_saat), _saat, Takip(db), NullLogger<IndirmeServisi>.Instance)
                    .BelgeEkleAsync("9", _is, 1, new($"SGK|2026-11|Merkez|{Ilk:yyyyMMddHHmmss}|S{no}-{toplam}", "SGK", "2026-11", true, Ilk, not), pdf, default);
            }
            public async Task Beyan(string tur, byte[] fis, int gun = 0, string sube = "Merkez")
            {
                Assert.True(await Yukle(tur, false, Byn, gun, sube));
                Assert.True(await Yukle(tur, true, fis, gun, sube));
            }
            /// <summary>Bağlama özelliğinden önce yüklenmiş belge.</summary>
            public Guid EskiBelge(string tur, bool tahakkuk, byte[] pdf, int firma = 1)
            {
                using var db = Db();
                var id = Guid.NewGuid();
                db.IndirilenBelgeler.Add(new() { Id = id, FirmaId = firma, Tur = tur, Donem = "2026-11", Tahakkuk = tahakkuk, YuklemeZamani = Ilk, Anahtar = $"{tur}|2026-11|Merkez|{Ilk:yyyyMMddHHmmss}|{(tahakkuk ? "T" : "B")}", Icerik = new() { BelgeId = id, Pdf = pdf } });
                db.SaveChanges();
                return id;
            }
            public void Elle(Action<Declaration> ayar)
            {
                using var db = Db();
                var d = new Declaration { TenantNo = "", CompanyName = "Bir", FirmaId = 1, DeclarationType = "0015 KDV-1", Year = 2026, Month = 11, Amount = 500, DueDate = new(2026, 12, 28), Note = "elle not" };
                ayar(d);
                db.Declarations.Add(d);
                db.SaveChanges();
            }
            public List<Declaration> Kayitlar() { using var db = Db(); return db.Declarations.AsNoTracking().OrderBy(d => d.Id).ToList(); }
            public async Task<BeyannameOzetHucreDto> Hucre(string kod, int firma = 1)
            {
                var o = await new BeyannameOzetService(Db()).GetAsync(2026, 11);
                return o.Satirlar.Single(s => s.FirmaId == firma).Hucreler.Single(h => h.TuruId == o.Turler.Single(t => t.Kod == kod).Id);
            }
            public async Task<HucreDto> Kutu(string kod, int firma = 1) =>
                (await Cizelge().CizelgeAsync(2026, 11)).Satirlar.Single(s => s.FirmaId == firma).Hucreler.Single(h => h.Kod == kod);
        }

        private static byte[] SgkPdf(string tutar, string vade = "31.12.2026") => Pdf(new[] { "SGK TAHAKKUK FISI", $"ODENECEK NET TUTAR {tutar} TL", $"SON ODEME TARIHI {vade}" });
        private static byte[] Muh() => Pdf(Fis(Vkn, "0003", "100,00", Donem, Satir("0003", "STPJ", "100,00")));

        [Fact]
        public async Task Sgk_fisleri_kendi_hucresinde_toplanir_hepsi_acilir()
        {
            var o = new Ortam();
            await o.Beyan("MUHSGK", Muh());
            Assert.Equal(BeyannameHucreDurum.Yok, (await o.Hucre("4101")).Durum);

            Assert.True(await o.YukleSgk(1, 2, SgkPdf("1.000,50")));
            var h = await o.Hucre("4101");
            Assert.Equal((BeyannameHucreDurum.Onaylandi, "eksik fiş var", false), (h.Durum, h.TutarBos, h.TutarVar));   // yarım toplam yazılmaz

            Assert.True(await o.YukleSgk(2, 2, SgkPdf("200,00")));
            Assert.False(await o.YukleSgk(2, 2, SgkPdf("200,00")));
            h = await o.Hucre("4101");
            Assert.Equal((BeyannameHucreDurum.Onaylandi, 1200.50m, (string?)null), (h.Durum, h.Tutar, h.TutarBos));
            Assert.Equal(new[] { BeyannameEkTuru.Tahakkuk, BeyannameEkTuru.Tahakkuk }, h.Ekler.Select(e => e.Tur));   // beyanname yok, eksik sayılmaz
            Assert.Equal(2, h.Ekler.Select(e => e.BelgeId).Distinct().Count());
            Assert.Equal(new DateTime(2026, 12, 31), h.Kayitlar[0].DueDate);
            Assert.Equal(100m, (await o.Hucre("0003")).Tutar);

            var ozet = await new BeyannameOzetService(o.Db()).GetAsync(2026, 11);
            Assert.Equal(1300.50m, ozet.ToplamTutar);
            Assert.Equal(1, ozet.Turler.FindIndex(t => t.Kod == "4101") - ozet.Turler.FindIndex(t => t.Kod == "0003"));
            Assert.Equal("SGK", ozet.Turler.Single(t => t.Kod == "4101").Ad);
            Assert.Equal(BeyannameHucreDurum.Yok, (await o.Hucre("4101", firma: 2)).Durum);
            Assert.Equal(new[] { "SGK 2026-11 · şube Merkez · fiş 1/2", "SGK 2026-11 · şube Merkez · fiş 2/2" }, (await new BeyannameEkService(o.Db()).GetAsync(h.DeclarationId!.Value)).Select(e => e.FileName));
        }

        [Fact]
        public async Task Sgk_dogrulanamayan_ya_da_okunamayan_fis_tutar_yazdirmaz()
        {
            var o = new Ortam();
            await o.YukleSgk(1, 1, SgkPdf("10,00"), not: "kontrol edin: fişteki dönem farklı");
            var h = await o.Hucre("4101");
            Assert.Equal(("kontrol edin", false), (h.TutarBos, h.TutarVar));
            Assert.Contains("fişteki dönem farklı", h.Kayitlar[0].GibAciklama);

            var o2 = new Ortam();
            await o2.YukleSgk(1, 1, Pdf(new[] { "ODENECEK NET TUTAR 10,00", "ODENECEK TOPLAM TUTAR 12,00" }));
            Assert.Equal("tutar okunamadı", (await o2.Hucre("4101")).TutarBos);
        }

        /// <summary>Gerçek fişin düzeni, uydurma değerlerle.</summary>
        [Theory]
        [InlineData("05510 SAYILI KANUNDAN DOĞAN PRİM İNDİRİMİ %2 50,00", "GÜN SAYISI: 30", "ÖDENECEK NET TUTAR 1.030,00")]
        [InlineData("DAMGA VERGİSİ 5,00", "GÜN SAYISI: 30 İŞSİZLİK TUTARI 80,00", "KİŞİ SAYISI: 1 ÖDENECEK NET TUTAR 1.030,00")]
        public void Sgk_fisinde_ara_toplam_degil_odenecek_net_tutar_alinir(string a, string b, string c)
        {
            var f = SgkFisOkuyucu.Coz(new[] { "TAHAKKUK FİŞİ (5510) ASIL Belge türü:", "02.01.2027 02:16", "Sicil No : 212340101000001103410-51/000", "BELGE KABUL TARİHİ : 14.12.2026", "AİT OLDUĞU YIL / AY : 2026/11",
                "4 İŞSİZLİK SİGORTASI PRİMİ 2.666,67 3,00 80,00", "TOPLAM PRİM 1.000,00", a, "KİŞİ SAYISI: 1 NET PRİM TUTARI 950,00", b, c });
            Assert.Equal(new SgkFisTutari(1030m, null, null), f);   // son ödeme tarihi fişte yazmaz
        }

        [Fact]
        public async Task Sgk_kontrol_edin_kalkinca_ayni_dosyanin_tutari_yazilir()
        {
            var o = new Ortam();
            var pdf = SgkPdf("10,00");
            await o.YukleSgk(1, 1, pdf, not: "kontrol edin: sicil");
            Assert.False(await o.YukleSgk(1, 1, SgkPdf("99,00")));   // başka dosya: not da tutar da değişmez
            Assert.Equal("kontrol edin", (await o.Hucre("4101")).TutarBos);

            Assert.False(await o.YukleSgk(1, 1, pdf));
            var h = await o.Hucre("4101");
            Assert.Equal((10m, (string?)null, 1), (h.Tutar, h.TutarBos, h.Ekler.Count));

            await o.YukleSgk(1, 1, pdf, not: "kontrol edin: sicil");
            Assert.Equal(("kontrol edin", false), ((await o.Hucre("4101")).TutarBos, (await o.Hucre("4101")).TutarVar));
        }

        [Fact]
        public async Task Sgk_elle_kaydi_ezmez_sayisi_degisen_takim_iki_kez_sayilmaz()
        {
            var o = new Ortam();
            o.Elle(d => (d.DeclarationType, d.Amount) = ("SGK Primi", 50));   // eski sütun adıyla yazılmış kayıt
            await o.YukleSgk(1, 1, SgkPdf("60,00"));
            var h = await o.Hucre("4101");
            Assert.Equal((50m, 1), (h.Tutar, h.Uyarilar.Count(u => u.StartsWith("Tahakkukta tutar 60,00"))));

            var o2 = new Ortam();
            await o2.YukleSgk(1, 1, SgkPdf("60,00"));
            await o2.YukleSgk(1, 2, SgkPdf("60,00"));
            await o2.YukleSgk(2, 2, SgkPdf("5,00"));
            Assert.Equal((65m, 2), ((await o2.Hucre("4101")).Tutar, (await o2.Hucre("4101")).Ekler.Count));
        }

        /// <summary>SGK'nın çizelgede sütunu yok; fiş çizelgedeki hiçbir hücreyi değiştirmez.</summary>
        [Fact]
        public async Task Sgk_beyan_cizelgesini_degistirmez()
        {
            Assert.Null(BeyanCizelgesiKurucu.GibKolonu("SGK"));
            var o = new Ortam();
            async Task<string> Cizelge() => System.Text.Json.JsonSerializer.Serialize((await o.Cizelge().CizelgeAsync(2026, 11)).Satirlar);
            var once = await Cizelge();
            await o.YukleSgk(1, 1, SgkPdf("60,00"));
            Assert.Equal(once, await Cizelge());
        }

        private static byte[] Kdv(string tutar, string vkn = Vkn, string donem = Donem) => Pdf(Fis(vkn, "0015", tutar, donem, Satir("0015", "KDV", tutar)));
        private static ClaimsPrincipal Kisi(string tn = "500") => new(new ClaimsIdentity(new Claim[] { new("sub", "42"), new("tn", tn) }, "Test"));

        [Theory]
        [InlineData("KDV1", "0015")]
        [InlineData("KDV2", "4017")]
        [InlineData("DAMGA", "0040")]
        [InlineData("KGECICI", "0033")]
        [InlineData("KURUMLAR", "0010")]
        public async Task Belge_yuklenince_kayit_acilir(string tur, string kod)
        {
            var o = new Ortam();
            await o.Beyan(tur, Pdf(Fis(Vkn, kod, "1.250,75", Donem, Satir(kod, "VERGI", "1.250,75"))));

            var d = Assert.Single(o.Kayitlar());
            Assert.Equal((1, 2026, 11, 1250.75m, new DateTime(2026, 12, 28)), (d.FirmaId!.Value, d.Year, d.Month, d.Amount, d.DueDate));
            Assert.Equal((DeclarationStatus.Approved, PaymentStatus.Pending), (d.DeclarationStatus, d.PaymentStatus));
            var h = await o.Hucre(kod);
            Assert.Equal((BeyannameHucreDurum.Onaylandi, 1250.75m), (h.Durum, h.Tutar));
            Assert.Equal(new[] { BeyannameEkTuru.Tahakkuk, BeyannameEkTuru.Beyanname }, h.Ekler.Select(e => e.Tur));
            Assert.All(h.Ekler, e => Assert.NotNull(e.BelgeId));
            Assert.Empty(h.Uyarilar);
            using var db = o.Db();
            Assert.Equal(2, db.BelgeIcerikleri.Count());   // PDF kopyalanmadı
            Assert.Equal(BeyannameHucreDurum.Yok, (await o.Hucre(kod, firma: 2)).Durum);
        }

        [Fact]
        public async Task Kdv1_hucresi_fisin_odenecek_toplamidir()
        {
            var o = new Ortam();
            await o.Beyan("KDV1", Pdf(Fis(Vkn, "0015", "791,00", Donem, Satir("0015", "KDV", "0,00"), Satir("1048", "5035", "791,00"))));
            var h = await o.Hucre("0015");
            Assert.Equal(791m, h.Tutar);
            Assert.Equal("Tahakkuk: 0015 (KDV) 0,00 ₺ + 1048 (5035) 791,00 ₺.", h.Kayitlar[0].GibAciklama);
        }

        /// <summary>1048 iki fişte de var ama ayrı borçtur; her fişin her satırı aylık toplama bir kez girer.</summary>
        [Fact]
        public async Task Aylik_toplam_fislerin_toplamidir_hicbir_kod_iki_kez_sayilmaz()
        {
            var o = new Ortam();
            var muh = new[] { Satir("0003", "STPJ", "100,00"), Satir("0095", "UCRT", "50,00"), Satir("1046", "TDMG", "10,00"), Satir("1048", "5035", "3,00") };
            await o.Beyan("KDV1", Pdf(Fis(Vkn, "0015", "791,00", Donem, Satir("0015", "KDV", "0,00"), Satir("1048", "5035", "791,00"))));
            await o.Beyan("MUHSGK", Pdf(Fis(Vkn, "0003", "163,00", Donem, muh)));
            await o.Beyan("DAMGA", Pdf(Fis(Vkn, "0040", "7,00", Donem, Satir("0040", "DVER", "7,00"))));
            async Task Denetle(decimal toplam)
            {
                var ozet = await new BeyannameOzetService(o.Db()).GetAsync(2026, 11);
                Assert.Equal((toplam, toplam, toplam), (ozet.ToplamTutar, ozet.Satirlar.Single(s => s.FirmaId == 1).ToplamTutar, ozet.KolonToplamlari.Sum(k => k.ToplamTutar)));
                Assert.Equal(toplam, Assert.Single(await new DeclarationQueryService(o.Db()).GetMonthlySummaryAsync(2026, 11)).TotalAmount);
            }
            await Denetle(791 + 163 + 7);
            Assert.Equal((113m, 50m), ((await o.Hucre("0003")).Tutar, (await o.Hucre("0095")).Tutar));

            // Aynı belgeler yeniden işlense de, düzeltme gelse de yalnız geçerli fiş sayılır.
            using (var db = o.Db()) await o.Takip().UygulaAsync(Kisi(), db.IndirilenBelgeler.Select(b => b.Id).ToList(), default);
            await Denetle(961);
            await o.Beyan("MUHSGK", Pdf(Fis(Vkn, "0003", "173,00", Donem, muh.Skip(1).Prepend(Satir("0003", "STPJ", "110,00")).ToArray())), gun: 1);
            await Denetle(971);
        }

        [Fact]
        public async Task Kendi_kaydi_olan_kod_ana_hucreye_eklenmez()
        {
            var o = new Ortam();
            using (var db = o.Db())
            {
                db.BeyannameTurleri.Add(new() { Kod = "1046", Deger = "1046 DAMGA", Ad = "Damga", Sira = 99, Aktif = false });   // kapatılmış eski tür
                db.SaveChanges();
            }
            o.Elle(d => (d.DeclarationType, d.Amount) = ("1046 DAMGA", 10));
            o.Elle(d => (d.DeclarationType, d.Amount) = ("4101 SGK", 5));
            await o.Beyan("MUHSGK", Pdf(Fis(Vkn, "0003", "118,00", Donem, Satir("0003", "STPJ", "100,00"), Satir("1046", "TDMG", "10,00"), Satir("1048", "5035", "3,00"), Satir("4101", "SGK", "5,00"))));
            Assert.Equal(118m, o.Kayitlar().Sum(d => d.Amount));
            Assert.Equal(103m, o.Kayitlar().Single(d => d.DeclarationType.StartsWith("0003")).Amount);
        }

        [Fact]
        public async Task Fiste_0003_yoksa_kalan_kodlar_yine_muhtasar_hucresinde()
        {
            var o = new Ortam();
            await o.Beyan("MUHSGK", Pdf(Fis(Vkn, "0003", "60,00", Donem, Satir("0095", "UCRT", "50,00"), Satir("1046", "TDMG", "10,00"))));
            Assert.Equal((10m, 50m), ((await o.Hucre("0003")).Tutar, (await o.Hucre("0095")).Tutar));
        }

        [Fact]
        public async Task Muhsgk_fisteki_sutunlara_dagilir_kalani_ana_hucrede()
        {
            var o = new Ortam();
            await o.Beyan("MUHSGK", Pdf(Fis(Vkn, "0003", "165,00", Donem, Satir("0003", "STPJ", "100,00"), Satir("0095", "UCRT", "50,00"), Satir("1046", "TDMG", "10,00"), Satir("4101", "SGK", "5,00"))));
            Assert.Equal(110m, (await o.Hucre("0003")).Tutar);   // 4101 stopaja eklenmez
            Assert.Equal(50m, (await o.Hucre("0095")).Tutar);
            foreach (var bos in new[] { "4101", "0040" }) Assert.Equal(BeyannameHucreDurum.Yok, (await o.Hucre(bos)).Durum);
            Assert.Equal("Tahakkuk: 0003 (STPJ) 100,00 ₺ + 1046 (TDMG) 10,00 ₺. Ayrı hücrede: 0095 (UCRT) 50,00 ₺. Eklenmedi, SGK sütununa ait: 4101 (SGK) 5,00 ₺.", (await o.Hucre("0003")).Kayitlar[0].GibAciklama);
        }

        [Fact]
        public async Task Muhsgk_fisinde_olmayan_kod_doldurulmaz()
        {
            var o = new Ortam();
            await o.Beyan("MUHSGK", Pdf(Fis(Vkn, "0003", "100,00", Donem, Satir("0003", "STPJ", "100,00"))));
            Assert.Equal(BeyannameHucreDurum.Yok, (await o.Hucre("0095")).Durum);
        }

        [Fact]
        public async Task Okunamayan_tutar_sifir_degil_bostur()
        {
            var o = new Ortam();
            await o.Beyan("KDV1", Pdf(Fis(Vkn, "0015", "9,00", Donem, Satir("0015", "KDV", "8,00"))));
            var h = await o.Hucre("0015");
            Assert.Equal((BeyannameHucreDurum.Onaylandi, "tutar tutmuyor", false), (h.Durum, h.TutarBos, h.TutarVar));
            Assert.True(h.Kayitlar[0].VadeBos);
            Assert.Contains("toplamla tutmuyor", h.Kayitlar[0].GibAciklama);
            Assert.Empty(h.Uyarilar);

            var o3 = new Ortam();
            await o3.Beyan("KDV1", Pdf(new[] { "TAHAKKUK FISI" }));
            Assert.Equal("tutar okunamadı", (await o3.Hucre("0015")).TutarBos);

            // Fişte sıfır okunması boş değildir.
            var o2 = new Ortam();
            await o2.Beyan("KDV1", Kdv("0,00"));
            var h2 = await o2.Hucre("0015");
            Assert.Equal((null, true, 0m), (h2.TutarBos, h2.TutarVar, h2.Tutar));
        }

        [Fact]
        public async Task Elle_girilen_tutar_not_ve_odendi_ezilmez_fark_soylenir()
        {
            var o = new Ortam();
            o.Elle(d => { d.PaymentStatus = PaymentStatus.Paid; d.PaymentDate = new(2026, 12, 20); d.DeclarationType = "0015 KDV1"; });
            await o.Beyan("KDV1", Kdv("750,00"));
            var d = Assert.Single(o.Kayitlar());
            Assert.Equal((500m, "elle not", PaymentStatus.Paid, DeclarationStatus.Approved), (d.Amount, d.Note, d.PaymentStatus, d.DeclarationStatus));
            var h = await o.Hucre("0015");
            Assert.Equal("Tahakkukta tutar 750,00 ₺, kayıtta 500,00 ₺.", Assert.Single(h.Uyarilar));
            Assert.Equal(2, h.Ekler.Count);
            var takip = Assert.Single(await new DeclarationQueryService(o.Db()).GetMonthlySummaryAsync(2026, 11));
            Assert.Single(takip.Declarations[0].GibUyarilari);
        }

        [Fact]
        public async Task Ayni_belge_ikinci_kez_kayit_acmaz()
        {
            var o = new Ortam();
            await o.Beyan("KDV1", Kdv("10,00"));
            Assert.False(await o.Yukle("KDV1", true, Kdv("10,00")));
            using var db = o.Db();
            var idler = db.IndirilenBelgeler.Select(b => b.Id).ToList();
            await o.Takip().UygulaAsync(Kisi(), idler, default);
            Assert.Single(o.Kayitlar());
            Assert.Equal(2, db.TakipBelgeleri.Count());
        }

        [Fact]
        public async Task Duzeltmede_son_yuklenen_gecerli_eskisi_gecmiste()
        {
            var o = new Ortam();
            await o.Beyan("KDV1", Kdv("30,00"), gun: 3);
            await o.Beyan("KDV1", Kdv("10,00"));            // eskisi sonra gelse de geçerli olmaz
            Assert.Equal(30m, Assert.Single(o.Kayitlar()).Amount);
            await o.Beyan("KDV1", Kdv("40,00"), gun: 5);
            var d = Assert.Single(o.Kayitlar());
            Assert.Equal(40m, d.Amount);
            var ekler = await new BeyannameEkService(o.Db()).GetAsync(d.Id);
            Assert.Equal((2, 4), (ekler.Count(e => e.Gecerli), ekler.Count(e => !e.Gecerli)));
            Assert.All(ekler.Where(e => e.Gecerli), e => Assert.Equal(Ilk.AddDays(5), e.CreatedAt));
            Assert.Equal(2, (await o.Hucre("0015")).Ekler.Count);
        }

        [Fact]
        public async Task Odenmis_kaydin_tutarini_duzeltme_degistirmez()
        {
            var o = new Ortam();
            await o.Beyan("KDV1", Kdv("10,00"));
            using (var db = o.Db()) { db.Declarations.Single().PaymentStatus = PaymentStatus.Paid; db.SaveChanges(); }
            await o.Beyan("KDV1", Kdv("25,00"), gun: 2);
            Assert.Equal((10m, PaymentStatus.Paid), (o.Kayitlar()[0].Amount, o.Kayitlar()[0].PaymentStatus));
            Assert.Contains("25,00", Assert.Single((await o.Hucre("0015")).Uyarilar));
        }

        [Fact]
        public async Task Muhsgk_duzeltmesinde_kalkan_kod_eski_tutarla_kalmaz()
        {
            var o = new Ortam();
            await o.Beyan("MUHSGK", Pdf(Fis(Vkn, "0003", "150,00", Donem, Satir("0003", "STPJ", "100,00"), Satir("0095", "UCRT", "50,00"))));
            await o.Beyan("MUHSGK", Pdf(Fis(Vkn, "0003", "120,00", Donem, Satir("0003", "STPJ", "120,00"))), gun: 1);
            Assert.Equal(120m, (await o.Hucre("0003")).Tutar);
            var h = await o.Hucre("0095");
            Assert.Equal((0m, "tutar okunamadı"), (h.Tutar, h.TutarBos));
            Assert.Contains("0095 satırı yok", h.Kayitlar[0].GibAciklama);
        }

        [Fact]
        public async Task Iki_sube_birbirinin_duzeltmesi_degildir()
        {
            var o = new Ortam();
            await o.Beyan("DAMGA", Pdf(Fis(Vkn, "0040", "10,00", Donem, Satir("0040", "DVER", "10,00"))));
            await o.Beyan("DAMGA", Pdf(Fis(Vkn, "0040", "7,00", Donem, Satir("0040", "DVER", "7,00"))), gun: 1, sube: "2");
            Assert.Equal(17m, Assert.Single(o.Kayitlar()).Amount);
            Assert.Equal(4, (await o.Hucre("0040")).Ekler.Count);
        }

        [Fact]
        public async Task Eslesmeyen_belge_saklanir_ama_baglanmaz()
        {
            var o = new Ortam();
            await o.Yukle("KDV1", true, Kdv("1,00", vkn: "9990000013"));
            await o.Yukle("KDV2", true, Kdv("1,00", donem: "10/2026-10/2026"));
            await o.Yukle("GGECICI", true, Kdv("1,00"));
            Assert.Empty(o.Kayitlar());
            var r = await o.Takip().OnizleAsync(Kisi(), default);
            Assert.Equal(3, r.Islemler.Count);
            Assert.All(r.Islemler, i => Assert.NotNull(i.Engel));
        }

        [Fact]
        public async Task Hucrede_birden_cok_elle_kayit_varsa_tahmin_edilmez()
        {
            var o = new Ortam();
            o.Elle(_ => { }); o.Elle(d => d.Amount = 600);
            await o.Beyan("KDV1", Kdv("1,00"));
            Assert.Equal(new[] { 500m, 600m }, o.Kayitlar().Select(d => d.Amount));
            Assert.Contains("2 kayıt var", Assert.Single((await o.Takip().OnizleAsync(Kisi(), default)).Islemler).Engel);
        }

        [Fact]
        public async Task Takibe_isle_once_listeler_onayla_uygular()
        {
            var o = new Ortam();
            o.EskiBelge("KDV1", false, Byn); o.EskiBelge("KDV1", true, Kdv("12,00"));
            var onizleme = await o.Takip().OnizleAsync(Kisi(), default);
            Assert.Empty(o.Kayitlar());
            var i = Assert.Single(onizleme.Islemler);
            Assert.Equal(("Bir", (string?)null, 12m, "Yeni kayıt"), (i.Firma, i.Engel, i.Hedefler[0].Tutar!.Value, i.Hedefler[0].Yapilacak));

            var sonuc = await o.Takip().UygulaAsync(Kisi(), i.BelgeIdler, default);
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(onizleme), System.Text.Json.JsonSerializer.Serialize(sonuc));
            Assert.Equal(12m, Assert.Single(o.Kayitlar()).Amount);
            Assert.Empty((await o.Takip().OnizleAsync(Kisi(), default)).Islemler);

            Assert.Equal(403, (await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Takip().OnizleAsync(Kisi("201"), default))).Kod);
            Assert.Equal(403, (await Assert.ThrowsAsync<IndirmeKuralHatasi>(() => o.Takip().UygulaAsync(Kisi("201"), i.BelgeIdler, default))).Kod);
        }

        [Fact]
        public async Task Kullanicinin_degistirdigi_tutar_artik_elledir_ve_kayit_tasinamaz()
        {
            var o = new Ortam();
            await o.Beyan("KDV1", Pdf(new[] { "TAHAKKUK FISI" }));
            var id = o.Kayitlar()[0].Id;
            UpdateDeclarationRequest Istek(decimal? tutar, int ay = 11) => new() { FirmaId = 1, DeclarationType = "0015 KDV-1", Year = 2026, Month = ay, Amount = tutar, Note = "n", DeclarationStatus = DeclarationStatus.Approved };

            await new DeclarationCommandService(o.Db()).UpdateAsync(id, Istek(null));      // yalnız not
            Assert.Equal(("n", AlanKaynagi.Bos), (o.Kayitlar()[0].Note, o.Kayitlar()[0].TutarKaynagi));
            await Assert.ThrowsAsync<BeyannameKuralException>(() => new DeclarationCommandService(o.Db()).UpdateAsync(id, Istek(null, ay: 10)));
            await new DeclarationCommandService(o.Db()).UpdateAsync(id, Istek(99));
            await Assert.ThrowsAsync<BeyannameKuralException>(() => new DeclarationCommandService(o.Db()).UpdateAsync(id, Istek(null)));

            await o.Beyan("KDV1", Kdv("40,00"), gun: 1);
            var d = Assert.Single(o.Kayitlar());
            Assert.Equal((99m, AlanKaynagi.Elle), (d.Amount, d.TutarKaynagi));
            Assert.Equal((new DateTime(2026, 12, 28), AlanKaynagi.Gib), (d.DueDate, d.VadeKaynagi));   // vade boştu, doldu
        }

        [Fact]
        public async Task Cizelge_gibden_verildi_olur_elle_isaret_ezilmez()
        {
            var o = new Ortam();
            DurumKaydetDto Isaret(string kod, BeyanDurumu d) => new() { FirmaId = 1, Yil = 2026, Ay = 11, BeyanKodu = kod, Durum = d };
            await o.Cizelge().DurumKaydetAsync(Isaret(BeyanKolonlari.Damga, BeyanDurumu.Problem));
            foreach (var tur in new[] { "KDV1", "KDV2", "MUHSGK", "DAMGA" }) await o.Yukle(tur, false, Byn);

            foreach (var kod in new[] { BeyanKolonlari.Kdv1, BeyanKolonlari.Kdv2, BeyanKolonlari.Muhtasar1003A })
            {
                var h = await o.Kutu(kod);
                Assert.Equal((true, BeyanDurumu.Verildi, Ilk, false), (h.Var, h.Durum, h.GibYukleme!.Value, h.GibFarki));
            }
            var damga = await o.Kutu(BeyanKolonlari.Damga);
            Assert.Equal((BeyanDurumu.Problem, true), (damga.Durum, damga.GibFarki));

            // Belgesi olmayan firma "verilmedi" değil, bekliyor.
            var bos = await o.Kutu(BeyanKolonlari.Kdv1, firma: 2);
            Assert.Equal((BeyanDurumu.Bekliyor, null), (bos.Durum, bos.GibYukleme));

            // Kullanıcı GİB hücresini boşa çevirebilir; Verildi'ye dönünce kayıt kalmaz.
            await o.Cizelge().DurumKaydetAsync(Isaret(BeyanKolonlari.Kdv1, BeyanDurumu.Bekliyor));
            Assert.Equal((BeyanDurumu.Bekliyor, true), ((await o.Kutu(BeyanKolonlari.Kdv1)).Durum, (await o.Kutu(BeyanKolonlari.Kdv1)).GibFarki));
            await o.Cizelge().DurumKaydetAsync(Isaret(BeyanKolonlari.Kdv1, BeyanDurumu.Verildi));
            using var db = o.Db();
            Assert.Equal(BeyanKolonlari.Damga, Assert.Single(db.BeyanDurumlari).BeyanKodu);
        }
    }
}
