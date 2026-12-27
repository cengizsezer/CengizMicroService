using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.Firmalar.Domain;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using Ortam = CatalogService.UnitTests.FirmaKontrol.Mutabakat.KdvBeyaniTests.Ortam;

namespace CatalogService.UnitTests.FirmaKontrol.Mutabakat
{
    /// <summary>Muhtasar ve Prim Hizmet Beyannamesi. Bütün metin, ad ve numaralar uydurmadır.</summary>
    public class MuhsgkTests
    {
        private const string Vkn = "1234567890", Tckn = "10000000146", CalisanAdi = "UYDURMA ÇALIŞAN";
        private const string Kodlar = "012 1.000,00 100,00\n022 50,00 10,00\n302 1.000,00 10,00";

        private static string Metin(string kodlar = Kodlar, string toplam = "1.050,00 110,00", string terkin = "0,00", string kalan = "110,00", string damga = "10,00",
            string mahsup = "0,00", string odenecek = "110,00", string donem = "Aylık Ay Ocak", string onay = "20.02.2026 - 13:56:36",
            string kimlik = "Vergi Kimlik Numarası " + Vkn, bool prim = true, string primToplam = "1.500,00 200,00") => $"""
            MUHTASAR VE PRİM HİZMET BEYANNAMESİ
            (GVK’nın 94 üncü Maddesi, KVK’nın 15 inci ve 30 uncu Maddeleri)
            DENEME DÖNEM TİPİ Yıl 2026
            Vergi Dairesi Müdürlüğü {donem}
            {(onay.Length > 0 ? "Onay Zamanı : " + onay : "")}
            VERGİ SORUMLUSUNUN
            {kimlik}
            E-Posta Adresi ornek@example.com
            Ticaret Sicil No 1-5 İrtibat Tel No 212 0000000
            Soyadı (Unvanı) ORNEK TEKSTIL MAGAZACILIK ANON
            Adı (Unvanın Devamı) IM SIRKETI
            MATRAH VE VERGİ BİLDİRİMİ
            Ödemelerin Tür Kodu Ödemelerin Gayrisafi Tutarı Vergi Kesinti Tutarı
            {kodlar}
            Toplam {toplam}
            Ücret Ödemeleri Üzerinden Yapılan Teknoloji Geliştirme Bölgeleri Kanunu Kapsamında Terkin
            {terkin}
            Edilen Tutarı
            Terkin Sonrası Kalan Vergi Tutarı {kalan}
            Mahsup Edilecek Toplam Vergi {mahsup}
            Tevkifata İlişkin Damga Vergisi {damga}
            TAHAKKUKA ESAS İCMAL CETVELİ
            Matrah 1.050,00
            Tahakkuk Eden {kalan}
            Mahsup {mahsup}
            Tecil Edilecek Tutar 0,00
            Ödenecek {odenecek}
            İade Edilecek 0,00
            Damga Vergisi
            Ödenecek {damga}
            KESİLEN VERGİ TUTARI TOPLAMI 10,00
            {(prim ? $"""
            Sigortali Çalışan Bilgileri
            A 01 05510 2 2 1 034 000 {CalisanAdi} {Tckn}
            30 0 1300.00 200.00 0
            TAHAKKUK BAZINDA
            2026 01 A 01 05510 02 02 1 034 000 A 2026 01 2 1500.00 200.00
            TOPLAM 1.500,00 200,00
            İŞYERİ BAZINDA
            02 02 1 034 000 2 1000.00 200.00
            02 02 2 034 000 1 500.00 0.00
            TOPLAM {primToplam}
            """ : "")}
            Beyannamenin Hangi Sıfatla Verildiği BEYANNAMEYİ DÜZENLEYEN
            Vergi Kimlik Numarası 9999999999
            """;

        private static MuhsgkOkumaSonucu Coz(string metin) => MuhsgkOkuyucu.Coz(metin.Split('\n'));

        // ── Okuma ──

        [Fact]
        public void Kodlar_toplamlar_ve_vergi_sorumlusunun_VKN_si_okunur()
        {
            var (b, hatalar) = Coz(Metin());
            Assert.Empty(hatalar);
            Assert.Equal((Vkn, "ORNEK TEKSTIL MAGAZACILIK ANONIM SIRKETI", 2026, 1, "AYLIK", new DateTime(2026, 2, 20, 13, 56, 36)), (b!.Vkn, b.Unvan, b.Yil, b.Ay, b.DonemTipi, b.OnayZamani));
            Assert.Equal([new("012", 1000m, 100m), new("022", 50m, 10m), new("302", 1000m, 10m)], b.Satirlar);
            Assert.Equal((1050m, 110m, 0m, 110m, 10m), (b.ToplamGayrisafi, b.ToplamKesinti, b.Terkin, b.OdenecekVergi, b.OdenecekDamga));
            Assert.Equal((1500m, 200m, 3), (b.PrimeEsasKazanc, b.Ikramiye, b.CalisanSayisi));   // ikramiye toplamın içinde, eklenmez
            var hepsi = System.Text.Json.JsonSerializer.Serialize(b);
            Assert.DoesNotContain(Tckn, hepsi);
            Assert.DoesNotContain("UYDURMA", hepsi);
        }

        [Fact]
        public void Tutmayan_saglama_ve_okunamayan_bolum_nedeniyle_reddedilir()
        {
            Assert.Contains("Fark 5,00", Assert.Single(Coz(Metin(kodlar: Kodlar.Replace("50,00 10,00", "50,00 15,00"))).Hatalar));
            Assert.Contains("302", Coz(Metin(damga: "11,00")).Hatalar[0]);
            Assert.Contains("Sağlama tutmuyor", Assert.Single(Coz(Metin(odenecek: "109,00")).Hatalar));
            Assert.Contains("Onay zamanı yok", Assert.Single(Coz(Metin(onay: "")).Hatalar));
            Assert.Contains("işyeri toplamları", Assert.Single(Coz(Metin(primToplam: "1.600,00 200,00")).Hatalar));
            Assert.Contains("toplamları bulunamadı", Assert.Single(Coz(Metin().Replace("İŞYERİ BAZINDA", "")).Hatalar));
            Assert.Contains("tür kodu satırı", Coz(Metin(kodlar: Kodlar + "\n041 bozuk 5,00")).Hatalar[0]);
            Assert.Null(Coz(KdvBeyaniTests.Metin()).Beyan);
        }

        [Fact]
        public void Primsiz_belge_terkin_ve_mahsup()
        {
            Assert.Null(Coz(Metin(prim: false)).Beyan!.PrimeEsasKazanc);
            var t = Coz(Metin(terkin: "60,00", kalan: "50,00", mahsup: "20,00", odenecek: "30,00"));
            Assert.Empty(t.Hatalar);
            Assert.Equal((60m, 20m, 30m, true), (t.Beyan!.Terkin, t.Beyan.Mahsup, t.Beyan.OdenecekVergi, MuhtasarBeyani.PdftenKur(t.Beyan).Incelenmeli));
        }

        [Theory]
        [InlineData("3 Aylık Ay Mart", 3, null)]
        [InlineData("3 Aylık Ay Ocak - Mart", 3, null)]
        [InlineData("Üç Aylık Ay Ocak Şubat Mart", 3, null)]
        [InlineData("3 Aylık Ay Ocak", null, "ayları tanınmadı")]
        [InlineData("15 Günlük Ay Ocak", null, "Dönem tipi 15 GUNLUK")]
        public void Uc_aylik_belge_ceyregin_son_ayina_baglanir(string donem, int? ay, string? hata)
        {
            var (b, hatalar) = Coz(Metin(donem: donem));
            Assert.Equal(ay, b!.Ay);
            if (hata is null) Assert.Equal(("3 AYLIK", 0), (b.DonemTipi, hatalar.Count));
            else Assert.Contains(hata, Assert.Single(hatalar));
        }

        [Fact]
        public void Sayfa_siniri_asilirsa_eksik_okunmaz()
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
            static byte[] Pdf(int sayfa) => Document.Create(d => { for (var i = 0; i < sayfa; i++) d.Page(p => p.Content().Text("x")); }).GeneratePdf();
            Assert.Equal(40, PdfMetni.Satirlar(Pdf(40)).Count);
            Assert.Contains("1001 sayfa; en çok 1000", Assert.Throws<SayfaSiniriAsildiException>(() => PdfMetni.Satirlar(Pdf(1001))).Message);
        }

        [Fact]
        public void Sabit_damga_onay_yilina_gore_secilir()
        {
            Assert.Equal(939.70m, BeyannameDamgasi.Tutar(new(2026, 12, 31), true));
            Assert.Equal(791.00m, BeyannameDamgasi.Tutar(new(2026, 1, 1), false));
            Assert.Null(BeyannameDamgasi.Tutar(new(2027, 1, 20), true));
        }

        // ── Önizleme ve kayıt ──

        private static BeyannameSecimiDto Kaydet(int sira, string? damga = null, bool yerine = false) => new() { Sira = sira, Kaydet = true, UzerineYazDamgasi = damga, YerineGecer = yerine };

        private static List<MuhtasarBeyani> Kayitlar(Ortam o) { using var db = o.Ctx(); return db.MuhtasarBeyanlari.AsNoTracking().Include(b => b.Satirlar).ToList(); }

        [Fact]
        public async Task KDV1_ve_MUHSGK_birlikte_kaydedilir_elle_tutar_onayla_silinir()
        {
            var o = new Ortam();
            await o.Aylik().BeyanKaydetAsync(1, 2026, 1, new() { Alan = "MuhtasarToplam", Tutar = 99m });
            await o.Aylik().BeyanKaydetAsync(1, 2026, 1, new() { Alan = "KdvDevreden", Tutar = 5m });
            string[] d = [KdvBeyaniTests.Metin(ay: "Ocak"), Metin()];
            var s = await o.Isle(false, [], d);
            Assert.Equal([(BeyannameTuru.Kdv1, BeyannameDurumu.KayitVar), (BeyannameTuru.Muhsgk, BeyannameDurumu.KayitVar)], s.Select(x => (x.Tur, x.Durum)));
            Assert.Equal((99m, false), (s[1].Mevcut!.ElleToplam, s[1].YerineGecerGerekli));

            s = await o.Isle(true, [Kaydet(0, s[0].Mevcut!.Damga), Kaydet(1, s[1].Mevcut!.Damga)], d);
            Assert.All(s, x => Assert.Equal(BeyannameDurumu.Kaydedildi, x.Durum));
            Assert.Equal((1120m, null), (o.Kayit().KdvDevreden, o.Kayit().MuhtasarToplam));
            Assert.Equal((120m, 3), (Kayitlar(o).Single().OdenecekToplam, Kayitlar(o).Single().Satirlar.Count));
            Assert.All(await o.Isle(false, [], d), x => Assert.Equal(BeyannameDurumu.ZatenKayitli, x.Durum));
        }

        [Fact]
        public async Task Yalniz_elle_tutar_tasiyan_satir_belge_kaydedilince_kalkar()
        {
            var o = new Ortam();
            await o.Aylik().BeyanKaydetAsync(1, 2026, 1, new() { Alan = "MuhtasarToplam", Tutar = 99m });
            var damga = (await o.Isle(false, [], Metin()))[0].Mevcut!.Damga;
            Assert.Contains("onaylanmadı", (await o.Isle(true, [Kaydet(0)], Metin()))[0].Aciklamalar[^1]);
            await o.Isle(true, [Kaydet(0, damga)], Metin());
            await using var db = o.Ctx();
            Assert.Equal((0, 1), (db.AylikBeyanTutarlari.Count(), db.MuhtasarBeyanlari.Count()));
        }

        private static string Ikinci => Metin(onay: "25.02.2026 - 10:00:00", kodlar: "012 1.000,00 100,00\n041 20,00 4,00\n302 1.000,00 10,00", toplam: "1.020,00 104,00", kalan: "104,00", odenecek: "104,00");

        [Fact]
        public async Task Ikinci_belge_yalniz_yerine_gecer_onayiyla_yazilir_ek_beyan_kaydedilmez()
        {
            var o = new Ortam();
            await o.Isle(true, [Kaydet(0)], Metin());
            var s = (await o.Isle(false, [], Ikinci))[0];
            Assert.Equal((BeyannameDurumu.KayitVar, true, true), (s.Durum, s.YerineGecerGerekli, s.Onerilen));
            Assert.Equal(("Kayıtlı", 110m, 120m, 114m), (s.Otekiler.Single().Baslik, s.Otekiler[0].ToplamKesinti, s.Otekiler[0].OdenecekToplam, s.OdenecekToplam));

            Assert.Contains("yerine geçer", (await o.Isle(true, [Kaydet(0, s.Mevcut!.Damga)], Ikinci))[0].Aciklamalar[^1]);
            var ek = (await o.Isle(true, [new() { Kaydet = true, YerineGecer = true, UzerineYazDamgasi = s.Mevcut.Damga, EkBeyan = true }], Ikinci))[0];
            Assert.Equal((BeyannameDurumu.EkBeyan, true), (ek.Durum, ek.Aciklamalar[0].Contains("ek beyan desteklenmiyor", StringComparison.OrdinalIgnoreCase)));
            Assert.Equal(120m, Kayitlar(o).Single().OdenecekToplam);

            Assert.Equal(BeyannameDurumu.Kaydedildi, (await o.Isle(true, [Kaydet(0, s.Mevcut.Damga, yerine: true)], Ikinci))[0].Durum);
            Assert.Equal((114m, "012,041,302"), (Kayitlar(o).Single().OdenecekToplam, string.Join(",", Kayitlar(o).Single().Satirlar.Select(x => x.TurKodu).Order())));   // toplanmaz, yerine geçer
        }

        [Fact]
        public async Task Ayni_secimdeki_iki_belge_de_sorulur()
        {
            var o = new Ortam();
            var s = await o.Isle(false, [], Metin(), Ikinci);
            Assert.All(s, x => Assert.Equal((BeyannameDurumu.Hazir, true, 1), (x.Durum, x.YerineGecerGerekli, x.Otekiler.Count)));
            Assert.Equal((false, true), (s[0].Onerilen, s[1].Onerilen));
            Assert.DoesNotContain(await o.Isle(true, [new(), Kaydet(1)], Metin(), Ikinci), x => x.Durum == BeyannameDurumu.Kaydedildi);

            s = await o.Isle(false, [new() { EkBeyan = true, Sira = 1 }], Metin(), Ikinci);
            Assert.Equal((BeyannameDurumu.Hazir, false, BeyannameDurumu.EkBeyan), (s[0].Durum, s[0].YerineGecerGerekli, s[1].Durum));
            Assert.Contains(s[0].Aciklamalar, a => a.Contains("ek beyan da var"));
            Assert.Equal(BeyannameDurumu.Kaydedildi, (await o.Isle(true, [new(), Kaydet(1, yerine: true)], Metin(), Ikinci))[1].Durum);
        }

        [Fact]
        public async Task TCKN_maskelenir_sayfa_siniri_nedeni_yazilir()
        {
            var o = new Ortam();
            var s = (await o.Isle(false, [], Metin(kimlik: "T.C. Kimlik Numarası " + Tckn)))[0];
            Assert.Equal((BeyannameDurumu.FirmaSec, "TCKN *********46"), (s.Durum, s.BelgeKimligi));
            Assert.DoesNotContain(Tckn, System.Text.Json.JsonSerializer.Serialize(s));
            var r = await new BeyannameService(o.Ctx(), _ => throw new SayfaSiniriAsildiException(1200)).IsleAsync([("a.pdf", [1])], [], false);
            Assert.Equal((BeyannameDurumu.Reddedildi, true), (r[0].Durum, r[0].Aciklamalar[0].Contains("1200 sayfa")));
        }

        [Fact]
        public async Task Elle_tutar_PDF_nin_yanina_yazilir_bosalinca_PDF_ye_doner_sonra_onayla_silinir()
        {
            var o = new Ortam();
            await o.Isle(true, [Kaydet(0)], Metin());
            async Task<GirisAlaniDto> Giris() => (await o.Aylik().HesaplaAsync(1, 2026)).Aylar[0].Hucreler[(int)MutabakatTuru.Muhtasar].Girisler[0];
            Task Yaz(decimal? t, bool sil = false) => o.Aylik().BeyanKaydetAsync(1, 2026, 1, new() { Alan = "MuhtasarToplam", Tutar = t, BeyaniSil = sil });

            Assert.Equal((120m, "PDF'ten", null, true), ((await Giris()).Tutar, (await Giris()).Kaynak, (await Giris()).Uyari, (await Giris()).BosaltmakBeyaniSiler));
            await Yaz(125m);
            Assert.Equal((125m, "elle", false), ((await Giris()).Tutar, (await Giris()).Kaynak, (await Giris()).BosaltmakBeyaniSiler));
            Assert.Contains("(PDF: 120,00)", (await Giris()).Uyari);
            await Yaz(null);
            Assert.Equal((120m, "PDF'ten"), ((await Giris()).Tutar, (await Giris()).Kaynak));
            await Assert.ThrowsAsync<ArgumentException>(() => Yaz(null));
            Assert.Single(Kayitlar(o));
            await Yaz(null, sil: true);
            Assert.Empty(Kayitlar(o));
        }

        [Fact]
        public async Task Tur_kodu_eslesmesi_saklanir_bilmeyen_istemci_silmez()
        {
            var o = new Ortam();
            await o.Isle(true, [Kaydet(0)], Metin());
            BordroMutabakatService Bordro() => new(o.Ctx());
            var e = BordroFisMutabakatiTests.Esleme();
            e.MuhtasarTurKodlari = [new() { Kod = "012", Hesaplar = ["360.01"] }, new() { Kod = "022" }];
            await Bordro().EslemeKaydetAsync(1, e);
            e.MuhtasarTurKodlari = null;
            var k = await Bordro().EslemeKaydetAsync(1, e);
            Assert.Equal(("012", "360 01"), (k.MuhtasarTurKodlari!.Single().Kod, k.MuhtasarTurKodlari![0].Hesaplar.Single()));
            e.MuhtasarTurKodlari = [new() { Kod = "012", Hesaplar = ["361.01"] }];
            await Assert.ThrowsAsync<ArgumentException>(() => Bordro().EslemeKaydetAsync(1, e));

            var oneri = await o.Aylik().TurKoduOnerileriAsync(1, new MuavinTestVerisi().BordroFisi("31.01", "1").Defter());
            Assert.Equal(["012=360 01", "022=", "302=360 02"], oneri.Select(t => $"{t.Kod}={string.Join(",", t.Hesaplar)}"));
        }

        // ── Defterle karşılaştırma ──

        private static MuhtasarBeyani Beyan(int ay = 1, string donem = "AYLIK", DateTime? onay = null, decimal terkin = 0m, bool prim = true, params (string Kod, decimal Gayrisafi, decimal Kesinti)[] kodlar)
        {
            var b = new MuhsgkBeyani { Ay = ay, DonemTipi = donem, OnayZamani = onay ?? new DateTime(2026, 2, 20), Terkin = terkin, PrimeEsasKazanc = prim ? 1500m : null, Ikramiye = prim ? 200m : null, CalisanSayisi = prim ? 3 : null };
            b.Satirlar.AddRange((kodlar.Length > 0 ? kodlar : [("012", 1000m, 100m), ("302", 1000m, 10m)]).Select(k => new TurKoduSatiri(k.Kod, k.Gayrisafi, k.Kesinti)));
            b.ToplamKesinti = b.Satirlar.Where(s => s.Kod != "302").Sum(s => s.Kesinti);
            (b.OdenecekVergi, b.OdenecekDamga) = (b.ToplamKesinti - terkin, b.Satirlar.Where(s => s.Kod == "302").Sum(s => s.Kesinti));
            var m = MuhtasarBeyani.PdftenKur(b);
            m.Ay = ay;
            return m;
        }

        private static readonly (string, string)[] TamEsleme = [("012", "360.01"), ("302", "360.02")];

        private static AylikMutabakatDto Hesapla(MuavinTestVerisi v, MuhtasarBeyani b, (string Kod, string Hesap)[]? esleme = null, BordroIcmalAyDto[]? icmal = null, MuhtasarDonemi donem = MuhtasarDonemi.Aylik, decimal? elle = null)
        {
            var e = BordroFisMutabakatiTests.Esleme();
            e.MuhtasarTurKodlari = (esleme ?? TamEsleme).Select(x => new TurKoduEslemesiDto { Kod = x.Kod, Hesaplar = [x.Hesap] }).ToList();
            return AylikMutabakatHesaplayici.Hesapla(new(MuavinTestVerisi.Yil, v.Defter(), icmal ?? [], e, donem, elle is null ? [] : [new() { Ay = b.Ay, MuhtasarToplam = elle }], [], [b]));
        }

        private static MutabakatHucresiDto Hucre(AylikMutabakatDto s, int ay = 1) => s.Aylar[ay - 1].Hucreler[(int)MutabakatTuru.Muhtasar];
        private static (HucreTonu, string) Durum(MutabakatHucresiDto h) => (h.Ton, h.Metin);

        /// <summary>Ocak bordrosu (360.01 100, 360.02 10) ve şubatta ödemesi; <paramref name="fazla"/> 360.02'ye fazladan ödenir.</summary>
        private static MuavinTestVerisi Defter(decimal fazla = 0m, params (string, decimal, decimal)[] ocakEk)
        {
            var v = new MuavinTestVerisi().BordroFisi("31.01", "1");
            if (ocakEk.Length > 0) v.Fis("31.01", "2", "Ek tahakkuk", ocakEk);
            return v.Fis("26.02", "3", "Vergi ödemesi", ("360.01", 100m, 0m), ("360.02", 10m + fazla, 0m), ("102.01", 0m, 110m + fazla)).SonaKadar(2);
        }

        [Fact]
        public void Tutan_belge_yesil_kod_satirlari_ve_bordro_tablosu()
        {
            var h = Hucre(Hesapla(Defter(), Beyan(), icmal: [BordroFisMutabakatiTests.Tam(1)]));
            Assert.Equal((HucreTonu.Tutuyor, "✓ Tutuyor"), Durum(h));
            Assert.Equal(["Beyan", "Defter tahakkuk", "Ödenen", "Fark"], h.BeyanTablosu!.Kolonlar);
            Assert.Equal("012 · 360.01 Ücret Gelir Vergisi", h.BeyanTablosu.Satirlar[0].Etiket);
            Assert.Equal([100m, 100m, 100m, 0m], h.BeyanTablosu.Satirlar[0].Tutarlar);
            Assert.Equal([110m, 110m, 110m, 0m], h.BeyanTablosu.Satirlar[2].Tutarlar);
            Assert.Equal([939.70m, null, null, null], h.BeyanTablosu.Satirlar[3].Tutarlar);
            Assert.Equal([1000m, 1000m, 0m], h.BordroTablosu!.Satirlar[0].Tutarlar);
            Assert.Contains(h.Notlar, n => n.Contains("prime esas kazanç toplamı 1.500,00"));
            Assert.Equal((HucreTonu.Tutuyor, "bordro yok"), (Hucre(Hesapla(Defter(), Beyan())).Ton, Hucre(Hesapla(Defter(), Beyan())).BordroTablosu!.Satirlar[0].Etiket.Split(" · ")[1]));
        }

        [Fact]
        public void Eslesmeyen_kod_yesil_olmaz_onerilen_onay_ister()
        {
            Assert.Equal((HucreTonu.Uyari, "Eşleştirmeyi onayla"), Durum(Hucre(Hesapla(Defter(), Beyan(), esleme: []))));
            var v = Defter(0m, ("770.09", 5m, 0m), ("360.55", 0m, 5m)).Fis("26.02", "4", "Ödeme", ("360.55", 5m, 0m), ("102.01", 0m, 5m));
            var b = Beyan(kodlar: [("012", 1000m, 100m), ("041", 25m, 5m), ("302", 1000m, 10m)]);
            var h = Hucre(Hesapla(v, b));
            Assert.Equal((HucreTonu.Uyari, "Eşleştirme eksik"), Durum(h));
            Assert.Contains(h.BeyanTablosu!.Satirlar, s => s.Etiket == "041 · hesap eşleştirilmedi");
            Assert.Contains(h.BeyanTablosu.Satirlar, s => s.Etiket.StartsWith("Beyanda yok · 360.55"));
            Assert.Equal(HucreTonu.Tutuyor, Hucre(Hesapla(v, b, [.. TamEsleme, ("041", "360.55")])).Ton);
        }

        [Fact]
        public void Kod_farki_ve_beyanda_olmayan_stopaj_kirmizi()
        {
            Assert.Equal((HucreTonu.Bakilacak, "Fark -20,00"), Durum(Hucre(Hesapla(Defter(), Beyan(kodlar: [("012", 1000m, 120m), ("302", 1000m, 10m)])))));
            // Toplam tutsa da kodlar tutmuyorsa kırmızı.
            Assert.Equal(HucreTonu.Bakilacak, Hucre(Hesapla(Defter(), Beyan(kodlar: [("012", 1000m, 95m), ("302", 1000m, 15m)]))).Ton);
            var v = Defter(0m, ("770.09", 5m, 0m), ("360.03", 0m, 5m)).Fis("26.02", "4", "Ödeme", ("360.03", 5m, 0m), ("102.01", 0m, 5m));
            var h = Hucre(Hesapla(v, Beyan()));
            Assert.Equal((HucreTonu.Bakilacak, "Fark 5,00"), Durum(h));
            Assert.Equal([null, 5m, 5m, 5m], h.BeyanTablosu!.Satirlar.Single(s => s.Etiket.StartsWith("Beyanda yok")).Tutarlar);
        }

        [Fact]
        public void Bagli_hesapta_hareket_yoksa_defterde_yok()
        {
            var b = Beyan(kodlar: [("012", 1000m, 100m), ("022", 50m, 10m), ("302", 1000m, 10m)]);
            var s = Hesapla(Defter(), b, [.. TamEsleme, ("022", "360.03")]);
            Assert.Equal((HucreTonu.Bakilacak, "Defterde yok"), Durum(Hucre(s)));
            Assert.Contains(s.Konular, k => k.Aciklama.Contains("022 kodunun (10,00) bağlı olduğu 360.03"));
        }

        [Fact]
        public void Ayni_hesaba_bagli_kodlar_birlikte_karsilastirilir()
        {
            var h = Hucre(Hesapla(Defter(), Beyan(kodlar: [("012", 600m, 60m), ("014", 400m, 40m), ("302", 1000m, 10m)]), [.. TamEsleme, ("014", "360.01")], [BordroFisMutabakatiTests.Tam(1)]));
            Assert.Equal(HucreTonu.Tutuyor, h.Ton);
            Assert.StartsWith("012 + 014 · 360.01", h.BeyanTablosu!.Satirlar[0].Etiket);
            Assert.Contains("302 gayrisafisi", h.BordroTablosu!.Satirlar[0].Etiket);
            Assert.False(h.BordroTablosu.Satirlar[1].Sorunlu);   // 40 fark var ama başka ücret kodu var
            Assert.Contains(h.Notlar, n => n.Contains("başka ücret kodu"));
        }

        [Fact]
        public void Bordro_farki_kirmizi_terkinde_degil()
        {
            Assert.Equal((HucreTonu.Bakilacak, "Bordro farkı 100,00"), Durum(Hucre(Hesapla(Defter(), Beyan(kodlar: [("012", 900m, 100m), ("302", 900m, 10m)]), icmal: [BordroFisMutabakatiTests.Tam(1)]))));
            var h = Hucre(Hesapla(Defter(), Beyan(terkin: 100m, kodlar: [("012", 900m, 100m), ("302", 900m, 10m)]), icmal: [BordroFisMutabakatiTests.Tam(1)]));
            Assert.Equal((HucreTonu.Uyari, "İncelenmeli"), Durum(h));
            Assert.Contains("Terkin var", h.Aciklama);
            Assert.Contains("Bordro karşılaştırması: terkin var, incelenmeli.", h.Notlar);
            Assert.DoesNotContain(h.BordroTablosu!.Satirlar.Concat(h.BeyanTablosu!.Satirlar), s => s.Sorunlu);
        }

        [Fact]
        public void Sabit_damga_odeme_ya_da_tahakkuk_farki_sayilmaz()
        {
            var h = Hucre(Hesapla(Defter(939.70m), Beyan()));
            Assert.Equal(HucreTonu.Tutuyor, h.Ton);
            Assert.Equal([939.70m, null, 939.70m, null], h.BeyanTablosu!.Satirlar[^1].Tutarlar);
            Assert.DoesNotContain(h.Tablo!.Satirlar, s => s.Sorunlu);

            // Damga hesabına tahakkuk etmişse kod satırından ayrılır.
            h = Hucre(Hesapla(Defter(939.70m, ("770.09", 939.70m, 0m), ("360.02", 0m, 939.70m)), Beyan()));
            Assert.Equal(HucreTonu.Tutuyor, h.Ton);
            Assert.Equal([10m, 10m, 949.70m, 0m], h.BeyanTablosu!.Satirlar[1].Tutarlar);
            Assert.Equal(939.70m, h.BeyanTablosu.Satirlar[^1].Tutarlar[1]);

            Assert.Equal((HucreTonu.Bakilacak, "Fazla ödeme"), Durum(Hucre(Hesapla(Defter(900m), Beyan()))));
            Assert.Equal("Fazla ödeme", Hucre(Hesapla(Defter(939.70m), Beyan(prim: false))).Metin);   // primsizde 791,00
            Assert.Equal(HucreTonu.Tutuyor, Hucre(Hesapla(Defter(791m), Beyan(prim: false))).Ton);
        }

        [Fact]
        public void Tanimsiz_yilin_damgasi_turuncu_fark_gizlenmez_buyuk_fark_kirmizi()
        {
            var onay = new DateTime(2027, 1, 20);
            var h = Hucre(Hesapla(Defter(1100m), Beyan(onay: onay)));
            Assert.Equal((HucreTonu.Uyari, "Damga tanımlı değil"), Durum(h));
            Assert.Contains("Beyanname damgası tanımlı değil (2027). 1.100,00 fazlalık", h.Aciklama);
            Assert.Contains(h.Tablo!.Satirlar, s => s.Tutarlar[^1] == 1100m);
            Assert.Equal("Damga tanımlı değil", Hucre(Hesapla(Defter(), Beyan(onay: onay))).Metin);
            Assert.Equal((HucreTonu.Bakilacak, "Fazla ödeme"), Durum(Hucre(Hesapla(Defter(5000m), Beyan(onay: onay)))));
        }

        [Fact]
        public void Uc_aylik_belge_ceyregin_tamamina_baglanir_firma_kartinin_onune_gecer()
        {
            var v = new MuavinTestVerisi().BordroFisi("31.01", "1").BordroFisi("28.02", "2").BordroFisi("31.03", "3")
                .Fis("26.04", "4", "Ödeme", ("360.01", 300m, 0m), ("360.02", 30m, 0m), ("102.01", 0m, 330m)).SonaKadar(4);
            var s = Hesapla(v, Beyan(3, "3 AYLIK", kodlar: [("012", 3000m, 300m), ("302", 3000m, 30m)]), icmal: [.. Enumerable.Range(1, 3).Select(a => BordroFisMutabakatiTests.Tam(a))]);
            Assert.Equal((HucreTonu.Belirsiz, "Dönem sonunda"), Durum(Hucre(s, 1)));
            Assert.Contains(Hucre(s, 2).Notlar, n => n.Contains("dönem toplamı 330,00"));
            Assert.Equal((HucreTonu.Tutuyor, "✓ Tutuyor"), Durum(Hucre(s, 3)));
            Assert.Equal(3000m, Hucre(s, 3).BordroTablosu!.Satirlar[0].Tutarlar[1]);
            Assert.Contains(Hucre(s, 3).Notlar, n => n.Contains("belge esas alındı"));

            s = Hesapla(Defter(), Beyan(), donem: MuhtasarDonemi.UcAylik);   // aylık belge, 3 aylık kart
            Assert.Equal(HucreTonu.Tutuyor, Hucre(s).Ton);
            Assert.Contains(Hucre(s).Notlar, n => n.Contains("belge esas alındı"));
        }

        [Fact]
        public void Elle_tutar_toplamda_kullanilir()
            => Assert.Equal((HucreTonu.Bakilacak, "Fark -5,00"), Durum(Hucre(Hesapla(Defter(), Beyan(), elle: 115m))));
    }
}
