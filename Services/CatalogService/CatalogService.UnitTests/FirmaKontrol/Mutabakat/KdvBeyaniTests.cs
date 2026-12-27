using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;

namespace CatalogService.UnitTests.FirmaKontrol.Mutabakat
{
    /// <summary>KDV1 beyannamesi. Bütün metin, ad ve numaralar uydurmadır.</summary>
    public class KdvBeyaniTests
    {
        private const string Vkn = "1234567890", Tckn = "10000000146", Musavir = "9999999999";

        internal static string Metin(string kimlik = "Vergi Kimlik No " + Vkn, string unvan = "ÖRNEK TEKSTİL ANONİM ŞİRKETİ", string ay = "Ekim", string tip = "AYLIK",
            string onay = "19/11/2026 13:28:31", bool matrah = true, string devredenAdi = "Önceki dönemden devreden KDV", string sonraki = "120,00", string ek109 = "") => $"""
            Katma Değer Vergisi Beyannamesi
            (Gerçek Usulde Vergilendirilen Mükellefler İçin)
            Onay Zamanı: {onay}
            MÜKELLEF BİLGİLERİ
            {kimlik}
            Adı Soyadı/Ünvanı {unvan}
            E-Posta Adresi ornek@example.com
            000000 - Deneme Vergi Dairesi Yıl: 2026 Ay: {ay} Dönem Tipi: {tip}
            Müdürlüğü
            Beyannameyi Düzenleyen Bilgileri Beyannameyi Onaylayan Bilgileri
            T.C. Kimlik No 10000000078
            Vergi Kimlik No {Vkn} {Musavir} {Musavir}
            {(matrah ? "MATRAH\nToplam Matrah 150,00\nHesaplanan KDV 25,00\nDaha Önce İndirim Konusu 5,00\nYapılan KDV’nin İlavesi\nToplam KDV 30,00" : "")}
            İNDİRİMLER
            İndirimler Toplamı 1.150,00
            İSTİSNALAR-DİĞER İADE HAKKI DOĞURAN İŞLEMLER
            İstisna Kapsamına Giren 2.000,00
            İşlemlere Ait Toplam Teslim
            ve Hizmet Tutarı
            İade Edilebilir KDV 0,00
            SONUÇ HESAPLARI
            Tecil Edilecek KDV 0,00
            Ödenmesi Gereken KDV 0,00
            İade Edilmesi Gereken KDV 0,00
            Sonraki Döneme Devreden {(sonraki == "120,00" ? matrah ? "1.120,00" : "1.150,00" : sonraki)}
            KDV
            DİĞER BİLGİLER
            Teslim ve Hizmetlerin 9.999,00
            Karşılığını Teşkil Eden
            Bedel (Kümülatif)
            Teslim ve Hizmetlerin 2.150,00
            Karşılığını Teşkil Eden
            Bedel (Aylık)
            Kredi Kartı İle Tahsil Edilen 0,00
            Teslim ve Hizmetlerin KDV
            İNDİRİMLER DETAYI
            Önceki Dönemden Devreden İndirilecek KDV
            Değişiklik Nedeni Devrolunan (Eski Mükellef) Şirket VKN Açıklama KDV Tutarı
            1 / 2
            {devredenAdi} - 1.000,00
            Toplam 1.000,00
            Diğer İndirimler
            İndirim Türü İndirilecek KDV Tutarı
            108 - Yurtiçi Alımlara İlişkin KDV {(ek109.Length > 0 ? "110,00" : "150,00")}
            {ek109}
            Toplam 150,00
            Bu Döneme Ait İndirilecek KDV Tutarının Oranlara Göre Dağılımı
            108 - Yurtiçi Alımlara İlişkin KDV 20 750,00 150,00
            Toplam 150,00
            İSTİSNALAR-DİĞER İADE HAKKI DOĞURAN İŞLEMLER DETAYI
            Toplam 2.000,00 0,00 0,00
            """;

        private static Kdv1OkumaSonucu Coz(string metin) => Kdv1Okuyucu.Coz(metin.Split('\n'));

        // ── Okuma ──

        [Theory]
        [InlineData("Önceki dönemden devreden KDV")]
        [InlineData("ÖNCEKİ DÖNEMDEN DEVREDEN İNDİRİLECEK KDV")]
        public void Aylik_beyanname_okunur_mukellefin_VKN_si_alinir(string devredenAdi)
        {
            var (b, hatalar) = Coz(Metin(devredenAdi: devredenAdi));
            Assert.Empty(hatalar);
            Assert.Equal((Vkn, null, "ÖRNEK TEKSTİL ANONİM ŞİRKETİ"), (b!.Vkn, b.MaskeliTckn, b.Unvan));
            Assert.Equal((2026, 10, "AYLIK", new DateTime(2026, 11, 19, 13, 28, 31)), (b.Yil, b.Ay, b.DonemTipi, b.OnayZamani));
            Assert.Equal((1000m, 150m, null, 30m), (b.OncekiDevreden, b.Indirilecek, b.SorumluIndirim, b.Toplam));
            Assert.Equal((1120m, 0m, 0m, 0m, 2000m, 2150m), (b.SonrakiDevreden, b.Odenecek, b.Tecil, b.Iade, b.IstisnaTeslim, b.TeslimBedeli));
        }

        [Fact]
        public void Matrah_bolumu_yoksa_toplam_KDV_sifirdir()
        {
            var (b, hatalar) = Coz(Metin(matrah: false));
            Assert.Empty(hatalar);
            Assert.Equal((0m, 1150m), (b!.Toplam, b.SonrakiDevreden));
        }

        [Theory]
        [InlineData("109 - Sorumlu Sıfatıyla Beyan Edilerek Ödenen KDV 40,00")]
        [InlineData("109 - Sorumlu Sıfatıyla Beyan Edilerek\nÖdenen KDV 40,00")]
        public void Kod_109_ayri_okunur_toplama_dahildir(string satir)
        {
            var (b, hatalar) = Coz(Metin(ek109: satir));
            Assert.Empty(hatalar);
            Assert.Equal((150m, 40m), (b!.Indirilecek, b.SorumluIndirim));
        }

        [Fact]
        public void Tutmayan_aylik_olmayan_ve_onaysiz_beyanname_nedeniyle_reddedilir()
        {
            Assert.Contains("Fark 20,00", Assert.Single(Coz(Metin(sonraki: "1.100,00")).Hatalar));
            Assert.Contains("yalnız aylık", Assert.Single(Coz(Metin(tip: "3 AYLIK")).Hatalar));
            Assert.Contains(Coz(Metin(onay: "")).Hatalar, h => h.Contains("Onay zamanı yok"));
            Assert.Contains(Coz(Metin(ek109: "109 - Sorumlu 39,00")).Hatalar, h => h.Contains("İndirim satırlarının toplamı"));
            Assert.Null(Coz("Katma Değer Vergisi Beyannamesi\n(Vergi Sorumluları İçin)").Beyan);
            Assert.Null(Coz("Muhtasar ve Prim Hizmet Beyannamesi").Beyan);
        }

        [Fact]
        public void Odenecek_tecil_ve_iade_saglamaya_girer()
        {
            string Sonuc(string tecil, string odenecek, string iade, string devreden) => Metin(sonraki: devreden)
                .Replace("Tecil Edilecek KDV 0,00", $"Tecil Edilecek KDV {tecil}").Replace("Ödenmesi Gereken KDV 0,00", $"Ödenmesi Gereken KDV {odenecek}")
                .Replace("İade Edilmesi Gereken KDV 0,00", $"İade Edilmesi Gereken KDV {iade}");
            var iadeli = Coz(Sonuc("0,00", "0,00", "100,00", "1.020,00"));
            Assert.Empty(iadeli.Hatalar);
            Assert.Equal(100m, iadeli.Beyan!.Iade);
            var tecilli = Coz(Sonuc("50,00", "30,00", "0,00", "0,00").Replace("Toplam KDV 30,00", "Toplam KDV 1.230,00"));
            Assert.Empty(tecilli.Hatalar);
            Assert.Equal((50m, 30m), (tecilli.Beyan!.Tecil, tecilli.Beyan.Odenecek));
        }

        [Fact]
        public void PDF_satirlari_Turkce_harflerle_okunur()
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
            var satirlar = Metin().Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            var pdf = Document.Create(d => d.Page(p => p.Content().Column(c =>
            {
                foreach (var s in satirlar) c.Item().Text(s).FontSize(8);
            }))).GeneratePdf();
            var (b, hatalar) = Kdv1Okuyucu.Coz(PdfMetni.Satirlar(pdf));
            Assert.Empty(hatalar);
            Assert.Equal((Vkn, 10, 1000m, 150m, 1120m), (b!.Vkn, b.Ay, b.OncekiDevreden, b.Indirilecek, b.SonrakiDevreden));   // istisna yok: test yazı tipi "ti"yi bitişik basıyor
        }

        // ── Önizleme ve kayıt ──

        internal sealed class Ortam
        {
            private readonly string _ad = $"kdv-{Guid.NewGuid():N}";

            public Ortam()
            {
                using var db = Ctx();
                db.Firmalar.AddRange(
                    new Firma { Id = 1, VergiKimlikNo = Vkn, Unvan = "Örnek Tekstil A.Ş.", KisaAd = "Örnek" },
                    new Firma { Id = 2, VergiKimlikNo = "2222222222", Unvan = "Deneme Şahıs", KisaAd = "Deneme" },
                    new Firma { Id = 3, VergiKimlikNo = "3333333333", Unvan = "Eski Firma", KisaAd = "Eski", Aktif = false });
                db.SaveChanges();
            }

            public CatalogContext Ctx() => new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(_ad).Options, new FixedTenantAccessor("201"));

            public Task<List<BeyannameSatiriDto>> Isle(bool kaydet, BeyannameSecimiDto[] secimler, params string[] metinler) =>
                new BeyannameService(Ctx(), b => [.. System.Text.Encoding.UTF8.GetString(b).Split('\n')])
                    .IsleAsync([.. metinler.Select((m, i) => ($"dosya{i}.pdf", System.Text.Encoding.UTF8.GetBytes(m)))], secimler, kaydet);

            public AylikMutabakatService Aylik()
            {
                var db = Ctx();
                return new(db, new LucaMuaviniService(db), new BordroMutabakatService(db));
            }

            public AylikBeyanTutari Kayit() { using var db = Ctx(); return db.AylikBeyanTutarlari.AsNoTracking().Single(); }
        }

        internal static BeyannameSecimiDto Kaydet(int sira, string? damga = null) => new() { Sira = sira, Kaydet = true, UzerineYazDamgasi = damga };

        [Fact]
        public async Task Onizleme_hicbir_sey_saklamaz_sorunlu_dosyalar_digerlerini_engellemez()
        {
            var o = new Ortam();
            string[] dosyalar = [Metin(), Metin(), "Başka belge", Metin(kimlik: "Vergi Kimlik No 5555555555"), Metin(kimlik: "Vergi Kimlik No 3333333333"), "", Metin(ay: "Kasım", matrah: false)];
            var s = await o.Isle(false, [], dosyalar);
            Assert.Equal([BeyannameDurumu.Hazir, BeyannameDurumu.AyniDosya, BeyannameDurumu.Desteklenmiyor, BeyannameDurumu.FirmaSec, BeyannameDurumu.Reddedildi, BeyannameDurumu.Reddedildi, BeyannameDurumu.Hazir],
                s.Select(x => x.Durum));
            Assert.Contains("pasif", s[4].Aciklamalar[0]);
            await using (var db = o.Ctx()) Assert.Empty(db.AylikBeyanTutarlari);

            s = await o.Isle(true, [.. Enumerable.Range(0, 7).Select(i => Kaydet(i))], dosyalar);
            Assert.Equal([0, 6], s.Where(x => x.Durum == BeyannameDurumu.Kaydedildi).Select(x => x.Sira));
            await using (var db = o.Ctx()) Assert.Equal([10, 11], db.AylikBeyanTutarlari.Select(b => b.Ay).OrderBy(a => a).ToList());
            Assert.Equal(BeyannameDurumu.ZatenKayitli, (await o.Isle(false, [], Metin()))[0].Durum);
        }

        [Fact]
        public async Task TCKN_li_beyanname_elle_secilen_firmaya_onayla_kaydedilir_TCKN_acik_yazilmaz()
        {
            var o = new Ortam();
            var m = Metin(kimlik: "T.C. Kimlik No " + Tckn, unvan: "BAŞKA KİŞİ");
            var s = (await o.Isle(false, [], m))[0];
            Assert.Equal((BeyannameDurumu.FirmaSec, true, "BAŞKA KİŞİ", "TCKN *********46"), (s.Durum, s.FirmaSecilebilir, s.BelgeUnvani, s.BelgeKimligi));
            Assert.DoesNotContain(Tckn, System.Text.Json.JsonSerializer.Serialize(s));

            Assert.Equal(BeyannameDurumu.FirmaSec, (await o.Isle(false, [new() { FirmaId = 3 }], m))[0].Durum);   // pasif firma seçilemez
            s = (await o.Isle(true, [new() { FirmaId = 2, Kaydet = true }], m))[0];
            Assert.Equal((BeyannameDurumu.OnayGerekli, "Onay gerekli: unvan benzemiyor."), (s.Durum, s.Aciklamalar.Single()));
            Assert.Equal(BeyannameDurumu.Kaydedildi, (await o.Isle(true, [new() { FirmaId = 2, Kaydet = true, Onay = true }], m))[0].Durum);
            Assert.Equal(2, o.Kayit().FirmaId);

            Assert.Equal(BeyannameDurumu.Hazir, (await o.Isle(false, [new() { FirmaId = 2 }], Metin(kimlik: "T.C. Kimlik No " + Tckn, unvan: "DENEME ŞAHIS", ay: "Mart")))[0].Durum);
            Assert.Equal("beyan_*********46_1.pdf", KimlikMaskesi.Uygula($"beyan_{Tckn}_1.pdf"));
        }

        [Fact]
        public async Task Ayni_ay_icin_yenisi_onerilir_uzerine_yalniz_gorulen_kayit_onaylaninca_yazilir()
        {
            var o = new Ortam();
            string eski = Metin(), yeni = Metin(onay: "25/11/2026 10:00:00", matrah: false);
            var s = await o.Isle(false, [], eski, yeni);
            Assert.Equal((false, true), (s[0].Onerilen, s[1].Onerilen));
            Assert.All(s, x => Assert.Contains("19.11.2026 13:28 / 25.11.2026 10:00", x.Aciklamalar[0]));
            Assert.DoesNotContain(await o.Isle(true, [Kaydet(0), Kaydet(1)], eski, yeni), x => x.Durum == BeyannameDurumu.Kaydedildi);

            var oteki = (await o.Isle(true, [Kaydet(0)], eski, yeni))[1];   // kayıttan sonra öteki belge yeni kaydın karşısında görünür
            Assert.Equal((BeyannameDurumu.KayitVar, true, 30m), (oteki.Durum, oteki.Onerilen, oteki.Mevcut!.ToplamKdv));
            await o.Aylik().BeyanKaydetAsync(1, 2026, 10, new() { Alan = "SgkToplam", Tutar = 7m });
            var k = (await o.Isle(true, [Kaydet(0)], yeni))[0];
            Assert.Equal((BeyannameDurumu.KayitVar, true, new DateTime(2026, 11, 19, 13, 28, 31)), (k.Durum, k.Onerilen, k.Mevcut!.OnayZamani));
            Assert.Equal(1120m, o.Kayit().KdvDevreden);
            Assert.Contains("değişti", (await o.Isle(true, [Kaydet(0, "1")], yeni))[0].Aciklamalar[^1]);

            Assert.Equal(BeyannameDurumu.Kaydedildi, (await o.Isle(true, [Kaydet(0, k.Mevcut.Damga)], yeni))[0].Durum);
            Assert.Equal((1150m, 0m, 7m), (o.Kayit().KdvDevreden, o.Kayit().KdvToplam, o.Kayit().SgkToplam));
            Assert.False((await o.Isle(false, [], eski))[0].Onerilen);
        }

        [Fact]
        public async Task Elle_degisen_tutarin_kaynagi_elle_olur_ikisi_bosalinca_onayla_silinir()
        {
            var o = new Ortam();
            await o.Isle(true, [Kaydet(0)], Metin());
            async Task<List<GirisAlaniDto>> Girisler() => (await o.Aylik().HesaplaAsync(1, 2026)).Aylar[9].Hucreler[(int)MutabakatTuru.Kdv].Girisler;
            Task Yaz(string alan, decimal? tutar, bool sil = false) => o.Aylik().BeyanKaydetAsync(1, 2026, 10, new() { Alan = alan, Tutar = tutar, BeyaniSil = sil });

            Assert.All(await Girisler(), g => Assert.Equal(("PDF'ten", null, false), (g.Kaynak, g.Uyari, g.BosaltmakBeyaniSiler)));
            await Yaz("KdvDevreden", 1120m);   // aynı tutar kaynağı değiştirmez
            Assert.Equal("PDF'ten", (await Girisler())[0].Kaynak);
            await Yaz("KdvDevreden", 1100m);
            Assert.Equal(("elle", "PDF'teki tutardan farklı (PDF: 1.120,00)"), ((await Girisler())[0].Kaynak, (await Girisler())[0].Uyari));
            await Yaz("KdvOdenecek", 3m);
            Assert.Equal(["PDF'teki tutardan farklı (PDF: 1.120,00)", "PDF'teki tutardan farklı (PDF: 0,00)"], (await Girisler()).Select(g => g.Uyari));
            await Yaz("KdvDevreden", 1120m);
            Assert.Equal(("elle", null), ((await Girisler())[0].Kaynak, (await Girisler())[0].Uyari));

            await Yaz("KdvOdenecek", null);
            Assert.True((await Girisler())[0].BosaltmakBeyaniSiler);
            await Yaz("SgkToplam", 5m);
            await Assert.ThrowsAsync<ArgumentException>(() => Yaz("KdvDevreden", null));
            Assert.Equal(1120m, o.Kayit().KdvDevreden);
            await Yaz("KdvDevreden", null, sil: true);
            Assert.Equal((false, 5m, null), (o.Kayit().KdvVar, o.Kayit().SgkToplam, o.Kayit().KdvIndirilecek));
        }

        // ── Defterle karşılaştırma ──

        private static AylikBeyanTutari Beyan(decimal onceki, decimal indirilecek, decimal toplam, decimal? istisna = null, decimal? sorumlu = null) => AylikBeyanTutari.PdftenKur(new()
        {
            Ay = 1, OnayZamani = new DateTime(2026, 2, 20), DonemTipi = "AYLIK", OncekiDevreden = onceki, Indirilecek = indirilecek, Toplam = toplam, SorumluIndirim = sorumlu,
            SonrakiDevreden = Math.Max(0m, onceki + indirilecek - toplam), Odenecek = Math.Max(0m, toplam - onceki - indirilecek), IstisnaTeslim = istisna,
        });

        private static AylikMutabakatDto Hesapla(MuavinTestVerisi v, AylikBeyanTutari b)
        {
            b.Ay = 1;
            return AylikMutabakatHesaplayici.Hesapla(new(MuavinTestVerisi.Yil, v.Defter(), [], BordroFisMutabakatiTests.Esleme(), MuhtasarDonemi.Aylik, [b], []));
        }

        private static MutabakatHucresiDto Kdv(MuavinTestVerisi v, AylikBeyanTutari b) => Hesapla(v, b).Aylar[0].Hucreler[(int)MutabakatTuru.Kdv];

        /// <summary>Devreden 100, 191 net 40 (50 alış, 10 alış iadesi), 391 30.</summary>
        private static MuavinTestVerisi Defter(bool fis = true)
        {
            var v = new MuavinTestVerisi().Fis("01.01", "1", "AÇILIŞ FİŞİ", ("190.01", 100m, 0m), ("500.01", 0m, 100m))
                .Fis("10.01", "2", "Alış", ("191.01", 50m, 0m), ("320.01", 0m, 50m))
                .Fis("12.01", "3", "Alıştan iade", ("320.01", 10m, 0m), ("191.01", 0m, 10m))
                .Fis("20.01", "4", "Satış", ("120.01", 530m, 0m), ("391.01", 0m, 30m), ("601.01", 0m, 500m));
            return fis ? v.Fis("31.01", "5", "KDV tahakkuku", ("391.01", 30m, 0m), ("190.01", 10m, 0m), ("191.01", 0m, 40m)) : v.SonaKadar(1);
        }

        [Fact]
        public void Tutan_beyan_yesil_601_farki_ve_109_yalniz_bilgi()
        {
            var h = Kdv(Defter(), Beyan(100m, 40m, 30m, istisna: 900m, sorumlu: 15m));
            Assert.Equal((HucreTonu.Tutuyor, "✓ Tutuyor"), (h.Ton, h.Metin));
            Assert.Equal(["Beyan", "Defter", "Fark"], h.BeyanTablosu!.Kolonlar);
            Assert.Equal([15m, null, null], h.BeyanTablosu.Satirlar[2].Tutarlar);
            Assert.Equal([900m, 500m, -400m], h.BeyanTablosu.Satirlar[^1].Tutarlar);
            Assert.DoesNotContain(h.BeyanTablosu.Satirlar, s => s.Sorunlu);
        }

        [Fact]
        public void Birbirini_goturen_191_391_farki_siniflama_farkidir()
        {
            var s = Hesapla(Defter(), Beyan(100m, 50m, 40m));
            var h = s.Aylar[0].Hucreler[(int)MutabakatTuru.Kdv];
            Assert.Equal((HucreTonu.Uyari, "Sınıflama farkı"), (h.Ton, h.Metin));
            Assert.Contains(h.Notlar, n => n.Contains("alış iadesi"));
            Assert.DoesNotContain(s.Konular, k => k.Tur == MutabakatTuru.Kdv);

            // Sonuç tutmuyorsa ya da farklar götürmüyorsa kırmızı.
            Assert.Equal((HucreTonu.Bakilacak, "Fark -5,00"), Durum(Kdv(Defter(), Beyan(100m, 55m, 40m))));
            Assert.Equal((HucreTonu.Bakilacak, "Fark 5,00"), Durum(Kdv(Defter(), Beyan(95m, 45m, 30m))));
        }

        [Fact]
        public void Fissiz_ayda_beyan_hareketlerle_karsilastirilir()
        {
            var h = Kdv(Defter(fis: false), Beyan(100m, 40m, 30m));
            Assert.Equal((HucreTonu.Bakilacak, "Fiş yok"), Durum(h));
            Assert.Contains("Beyan ile hareketler tutuyor, yalnız fiş eksik.", h.Aciklama);
            Assert.Equal([110m, 110m, 0m], h.BeyanTablosu!.Satirlar[3].Tutarlar);

            h = Kdv(Defter(fis: false), Beyan(100m, 45m, 30m));
            Assert.Equal("Fiş yok", h.Metin);
            Assert.Contains("tutmuyor: devreden farkı -5,00", h.Aciklama);
        }

        [Fact]
        public void Defterde_hareket_yokken_beyanda_KDV_varsa_kirmizi()
        {
            var v = new MuavinTestVerisi().SonaKadar(1);
            Assert.Equal((HucreTonu.Bakilacak, "Fark -40,00"), Durum(Kdv(v, Beyan(0m, 40m, 0m))));
            Assert.Equal((HucreTonu.Belirsiz, "Kayıt yok"), Durum(Kdv(v, Beyan(0m, 0m, 0m))));
        }

        private static (HucreTonu, string) Durum(MutabakatHucresiDto h) => (h.Ton, h.Metin);
    }
}
