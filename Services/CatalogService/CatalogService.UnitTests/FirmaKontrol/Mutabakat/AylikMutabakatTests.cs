using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.UnitTests.FirmaKontrol.Mutabakat
{
    public class AylikMutabakatTests
    {
        private static AylikMutabakatDto Hesapla(MuavinTestVerisi? v, IReadOnlyCollection<BordroIcmalAyDto>? icmal = null,
            MuhtasarDonemi donem = MuhtasarDonemi.Aylik, AylikBeyanTutari[]? beyan = null, AylikEkstreBakiyesi[]? ekstre = null) =>
            AylikMutabakatHesaplayici.Hesapla(new(MuavinTestVerisi.Yil, v?.Defter(), icmal ?? [], BordroFisMutabakatiTests.Esleme(), donem, beyan ?? [], ekstre ?? []));

        private static MutabakatHucresiDto Hucre(AylikMutabakatDto s, int ay, MutabakatTuru tur) => s.Aylar[ay - 1].Hucreler[(int)tur];
        private static (HucreTonu, string) Durum(AylikMutabakatDto s, int ay, MutabakatTuru tur) => (Hucre(s, ay, tur).Ton, Hucre(s, ay, tur).Metin);
        private static AylikEkstreBakiyesi Ekstre(int ay, string kod, decimal b) => new() { Ay = ay, HesapKodu = HesapKodlari.Normalize(kod), Bakiye = b };

        // ── KDV ──

        private static MuavinTestVerisi Acilis(params (string, decimal, decimal)[] satirlar) => new MuavinTestVerisi().Fis("01.01", "1", "AÇILIŞ FİŞİ", satirlar);

        [Fact]
        public void Devreden_KDV_acilistan_gelir_iade_net_alinir_ve_beyan_girilince_yesil_olur()
        {
            var v = Acilis(("190.01", 100m, 0m), ("500.01", 0m, 100m))
                .Fis("10.01", "2", "Alış", ("191.01", 50m, 0m), ("320.01", 0m, 50m))
                .Fis("12.01", "3", "Alıştan iade", ("320.01", 10m, 0m), ("191.01", 0m, 10m))
                .Fis("20.01", "4", "Satış", ("120.01", 30m, 0m), ("391.01", 0m, 30m))
                .Fis("31.01", "5", "KDV tahakkuku", ("391.01", 30m, 0m), ("190.01", 10m, 0m), ("191.01", 0m, 40m));

            Assert.Equal((HucreTonu.DefterTutuyor, "Defter tutuyor"), Durum(Hesapla(v), 1, MutabakatTuru.Kdv));
            Assert.True(Hucre(Hesapla(v), 1, MutabakatTuru.Kdv).BeyanTablosu!.Satirlar[3].Girilmedi);
            Assert.Equal((HucreTonu.Tutuyor, "✓ Tutuyor"), Durum(Hesapla(v, beyan: [new() { Ay = 1, KdvDevreden = 110m }]), 1, MutabakatTuru.Kdv));

            var farkli = Hesapla(v, beyan: [new() { Ay = 1, KdvDevreden = 105m }]);
            Assert.Equal((HucreTonu.Bakilacak, "Fark 5,00"), Durum(farkli, 1, MutabakatTuru.Kdv));
            Assert.Single(farkli.Konular);
        }

        [Fact]
        public void Odenecek_KDV_ve_yalniz_ilgisiz_alan_girilmisse_yesil_olmaz()
        {
            var v = new MuavinTestVerisi()
                .Fis("10.02", "2", "Satış", ("120.01", 90m, 0m), ("391.01", 0m, 90m))
                .Fis("11.02", "3", "Alış", ("191.01", 40m, 0m), ("320.01", 0m, 40m))
                .Fis("28.02", "4", "KDV tahakkuku", ("391.01", 90m, 0m), ("191.01", 0m, 40m), ("360.10", 0m, 50m));
            Assert.Equal(HucreTonu.DefterTutuyor, Hucre(Hesapla(v), 2, MutabakatTuru.Kdv).Ton);
            Assert.Equal(HucreTonu.DefterTutuyor, Hucre(Hesapla(v, beyan: [new() { Ay = 2, KdvDevreden = 0m }]), 2, MutabakatTuru.Kdv).Ton);
            Assert.Equal(HucreTonu.Tutuyor, Hucre(Hesapla(v, beyan: [new() { Ay = 2, KdvOdenecek = 50m }]), 2, MutabakatTuru.Kdv).Ton);
        }

        [Fact]
        public void Eksik_KDV_fisi_kirmizi_hareketsiz_ay_ve_yarim_ay_gri()
        {
            var v = new MuavinTestVerisi()
                .Fis("10.02", "2", "Alış", ("191.01", 40m, 0m), ("320.01", 0m, 40m))
                .Fis("05.04", "3", "Satış", ("120.01", 90m, 0m), ("391.01", 0m, 90m));
            var s = Hesapla(v);
            Assert.Equal((HucreTonu.Bakilacak, "Fiş yok"), Durum(s, 2, MutabakatTuru.Kdv));
            var konu = Assert.Single(s.Konular, k => k.Tur == MutabakatTuru.Kdv);
            Assert.Equal(("Şubat KDV tahakkuk fişini kes", "Devreden KDV 40,00 olmalı."), (konu.Baslik, konu.Aciklama));
            Assert.Equal((HucreTonu.Belirsiz, "Kayıt yok"), Durum(s, 3, MutabakatTuru.Kdv));
            Assert.Equal((HucreTonu.Belirsiz, "Ay tamamlanmadı"), Durum(s, 4, MutabakatTuru.Kdv));
            Assert.Equal((HucreTonu.Belirsiz, "Muavin yok"), Durum(s, 5, MutabakatTuru.Kdv));
        }

        [Fact]
        public void Yanlis_KDV_fisi_fark_verir_diger_KDV_hesabi_uyarilir()
        {
            var v = new MuavinTestVerisi()
                .Fis("10.01", "2", "Alış", ("191.01", 40m, 0m), ("192.01", 7m, 0m), ("320.01", 0m, 47m))
                .Fis("31.01", "3", "KDV tahakkuku", ("190.01", 35m, 0m), ("191.01", 0m, 35m));
            var s = Hesapla(v);
            Assert.Equal((HucreTonu.Bakilacak, "Fark -5,00"), Durum(s, 1, MutabakatTuru.Kdv));
            Assert.Contains(s.Uyarilar, u => u.Contains("192.01") && u.Contains("ayrıca incelenmeli"));
        }

        // ── Muhtasar ve SGK ──

        private static MuavinTestVerisi Odeme(MuavinTestVerisi v, string tarih, string no, params (string Hesap, decimal Tutar)[] satirlar) =>
            v.Fis(tarih, no, "Vergi ödemesi", [.. satirlar.Select(x => (x.Hesap, x.Tutar, 0m)), ("102.01", 0m, satirlar.Sum(x => x.Tutar))]);

        [Fact]
        public void Dogru_odeme_defter_tutuyor_beyan_girilince_yesil_son_ay_odenecek()
        {
            var v = new MuavinTestVerisi().BordroFisi("31.01", "1");
            Odeme(v, "26.02", "2", ("360.01", 100m), ("360.02", 10m), ("361.01", 270m), ("361.02", 30m)).BordroFisi("28.02", "3");

            var s = Hesapla(v);
            Assert.Equal((HucreTonu.DefterTutuyor, "Defter tutuyor"), Durum(s, 1, MutabakatTuru.Muhtasar));
            Assert.Equal((HucreTonu.DefterTutuyor, "Defter tutuyor"), Durum(s, 1, MutabakatTuru.Sgk));
            Assert.Equal((HucreTonu.Belirsiz, "Mart'ta ödenecek"), Durum(s, 2, MutabakatTuru.Muhtasar));
            Assert.Contains(Hucre(s, 1, MutabakatTuru.Muhtasar).Notlar, n => n.Contains("varsayılan"));

            var b = Hesapla(v, beyan: [new() { Ay = 1, MuhtasarToplam = 110m, SgkToplam = 290m }, new() { Ay = 2, MuhtasarToplam = 110m }]);
            Assert.Equal(HucreTonu.Tutuyor, Hucre(b, 1, MutabakatTuru.Muhtasar).Ton);
            Assert.Equal((HucreTonu.Bakilacak, "Fark 10,00"), Durum(b, 1, MutabakatTuru.Sgk));
            Assert.Equal(HucreTonu.Belirsiz, Hucre(b, 2, MutabakatTuru.Muhtasar).Ton);   // ödenmeden yeşil olmaz
        }

        [Fact]
        public void Dagilimi_yanlis_odeme_fisi_ve_hesaplari_gosterir()
        {
            var v = new MuavinTestVerisi().BordroFisi("30.11", "1");
            Odeme(v, "26.12", "77", ("360.01", 110m), ("361.01", 270m), ("361.02", 30m)).BordroFisi("31.12", "3");
            var s = Hesapla(v);
            var h = Hucre(s, 11, MutabakatTuru.Muhtasar);
            Assert.Equal((HucreTonu.Bakilacak, "Dağılım yanlış"), (h.Ton, h.Metin));
            Assert.Contains(h.Notlar, n => n.Contains("Fiş 77") && n.Contains("360.02 hesabına 10,00"));
            Assert.Equal("Ocak'ta ödenecek", Hucre(s, 12, MutabakatTuru.Sgk).Metin);
        }

        [Fact]
        public void Odenmemis_vergi_acik_yalniz_fazla_odeme_fazla()
        {
            var v = new MuavinTestVerisi().BordroFisi("31.01", "1");
            Odeme(v, "20.02", "2", ("361.01", 285m), ("361.02", 30m)).SonaKadar(2);
            var s = Hesapla(v);
            Assert.Equal((HucreTonu.Bakilacak, "Açık tutar"), Durum(s, 1, MutabakatTuru.Muhtasar));
            Assert.Equal((HucreTonu.Bakilacak, "Fazla ödeme"), Durum(s, 1, MutabakatTuru.Sgk));
        }

        [Fact]
        public void Uc_aylik_muhtasar_ara_aylar_donem_sonunda_toplam_birlikte()
        {
            var v = new MuavinTestVerisi().BordroFisi("31.01", "1").BordroFisi("28.02", "2").BordroFisi("31.03", "3");
            Odeme(v, "26.04", "4", ("360.01", 300m), ("360.02", 30m)).SonaKadar(4);
            var s = Hesapla(v, donem: MuhtasarDonemi.UcAylik, beyan: [new() { Ay = 3, MuhtasarToplam = 330m }]);
            Assert.Equal((HucreTonu.Belirsiz, "Dönem sonunda"), Durum(s, 1, MutabakatTuru.Muhtasar));
            Assert.Equal((HucreTonu.Belirsiz, "Dönem sonunda"), Durum(s, 2, MutabakatTuru.Muhtasar));
            Assert.Equal((HucreTonu.Tutuyor, "✓ Tutuyor"), Durum(s, 3, MutabakatTuru.Muhtasar));
            Assert.Equal("Açık tutar", Hucre(s, 1, MutabakatTuru.Sgk).Metin);   // SGK her ay ödenir
        }

        // ── Banka ──

        [Fact]
        public void Banka_ekstre_girilmemis_tutan_farkli_eksi_bakiye_ve_doviz()
        {
            var v = new MuavinTestVerisi()
                .Fis("10.01", "1", "Tahsilat", ("102.01", 100m, 0m), ("120.01", 0m, 100m))
                .Fis("10.02", "2", "Ödeme", ("320.01", 150m, 0m), ("102.01", 0m, 150m))
                .Fis("10.03", "3", "Döviz", ("102.02", 500m, 0m), ("102.01", 60m, 0m), ("120.01", 0m, 560m)).SonaKadar(3);
            Assert.Equal((HucreTonu.Belirsiz, "Ekstre yok"), Durum(Hesapla(v), 1, MutabakatTuru.Banka));

            var s = Hesapla(v, ekstre: [Ekstre(1, "102.01", 100m), Ekstre(2, "102.01", -50m), Ekstre(3, "102.01", 10m)]);
            Assert.Equal((HucreTonu.Tutuyor, "✓ Tutuyor"), Durum(s, 1, MutabakatTuru.Banka));
            Assert.Equal((HucreTonu.Bakilacak, "Alacak bakiyesi"), Durum(s, 2, MutabakatTuru.Banka));
            Assert.Equal((HucreTonu.DefterTutuyor, "TL tutuyor"), Durum(s, 3, MutabakatTuru.Banka));
            Assert.Contains("döviz muavini gerekir", Hucre(s, 3, MutabakatTuru.Banka).Tablo!.Satirlar[1].Etiket);
            Assert.Single(Hucre(s, 3, MutabakatTuru.Banka).Girisler);

            Assert.Equal("Fark -5,00", Hucre(Hesapla(v, ekstre: [Ekstre(1, "102.01", 105m)]), 1, MutabakatTuru.Banka).Metin);
        }

        [Theory]
        [InlineData("Örnek Bank USD", true)]
        [InlineData("Örnek Bank Euro Hesabı", true)]
        [InlineData("Örnek Bank 1234-EUR", true)]
        [InlineData("Neuropa Şubesi TL", false)]
        [InlineData("Eurobank TL", false)]
        public void Doviz_hesabi_adindan(string ad, bool doviz) => Assert.Equal(doviz, AylikMutabakatHesaplayici.DovizHesabiMi(ad));

        // ── Bordro ve genel ──

        [Fact]
        public void Bordro_sutunu_Bordro_Mutabakatiyla_ayni_sonucu_verir()
        {
            BordroIcmalAyDto[] icmal = [BordroFisMutabakatiTests.Tam(1), BordroFisMutabakatiTests.Tam(2), BordroFisMutabakatiTests.Tam(3)];
            icmal[1].Net += 9.38m;
            var s = Hesapla(new MuavinTestVerisi().BordroFisi("31.01", "1").BordroFisi("28.02", "2").SonaKadar(3).BordroFisi("30.04", "4"), icmal);
            Assert.Equal((HucreTonu.Tutuyor, "✓ Tutuyor"), Durum(s, 1, MutabakatTuru.Bordro));
            Assert.Equal((HucreTonu.Bakilacak, "Fark -9,38"), Durum(s, 2, MutabakatTuru.Bordro));
            Assert.Equal((HucreTonu.Bakilacak, "Fiş yok"), Durum(s, 3, MutabakatTuru.Bordro));
            Assert.Equal((HucreTonu.Belirsiz, "Bordro yok"), Durum(s, 4, MutabakatTuru.Bordro));
        }

        [Fact]
        public void Eslestirme_yapilmamis_ve_hic_fis_bulunamamissa_kirmizi_degil_gri()
        {
            var e = BordroFisMutabakatiTests.Esleme();
            (e.GiderHesaplari, e.VarsayilanMi) = (["770"], true);
            var s = AylikMutabakatHesaplayici.Hesapla(new(2026, new MuavinTestVerisi().BordroFisi("31.01", "1").Defter(), [BordroFisMutabakatiTests.Tam(1)], e, default, [], []));
            Assert.Equal((HucreTonu.Belirsiz, "Eşleştirme yok"), Durum(s, 1, MutabakatTuru.Bordro));
            Assert.DoesNotContain(s.Konular, k => k.Tur == MutabakatTuru.Bordro);
        }

        [Fact]
        public void Muavin_yoksa_her_hucre_gri()
        {
            var s = Hesapla(null, [BordroFisMutabakatiTests.Tam(1)], beyan: [new() { Ay = 1, KdvDevreden = 1m }]);
            Assert.All(s.Aylar.SelectMany(a => a.Hucreler), h => Assert.Equal((HucreTonu.Belirsiz, "Muavin yok"), (h.Ton, h.Metin)));
            Assert.Equal((1, 1, 0), (s.BordroAySayisi, s.BeyanAySayisi, s.EkstreAySayisi));
        }

        // ── Saklama ──

        [Fact]
        public async Task Girilen_tutar_saklanir_null_siler_gecersiz_alan_reddedilir()
        {
            var ad = $"aylik-{Guid.NewGuid():N}";
            CatalogContext Ctx() => new(new DbContextOptionsBuilder<CatalogContext>().UseInMemoryDatabase(ad).Options, new FixedTenantAccessor("201"));
            await using (var db = Ctx()) { db.Firmalar.Add(new Firma { Id = 1, Unvan = "Örnek" }); await db.SaveChangesAsync(); }
            AylikMutabakatService Servis() { var db = Ctx(); return new(db, new LucaMuaviniService(db), new BordroMutabakatService(db)); }

            await Servis().BeyanKaydetAsync(1, 2026, 3, new() { Alan = "KdvDevreden", Tutar = 12.345m });
            await Servis().BeyanKaydetAsync(1, 2026, 3, new() { Alan = "SgkToplam", Tutar = 5m });
            await Servis().EkstreKaydetAsync(1, 2026, 3, new() { HesapKodu = "102.01.001", Tutar = -7m });
            await using (var db = Ctx())
            {
                var b = Assert.Single(db.AylikBeyanTutarlari);
                Assert.Equal((12.35m, 5m, null), (b.KdvDevreden, b.SgkToplam, b.KdvOdenecek));
                Assert.Equal(("102 01 001", -7m), (db.AylikEkstreBakiyeleri.Single().HesapKodu, db.AylikEkstreBakiyeleri.Single().Bakiye));
            }

            await Servis().BeyanKaydetAsync(1, 2026, 3, new() { Alan = "KdvDevreden" });
            await Servis().BeyanKaydetAsync(1, 2026, 3, new() { Alan = "SgkToplam" });
            await Servis().EkstreKaydetAsync(1, 2026, 3, new() { HesapKodu = "102 01 001" });
            await using (var db = Ctx()) Assert.True(!db.AylikBeyanTutarlari.Any() && !db.AylikEkstreBakiyeleri.Any());

            await Assert.ThrowsAsync<ArgumentException>(() => Servis().BeyanKaydetAsync(1, 2026, 3, new() { Alan = "FirmaId", Tutar = 1m }));
            await Assert.ThrowsAsync<ArgumentException>(() => Servis().EkstreKaydetAsync(1, 2026, 3, new() { HesapKodu = "1020", Tutar = 1m }));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => Servis().HesaplaAsync(99, 2026));
        }
    }
}
