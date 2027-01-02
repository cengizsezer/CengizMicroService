using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using CatalogService.Api.Features.Payroll.Acik;
using CatalogService.Api.Features.Payroll.Configuration;
using CatalogService.Api.Features.Payroll.Controllers;
using CatalogService.Api.Features.Payroll.Parametreler;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using CatalogService.UnitTests.Muhasebe;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;
using static CatalogService.Api.Features.Payroll.Parametreler.BordroGirisSonucu;

namespace CatalogService.UnitTests.Payroll
{
    public class BordroParametreEkraniTests
    {
        private sealed class Saat : TimeProvider
        {
            public DateTimeOffset An = new(2027, 1, 2, 9, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => An;
            public void Ilerle(double dakika) => An = An.AddMinutes(dakika);
        }

        // Uydurma şifreler; özetler testte üretilir.
        private const string SifreC = "deneme-sifre-c", SifreM = "deneme-sifre-m", Ip = "85.100.1.2";
        private static readonly string OzetC = BordroSifreOzeti.Uret(SifreC, tekrar: 100_000);
        private static readonly string OzetM = BordroSifreOzeti.Uret(SifreM, tekrar: 100_000);

        private readonly Saat _saat = new();
        private readonly string _ad = $"bordro-parametre-{Guid.NewGuid():N}";

        private CatalogContext Db() => new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(_ad).Options, new FixedTenantAccessor("500"));
        private BordroParametreServisi Servis(CatalogContext db) => new(db, KodBordroParametreKaynagi.Ornek, _saat);

        private static IConfiguration Ayar(string? c, string? m) => new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["BordroKilit:CengizOzeti"] = c, ["BordroKilit:MudurOzeti"] = m }).Build();
        private BordroKilidi Kilit() => new(Ayar(OzetC, OzetM), _saat, NullLogger<BordroKilidi>.Instance);

        private async Task<BordroParametreDto> Kaydet(string kisi, params (string Anahtar, decimal? Deger, int Surum)[] s)
        {
            await using var db = Db();
            return await Servis(db).KaydetAsync(2027, new() { Satirlar = s.Select(x => new BordroKaydetSatirDto { Anahtar = x.Anahtar, Deger = x.Deger, Surum = x.Surum }).ToList() }, kisi);
        }

        private async Task<BordroParametreDto> Dogrula(string kisi, string anahtar, int surum, bool isaret = true)
        {
            await using var db = Db();
            return await Servis(db).DogrulaAsync(2027, new() { Anahtar = anahtar, Surum = surum, Dogrulandi = isaret }, kisi);
        }

        private static BordroParametreSatirDto Satir(BordroParametreDto d, string a) => d.Satirlar.Single(x => x.Anahtar == a);

        // ---------------- 85 alan ----------------

        [Fact]
        public async Task Ekran_2026da_hesabin_okudugu_85_degeri_gosterir()
        {
            await using var db = Db();
            var d = await Servis(db).GetirAsync(2026, null);
            var hesap = KodBordroParametreKaynagi.Ornek.Bul(2026)!; // hesap işleyicilerinin varsayılan kaynağı
            Assert.Equal((85, 85, false), (d.Toplam, d.Girilen, d.Taslak));
            Assert.Equal(hesap.Degerler.OrderBy(x => x.Key), d.Satirlar.ToDictionary(x => x.Anahtar, x => x.Deger!.Value).OrderBy(x => x.Key));
            Assert.Contains("Kontrol edilecek", Satir(d, "bey").Not);
            Assert.Equal(5300000m, Satir(d, "bey").Deger);
        }

        [Fact]
        public async Task Yil_2027_bos_acilir_yaninda_2026_durur()
        {
            await using var db = Db();
            var d = await Servis(db).GetirAsync(2027, null);
            Assert.Equal((85, 0, true, 2026), (d.Toplam, d.Girilen, d.Taslak, d.OncekiYil!.Value));
            Assert.All(d.Satirlar, x => { Assert.Null(x.Deger); Assert.NotNull(x.Onceki); });
            Assert.Empty(db.BordroParametreDegerleri);
        }

        [Fact]
        public async Task Hepsi_2026_degerleriyle_girilebilir_ama_hesap_2027yi_yine_acmaz()
        {
            var set = KodBordroParametreleri.Tumu[2026];
            var d = await Kaydet("Cengiz", set.Degerler.Where(x => !Turizm.Contains(x.Key)).Select(x => (x.Key, (decimal?)x.Value, 0)).ToArray());
            Assert.Equal(81, d.Girilen);
            d = await Gonder("Cengiz", Turizm.Select(a => new BordroKaydetSatirDto { Anahtar = a, Deger = set.Bul(a), Dayanak = "uydurma karar" }).ToArray());
            Assert.Equal(85, d.Girilen);
            Assert.Null(KodBordroParametreKaynagi.Ornek.Bul(2027));
            await using var db = Db();
            Assert.False(Servis(db).Yillar().Single(x => x.Yil == 2027).Hesap);
        }

        // ---------------- kayıt, geçmiş, doğrulama ----------------

        [Fact]
        public async Task Kayit_gecmise_yazilir_gecmis_silinemez()
        {
            await Kaydet("Cengiz", ("au", 42966m, 0));
            _saat.Ilerle(5);
            await Kaydet("Müdür", ("au", 42966.50m, 1));
            await using var db = Db();
            var g = await Servis(db).GecmisAsync(2027);
            Assert.Equal(new[] { ((decimal?)42966m, (decimal?)42966.50m, "Müdür"), (null, 42966m, "Cengiz") }, g.Select(x => (x.Eski, x.Yeni, x.Kisi)));
            Assert.Equal(_saat.An.UtcDateTime, g[0].Zaman);

            db.BordroParametreGecmisi.Remove(db.BordroParametreGecmisi.First());
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();
            db.BordroParametreGecmisi.First().Kisi = "x";
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }

        [Fact]
        public async Task Kendi_girdigini_dogrulayamaz_deger_degisince_isaret_kalkar()
        {
            await Kaydet("Cengiz", ("au", 42966m, 0));
            Assert.Equal(403, (await Assert.ThrowsAsync<BordroParametreHatasi>(() => Dogrula("Cengiz", "au", 1))).Durum);

            var d = Satir(await Dogrula("Müdür", "au", 1), "au");
            Assert.Equal((true, "Müdür", _saat.An.UtcDateTime), (d.Dogrulandi, d.Dogrulayan, d.DogrulamaZamani!.Value));

            // Yalnız dayanak değişirse işaret ve giren kişi kalır: dayanak yazarak "giren" üstlenilemez.
            await using (var db = Db())
                d = Satir(await Servis(db).KaydetAsync(2027, new() { Satirlar = { new() { Anahtar = "au", Deger = 42966m, Dayanak = "RG 1", Surum = 2 } } }, "Müdür"), "au");
            Assert.Equal((true, "Cengiz", "RG 1"), (d.Dogrulandi, d.Giren, d.Dayanak));

            d = Satir(await Kaydet("Müdür", ("au", 43000m, 3)), "au");
            Assert.Equal((false, null, "Müdür"), (d.Dogrulandi, d.Dogrulayan, d.Giren));
            Assert.Equal(403, (await Assert.ThrowsAsync<BordroParametreHatasi>(() => Dogrula("Müdür", "au", 4))).Durum);
        }

        [Fact]
        public async Task Eszamanli_kayitta_ikinci_kayit_reddedilir()
        {
            await Kaydet("Cengiz", ("au", 42966m, 0));
            await Kaydet("Cengiz", ("au", 43000m, 1));
            // Eski sürümü gören ekran: ne au ne yanındaki değer yazılır.
            Assert.Equal(409, (await Assert.ThrowsAsync<BordroParametreHatasi>(() => Kaydet("Müdür", ("bes", 3m, 0), ("au", 50000m, 1)))).Durum);
            // Doğrulama da gördüğü değere yapılır.
            Assert.Equal(409, (await Assert.ThrowsAsync<BordroParametreHatasi>(() => Dogrula("Müdür", "au", 1))).Durum);
            await using var db = Db();
            var d = await Servis(db).GetirAsync(2027, null);
            Assert.Equal((43000m, 1), (Satir(d, "au").Deger!.Value, d.Girilen));
            Assert.Equal(2, db.BordroParametreGecmisi.Count());

            // Okuma ile yazma arasına giren kayıt: veritabanındaki sürüm denetimi yakalar.
            await using var iki = Db();
            var k = iki.BordroParametreDegerleri.Single();
            await Kaydet("Cengiz", ("au", 44000m, 2));
            k.Deger = 1m; k.Surum++;
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => iki.SaveChangesAsync());
        }

        [Theory]
        [InlineData("au", 0)]        // sıfır asgari ücret
        [InlineData("au", -1)]
        [InlineData("au", 42966.005)] // 3 hane
        [InlineData("au", 4296600)]  // virgül unutulmuş
        [InlineData("sgkI", 140)]
        [InlineData("sgkI", 0.14)]   // oran çarpan olarak yazılmış
        [InlineData("a05510", 2)]
        [InlineData("turB", 13)]
        [InlineData("kat", 0)]
        [InlineData("d1", 500000)]   // 2. dilimden büyük
        [InlineData("o2", 15)]       // 1. dilim oranıyla aynı
        public async Task Mantiksiz_deger_kaydedilmez(string anahtar, double deger)
        {
            await Kaydet("Cengiz", ("d2", 450000m, 0), ("o1", 15m, 0));
            var h = await Assert.ThrowsAsync<BordroParametreHatasi>(() => Kaydet("Cengiz", ("bes", 3m, 0), (anahtar, (decimal)deger, 0)));
            Assert.Equal((400, anahtar), (h.Durum, h.Anahtar));
            await using var db = Db();
            Assert.Equal(2, db.BordroParametreDegerleri.Count());
        }

        [Theory]
        [InlineData(2026, 403)]
        [InlineData(2028, 404)]
        public async Task Yalniz_2027ye_yazilir(int yil, int durum)
        {
            await using var db = Db();
            var h = await Assert.ThrowsAsync<BordroParametreHatasi>(() => Servis(db).KaydetAsync(yil, new() { Satirlar = { new() { Anahtar = "au", Deger = 42966m } } }, "Cengiz"));
            Assert.Equal(durum, h.Durum);
        }

        // ---------------- 2026 ile devam ----------------

        private static readonly string[] Turizm = { "aTURIZM", "tur", "turB", "turS" };
        private const BordroDegerDurumu Yeni = BordroDegerDurumu.Yeni, Devam = BordroDegerDurumu.Devam, Gecici = BordroDegerDurumu.Gecici;

        private async Task<BordroParametreDto> Gonder(string kisi, params BordroKaydetSatirDto[] s)
        {
            await using var db = Db();
            return await Servis(db).KaydetAsync(2027, new() { Satirlar = s.ToList() }, kisi);
        }

        private static BordroKaydetSatirDto Satiri(string a, decimal? deger, BordroDegerDurumu? durum, int surum = 0, string? dayanak = null) =>
            new() { Anahtar = a, Deger = deger, Durum = durum, Surum = surum, Dayanak = dayanak };

        [Fact]
        public async Task Devam_ve_gecici_durumuyla_gecmise_yazilir_hesap_2027yi_acmaz()
        {
            var d = await Gonder("Cengiz", Satiri("sgkI", 14m, Devam), Satiri("au", 33030m, Gecici), Satiri("bes", 4m, null));
            Assert.Equal((Devam, Gecici, Yeni), (Satir(d, "sgkI").Durum, Satir(d, "au").Durum, Satir(d, "bes").Durum));
            Assert.Equal((true, false), (Satir(d, "au").HerYilBelirlenir, Satir(d, "sgkI").HerYilBelirlenir));
            await using var db = Db();
            var g = await Servis(db).GecmisAsync(2027);
            Assert.Contains(g, x => x is { Islem: BordroParametreIslemi.Girildi, Durum: BordroDegerDurumu.Gecici, Yeni: 33030m, Kisi: "Cengiz" } && x.Zaman == _saat.An.UtcDateTime);
            Assert.Null(KodBordroParametreKaynagi.Ornek.Bul(2027));
        }

        [Fact]
        public async Task Devam_2026dan_farkli_degerle_kaydedilmez_elle_girileni_ezmez()
        {
            await Gonder("Cengiz", Satiri("au", 42966m, null));
            foreach (var (s, a) in new[] { (Satiri("sgkI", 15m, Devam), "sgkI"), (Satiri("au", 33030m, Gecici, 1), "au"), (Satiri("bes", 3m, (BordroDegerDurumu)9), "bes") })
            {
                var h = await Assert.ThrowsAsync<BordroParametreHatasi>(() => Gonder("Müdür", Satiri("gss", 7.5m, Devam), s));
                Assert.Equal((400, a), (h.Durum, h.Anahtar));
            }
            await using var db = Db();
            Assert.Equal(42966m, db.BordroParametreDegerleri.Single().Deger); // yanındaki gss de yazılmadı
        }

        [Fact]
        public async Task Tasinan_deger_de_dogrulanir_durum_degisince_isaret_kalkar()
        {
            await Gonder("Cengiz", Satiri("au", 33030m, Gecici));
            Assert.Equal(403, (await Assert.ThrowsAsync<BordroParametreHatasi>(() => Dogrula("Cengiz", "au", 1))).Durum);
            Assert.True(Satir(await Dogrula("Müdür", "au", 1), "au").Dogrulandi);

            // Yalnız dayanak: durum ve işaret kalır.
            var d = Satir(await Gonder("Müdür", Satiri("au", 33030m, null, 2, "RG 1")), "au");
            Assert.Equal((true, Gecici, "Cengiz"), (d.Dogrulandi, d.Durum, d.Giren));

            // Geçici → kesin: yeni bir iddia, işaret kalkar; iddia sahibi doğrulayamaz.
            d = Satir(await Gonder("Müdür", Satiri("au", 33030m, Devam, 3, "RG 1")), "au");
            Assert.Equal((false, Devam, "Müdür"), (d.Dogrulandi, d.Durum, d.Giren));
            Assert.Equal(403, (await Assert.ThrowsAsync<BordroParametreHatasi>(() => Dogrula("Müdür", "au", 4))).Durum);
            await using (var db = Db()) Assert.Equal(BordroParametreIslemi.DurumDegisti, (await Servis(db).GecmisAsync(2027))[0].Islem);

            // Yeni değer yazılınca ve boşaltılınca durum Yeni'ye döner.
            Assert.Equal(Yeni, Satir(await Gonder("Müdür", Satiri("au", 42966m, null, 4)), "au").Durum);
            Assert.Equal((Yeni, null), (Satir(await Gonder("Müdür", Satiri("au", null, Devam, 5)), "au") is var s ? (s.Durum, s.Deger) : default));
        }

        [Fact]
        public async Task Suresi_biten_kural_dayanaksiz_kaydedilmez()
        {
            await using (var db = Db())
            {
                var d = await Servis(db).GetirAsync(2027, null);
                // Liste mevzuattan: 06111 (4447 geçici 10) 7599 m.3 ile 2028'e uzadı, burada olmamalı.
                Assert.Equal(Turizm, d.Satirlar.Where(x => x.SuresiBitti is not null).Select(x => x.Anahtar));
                Assert.All((await Servis(db).GetirAsync(2026, null)).Satirlar, x => Assert.Null(x.SuresiBitti));
            }
            foreach (var durum in new BordroDegerDurumu?[] { null, Devam, Gecici })
            {
                var h = await Assert.ThrowsAsync<BordroParametreHatasi>(() => Gonder("Cengiz", Satiri("tur", 116.67m, durum, 0, " ")));
                Assert.Equal((400, "tur"), (h.Durum, h.Anahtar));
                Assert.Contains("yeni dayanak gerekir", h.Message);
            }
            Assert.Equal(Devam, Satir(await Gonder("Cengiz", Satiri("tur", 116.67m, Devam, 0, "uydurma karar")), "tur").Durum);
            // Dayanak sonradan da silinemez; değer boşaltılabilir.
            await Assert.ThrowsAsync<BordroParametreHatasi>(() => Gonder("Cengiz", Satiri("tur", 116.67m, null, 1)));
            Assert.Null(Satir(await Gonder("Cengiz", Satiri("tur", null, null, 1)), "tur").Deger);
        }

        [Fact]
        public void Suresi_biten_alanlar_kural_tablosundaki_son_ayla_tutar()
        {
            var t = PayrollTesvikKurallari.Bul("TURIZM", KodBordroParametreleri.Tumu[2026])!;
            Assert.Equal((2026, 12), t.DestekBitis!.Value);
            Assert.All(BordroParametreAlanlari.Tumu.Where(x => x.SonYil is not null), x => Assert.NotNull(x.Bitis));
            Assert.All(BordroParametreAlanlari.HerYilBelirlenen, x => Assert.NotNull(BordroParametreAlanlari.Bul(x)));
        }

        // ---------------- kilit ----------------

        [Fact]
        public void Ozet_betigiyle_sunucu_ayni_hesabi_yapar()
        {
            // araclar/bordro-sifre-ozeti.ps1'in "Deneme-şifresi-1" (uydurma) için ürettiği satır.
            const string betik = "v1-600000-c0d4fee139d1b551d0a3ad2b27322c4a-a7757676f9473e90ba844b44c8e604b2d3b57e600e1cf8f7c31a10d295a275e0";
            Assert.True(BordroSifreOzeti.Dogrula("Deneme-şifresi-1", betik));
            Assert.False(BordroSifreOzeti.Dogrula("Deneme-sifresi-1", betik));
            Assert.Matches("^[A-Za-z0-9_-]+$", betik); // Jenkins .env denetimi
            foreach (var bozuk in new[] { null, "", "duz-sifre", "v1-10-00-00", "v2" + betik[2..] }) Assert.False(BordroSifreOzeti.Gecerli(bozuk));
        }

        [Fact]
        public void On_dakika_islemsizlikte_ve_kapatinca_kilitlenir()
        {
            var k = Kilit();
            var j = k.Ac("cengiz", SifreC, Ip).Oturum!.Anahtar;
            _saat.Ilerle(9); Assert.Equal("Cengiz", k.Kim(j));
            _saat.Ilerle(9); Assert.Equal("Cengiz", k.Kim(j, uzat: false)); // okuma uzatmaz
            _saat.Ilerle(1); Assert.Null(k.Kim(j));

            j = k.Ac("MÜDÜR", SifreM, Ip).Oturum!.Anahtar;
            Assert.Equal("Müdür", k.Kim(j));
            k.Kapat(j);
            Assert.Null(k.Kim(j));
            Assert.Null(k.Kim("uydurma"));

            // Hiç boş kalmasa da en çok 8 saat.
            j = k.Ac("Cengiz", SifreC, Ip).Oturum!.Anahtar;
            for (var i = 0; i < 59; i++) { _saat.Ilerle(8); Assert.NotNull(k.Kim(j)); }
            _saat.Ilerle(8); Assert.Null(k.Kim(j));
        }

        [Fact]
        public void Bes_yanlista_kisi_ve_ip_15_dakika_kapanir()
        {
            var k = Kilit();
            for (var i = 0; i < 4; i++) Assert.Equal(Yanlis, k.Ac("Cengiz", "yanlis", Ip).Sonuc);
            Assert.Equal(Kapali, k.Ac("Cengiz", "yanlis", Ip).Sonuc);
            Assert.Equal(Kapali, k.Ac("Cengiz", SifreC, Ip).Sonuc); // doğru şifre de açmaz
            Assert.Equal(Acildi, k.Ac("Müdür", SifreM, Ip).Sonuc);
            Assert.Equal(Acildi, k.Ac("Cengiz", SifreC, "85.100.9.9").Sonuc);
            _saat.Ilerle(14.9); Assert.Equal(Kapali, k.Ac("Cengiz", SifreC, Ip).Sonuc);
            _saat.Ilerle(0.1); Assert.Equal(Acildi, k.Ac("Cengiz", SifreC, Ip).Sonuc);
        }

        [Fact]
        public void Genel_sinir_ip_degistirerek_asilamaz()
        {
            var k = Kilit();
            for (var i = 0; i < BordroKilidi.GenelHak; i++) k.Ac("Cengiz", "yanlis", $"85.100.2.{i}");
            Assert.Equal(Kapali, k.Ac("Cengiz", SifreC, "85.100.3.1").Sonuc);
            _saat.Ilerle(15);
            Assert.Equal(Acildi, k.Ac("Cengiz", SifreC, "85.100.3.1").Sonuc);
        }

        [Fact]
        public void Es_zamanli_denemeler_hakki_asamaz()
        {
            var k = Kilit();
            var s = new ConcurrentBag<BordroGirisSonucu>();
            Parallel.For(0, 20, _ => s.Add(k.Ac("Cengiz", "yanlis", Ip).Sonuc));
            Assert.True(s.Count(x => x == Yanlis) < BordroKilidi.KisiHakki);
        }

        [Fact]
        public void Ayar_yoksa_servis_acilir_ekran_kilitli_kalir()
        {
            var yok = new BordroKilidi(Ayar(null, ""), _saat, NullLogger<BordroKilidi>.Instance);
            Assert.Equal(AyarYok, yok.Ac("Cengiz", "", Ip).Sonuc);
            var tek = new BordroKilidi(Ayar(OzetC, "1234"), _saat, NullLogger<BordroKilidi>.Instance);
            Assert.Equal(Acildi, tek.Ac("Cengiz", SifreC, Ip).Sonuc);
            Assert.Equal(Yanlis, tek.Ac("Müdür", "1234", Ip).Sonuc);
            Assert.Equal(Yanlis, tek.Ac("Başkası", SifreC, Ip).Sonuc);
        }

        // ---------------- HTTP ----------------

        private sealed class YalnizBu : ControllerFeatureProvider
        {
            protected override bool IsController(TypeInfo t) => t.AsType() == typeof(BordroParametreController);
        }

        private sealed class Gunluk : ILoggerProvider, ILogger
        {
            public readonly ConcurrentQueue<string> Satirlar = new();
            public ILogger CreateLogger(string ad) => this;
            public IDisposable? BeginScope<T>(T s) where T : notnull => null;
            public bool IsEnabled(LogLevel l) => true;
            public void Log<T>(LogLevel l, EventId e, T s, Exception? x, Func<T, Exception?, string> f) => Satirlar.Enqueue(f(s, x) + x);
            public void Dispose() { }
        }

        [Fact]
        public async Task Sifresiz_dogrudan_istek_yazamaz_adlar_ve_gecmis_gizli_kalir()
        {
            var gunluk = new Gunluk();
            var b = WebApplication.CreateBuilder();
            b.Logging.ClearProviders().SetMinimumLevel(LogLevel.Trace).AddProvider(gunluk);
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Services.AddControllers().ConfigureApplicationPartManager(m =>
            {
                m.ApplicationParts.Clear();
                m.ApplicationParts.Add(new AssemblyPart(typeof(BordroParametreController).Assembly));
                m.FeatureProviders.Clear();
                m.FeatureProviders.Add(new YalnizBu());
            });
            b.Services.AddRateLimiter(o => BordroAcikHizSiniri.Ekle(o, b.Configuration));
            b.Services.AddSingleton(Kilit());
            b.Services.AddScoped(_ => Db());
            b.Services.AddScoped(sp => Servis(sp.GetRequiredService<CatalogContext>()));
            await using var app = b.Build();
            app.UseRateLimiter();
            app.MapControllers();
            await app.StartAsync();

            async Task<(HttpStatusCode Kod, string Govde)> Iste(HttpMethod m, string yol, object? govde = null, string? jeton = null, string ip = Ip)
            {
                using var c = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
                var r = new HttpRequestMessage(m, "/api/catalog/payroll/acik/parametreler" + yol) { Content = govde is null ? null : JsonContent.Create(govde) };
                r.Headers.Add("X-Real-IP", ip);
                if (jeton is not null) r.Headers.Add(BordroParametreController.Baslik, jeton);
                var y = await c.SendAsync(r);
                return (y.StatusCode, await y.Content.ReadAsStringAsync());
            }

            object kayit = new { satirlar = new[] { new { anahtar = "au", deger = 42966m, dayanak = "gizli dayanak", surum = 0 } } };
            object onay = new { anahtar = "au", surum = 1, dogrulandi = true };

            Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Post, "/2027", kayit)).Kod);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Post, "/2027", kayit, new string('A', 64))).Kod);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Post, "/2027/dogrula", onay)).Kod);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Get, "/2027/gecmis")).Kod);
            await using (var db = Db()) Assert.Empty(db.BordroParametreDegerleri);

            Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Post, "/kilit/ac", new { kisi = "Cengiz", sifre = "gizli-yanlis" })).Kod);
            var ac = await Iste(HttpMethod.Post, "/kilit/ac", new { kisi = "Cengiz", sifre = SifreC });
            var jeton = System.Text.Json.JsonDocument.Parse(ac.Govde).RootElement.GetProperty("anahtar").GetString()!;
            var yaz = await Iste(HttpMethod.Post, "/2027", kayit, jeton);
            Assert.True(yaz.Kod == HttpStatusCode.OK, yaz.Govde);
            Assert.Equal(HttpStatusCode.Forbidden, (await Iste(HttpMethod.Post, "/2027/dogrula", onay, jeton)).Kod);
            Assert.Equal(HttpStatusCode.Conflict, (await Iste(HttpMethod.Post, "/2027", kayit, jeton)).Kod);
            Assert.Contains("Cengiz", (await Iste(HttpMethod.Get, "/2027/gecmis", jeton: jeton)).Govde);

            // Kilitliyken değer görünür; kişi ve dayanak gitmez.
            var acik = await Iste(HttpMethod.Get, "/2027");
            Assert.Contains("42966", acik.Govde);
            Assert.DoesNotContain("Cengiz", acik.Govde);
            Assert.DoesNotContain("gizli dayanak", acik.Govde);

            // Her kaydetmede yeniden denetim: süresi dolan anahtar yazamaz.
            _saat.Ilerle(10);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Post, "/2027", new { satirlar = new[] { new { anahtar = "bes", deger = 3m, surum = 0 } } }, jeton)).Kod);

            // Sınır istemci IP'sine göre: bir IP kapanınca diğeri denemeye devam eder.
            for (var i = 0; i < 5; i++) await Iste(HttpMethod.Post, "/kilit/ac", new { kisi = "Müdür", sifre = "gizli-yanlis" }, ip: "85.100.7.7");
            Assert.Equal(HttpStatusCode.TooManyRequests, (await Iste(HttpMethod.Post, "/kilit/ac", new { kisi = "Müdür", sifre = SifreM }, ip: "85.100.7.7")).Kod);
            Assert.Equal(HttpStatusCode.OK, (await Iste(HttpMethod.Post, "/kilit/ac", new { kisi = "Müdür", sifre = SifreM }, ip: "85.100.8.8")).Kod);

            var hepsi = string.Join('\n', gunluk.Satirlar);
            foreach (var gizli in new[] { SifreC, SifreM, "gizli-yanlis", jeton, OzetC }) Assert.DoesNotContain(gizli, hepsi);
            await app.StopAsync();
        }
    }
}
