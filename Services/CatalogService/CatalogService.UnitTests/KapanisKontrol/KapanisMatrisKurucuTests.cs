using CatalogService.Api.Features.KapanisKontrol.Domain;
using CatalogService.Api.Features.KapanisKontrol.Dtos;
using CatalogService.Api.Features.KapanisKontrol.Services;
using Xunit;

namespace CatalogService.UnitTests.KapanisKontrol
{
    public class KapanisMatrisKurucuTests
    {
        private static readonly KapanisMatrisKurucu.FirmaBilgi A = new(1, "A");
        private static readonly KapanisMatrisKurucu.FirmaBilgi B = new(2, "B");

        private static KontrolKalemi Kalem(int id, int maske = KapanisAyMaskesi.Aylik, int? firmaId = null,
                                           KontrolGrubu grup = KontrolGrubu.HesapKontrolu)
            => new() { Id = id, Ad = $"K{id}", KisaAd = $"K{id}", Grup = grup, AyMaskesi = maske, FirmaId = firmaId, Sira = id, Aktif = true };

        private static AylikKapanisKontrol Kayit(int firmaId, int kalemId, KontrolDurumu durum, string? not = null)
            => new() { FirmaId = firmaId, Yil = 2026, Ay = 3, KontrolKalemiId = kalemId, Durum = durum, Not = not };

        [Theory]
        [InlineData(KapanisAyMaskesi.Aylik, 1, true)]
        [InlineData(KapanisAyMaskesi.UcAltiDokuz, 3, true)]
        [InlineData(KapanisAyMaskesi.UcAltiDokuz, 6, true)]
        [InlineData(KapanisAyMaskesi.UcAltiDokuz, 9, true)]
        [InlineData(KapanisAyMaskesi.UcAltiDokuz, 12, false)]
        [InlineData(KapanisAyMaskesi.SadeceAralik, 12, true)]
        [InlineData(KapanisAyMaskesi.SadeceAralik, 11, false)]
        public void DonemdeMi_maskeyi_ay_bazinda_okur(int maske, int ay, bool beklenen)
            => Assert.Equal(beklenen, KapanisAyMaskesi.DonemdeMi(maske, ay));

        [Fact]
        public void Hucre_turleri_ve_yuzde_BuAyYok_paydaya_girmez()
        {
            var kalemler = new List<KontrolKalemi>
            {
                Kalem(1), Kalem(2), Kalem(3),
                Kalem(4, KapanisAyMaskesi.SadeceAralik),   // mart: dönem dışı
                Kalem(5)                                     // A'ya atanmamış
            };
            var atamalar = new HashSet<(int, int)> { (1, 1), (1, 2), (1, 3), (1, 4) };
            var kayitlar = new List<AylikKapanisKontrol>
            {
                Kayit(1, 1, KontrolDurumu.Tamam),
                Kayit(1, 2, KontrolDurumu.BuAyYok, "kapalı"),
                // 3: kayıt yok → Bakılmadı
            };

            var m = KapanisMatrisKurucu.Kur(2026, 3, null, new[] { A }, kalemler, atamalar, kayitlar);
            var s = m.Satirlar.Single();

            Assert.Equal(new[] { HucreTuru.Acik, HucreTuru.Acik, HucreTuru.Acik, HucreTuru.DonemDisi, HucreTuru.Atanmamis },
                         s.Hucreler.Select(h => h.Tur));
            Assert.True(s.Hucreler[1].NotVar);
            Assert.Equal(1, s.Tamam);
            Assert.Equal(2, s.Payda);          // 1 Tamam + 1 Bakılmadı; BuAyYok yok
            Assert.Equal(50, s.Yuzde);
            Assert.Equal(1, m.Ozet.Tamam);
            Assert.Equal(1, m.Ozet.Bakilmadi);
            Assert.Equal(1, m.Ozet.BuAyYok);
            Assert.Equal(0, m.Ozet.BitenFirma);
        }

        [Fact]
        public void Atamasi_kalkmis_kayit_salt_okunur_ve_sayilmaz()
        {
            var m = KapanisMatrisKurucu.Kur(2026, 3, null, new[] { A }, new[] { Kalem(1) },
                new HashSet<(int, int)>(), new[] { Kayit(1, 1, KontrolDurumu.Sorunlu) });

            var h = m.Satirlar.Single().Hucreler.Single();
            Assert.Equal(HucreTuru.SaltOkunur, h.Tur);
            Assert.Equal(KontrolDurumu.Sorunlu, h.Durum);
            Assert.Equal(0, m.Satirlar.Single().Payda);
            Assert.Null(m.Satirlar.Single().Yuzde);
            Assert.Equal(0, m.Ozet.Sorunlu);
        }

        [Fact]
        public void Ozel_kalem_kolon_olmaz_ozel_sutunda_ve_yuzdede_sayilir_bitti_firma()
        {
            var kalemler = new[] { Kalem(1), Kalem(9, firmaId: 1) };
            var atamalar = new HashSet<(int, int)> { (1, 1), (1, 9), (2, 1) };
            var kayitlar = new[] { Kayit(1, 1, KontrolDurumu.Tamam), Kayit(1, 9, KontrolDurumu.Tamam) };

            var m = KapanisMatrisKurucu.Kur(2026, 3, null, new[] { A, B }, kalemler, atamalar, kayitlar);

            Assert.Single(m.Kolonlar);
            var a = m.Satirlar.Single(x => x.FirmaId == 1);
            Assert.Equal((1, 1), (a.OzelTamam, a.OzelToplam));
            Assert.Equal(100, a.Yuzde);
            var b = m.Satirlar.Single(x => x.FirmaId == 2);
            Assert.Equal((0, 0), (b.OzelTamam, b.OzelToplam));
            Assert.Equal(0, b.Yuzde);
            Assert.Equal(1, m.Ozet.BitenFirma);
            Assert.Equal(2, m.Ozet.FirmaSayisi);
        }

        [Fact]
        public void Grup_filtresi_kolonlari_ve_sayaclari_daraltir()
        {
            var kalemler = new[] { Kalem(1), Kalem(2, grup: KontrolGrubu.Beyan, maske: KapanisAyMaskesi.UcAltiDokuz) };
            var atamalar = new HashSet<(int, int)> { (1, 1), (1, 2) };

            var m = KapanisMatrisKurucu.Kur(2026, 3, KontrolGrubu.Beyan, new[] { A }, kalemler, atamalar, Array.Empty<AylikKapanisKontrol>());

            Assert.Equal(2, m.Kolonlar.Single().KalemId);
            Assert.Equal(1, m.Satirlar.Single().Payda);
        }

        [Fact]
        public void Firma_gorunumu_donem_disi_ve_atanmamisi_gostermez_gecmis_kaydi_salt_okunur_gosterir()
        {
            var kalemler = new[] { Kalem(1), Kalem(2, KapanisAyMaskesi.SadeceAralik), Kalem(3), Kalem(4), Kalem(9, firmaId: 1) };
            var atanan = new HashSet<int> { 1, 2, 9 };
            var kayitlar = new[] { Kayit(1, 4, KontrolDurumu.Tamam), Kayit(1, 9, KontrolDurumu.Sorunlu) };

            var f = KapanisMatrisKurucu.Firma(2026, 3, A, kalemler, atanan, kayitlar);

            Assert.Equal(new[] { 1, 4, 9 }, f.Satirlar.Select(x => x.KalemId));
            Assert.True(f.Satirlar.Single(x => x.KalemId == 4).SaltOkunur);
            Assert.True(f.Satirlar.Single(x => x.KalemId == 9).FirmayaOzel);
            Assert.Equal(2, f.Payda);
            Assert.Equal(0, f.Tamam);
        }

        [Fact]
        public void Pasif_kalem_yalniz_kaydi_olan_ayda_salt_okunur_gorunur_ve_sayilmaz()
        {
            var pasif = Kalem(2);
            pasif.Aktif = false;
            var pasifOzel = Kalem(9, firmaId: 1);
            pasifOzel.Aktif = false;
            var kalemler = new[] { Kalem(1), pasif, pasifOzel };
            var atamalar = new HashSet<(int, int)> { (1, 1), (1, 2), (2, 1), (2, 2), (1, 9) };

            // Kaydı olan ay: pasif kolon görünür; kaydı olan hücre salt okunur, olmayan atanmamış gibi.
            var kayitli = KapanisMatrisKurucu.Kur(2026, 3, null, new[] { A, B }, kalemler, atamalar,
                new[] { Kayit(1, 2, KontrolDurumu.Tamam), Kayit(1, 9, KontrolDurumu.Tamam) });

            Assert.Equal(new[] { 1, 2 }, kayitli.Kolonlar.Select(k => k.KalemId));
            Assert.False(kayitli.Kolonlar[1].Aktif);
            var a = kayitli.Satirlar.Single(x => x.FirmaId == 1);
            var b = kayitli.Satirlar.Single(x => x.FirmaId == 2);
            Assert.Equal(HucreTuru.SaltOkunur, a.Hucreler[1].Tur);
            Assert.Equal(KontrolDurumu.Tamam, a.Hucreler[1].Durum);
            Assert.Equal(HucreTuru.Atanmamis, b.Hucreler[1].Tur);
            Assert.Equal((0, 1), (a.Tamam, a.Payda));           // yalnız aktif kalem 1 sayılır
            Assert.Equal((0, 0), (a.OzelTamam, a.OzelToplam));  // pasif özel kalem sayılmaz
            Assert.Equal(0, kayitli.Ozet.Tamam);

            // Kaydı olmayan ay: pasif kolon hiç yok.
            var kayitsiz = KapanisMatrisKurucu.Kur(2026, 4, null, new[] { A, B }, kalemler, atamalar, Array.Empty<AylikKapanisKontrol>());
            Assert.Equal(new[] { 1 }, kayitsiz.Kolonlar.Select(k => k.KalemId));

            // Firma görünümü aynı kural: kaydı varsa salt okunur satır, yoksa yok.
            var f = KapanisMatrisKurucu.Firma(2026, 3, A, kalemler, new HashSet<int> { 1, 2, 9 },
                new[] { Kayit(1, 2, KontrolDurumu.Sorunlu) });
            Assert.Equal(new[] { 1, 2 }, f.Satirlar.Select(x => x.KalemId));
            Assert.True(f.Satirlar.Single(x => x.KalemId == 2).SaltOkunur);
            Assert.Equal(1, f.Payda);

            Assert.Equal(HucreTuru.SaltOkunur, KapanisMatrisKurucu.HucreTuruBul(true, true, kayitVar: true, aktif: false));
            Assert.Equal(HucreTuru.Atanmamis, KapanisMatrisKurucu.HucreTuruBul(true, true, kayitVar: false, aktif: false));
        }

        [Fact]
        public void Periyot_aciklamasi()
        {
            Assert.Equal("Aylık", KapanisAyMaskesi.Aciklama(KapanisAyMaskesi.Aylik));
            Assert.Equal("3-6-9", KapanisAyMaskesi.Aciklama(KapanisAyMaskesi.UcAltiDokuz));
            Assert.Equal("Sadece Aralık", KapanisAyMaskesi.Aciklama(KapanisAyMaskesi.SadeceAralik));
            Assert.Equal("Oca, Tem", KapanisAyMaskesi.Aciklama(1 | (1 << 6)));
        }
    }
}
