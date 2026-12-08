using CatalogService.Api.Features.KapanisKontrol.Domain;
using CatalogService.Api.Features.KapanisKontrol.Dtos;

namespace CatalogService.Api.Features.KapanisKontrol.Services
{
    /// <summary>
    /// Aylık kapanış matrisi ve firma görünümü — SAF (veritabanı yok). Hücre türü, yüzde,
    /// özel sütun ve özet sayaçları yalnız burada hesaplanır; istemci hesap yapmaz.
    ///
    /// Kurallar:
    ///  • Hücre "Açık" = atanmış VE dönemi gelmiş. Yalnız açık hücreler sayılır.
    ///  • Yüzde = Tamam / (açık − BuAyYok). Payda 0 ise yüzde yok.
    ///  • Atanmamış ya da dönem dışı ama kaydı olan hücre salt okunur gösterilir, sayılmaz.
    ///  • Grup filtresi kolonları, özel sütunu, yüzdeyi ve özeti birlikte daraltır.
    ///  • Pasif kalem yalnız o ay kaydı varsa görünür ve salt okunurdur; yüzdeye/özete girmez.
    /// </summary>
    public static class KapanisMatrisKurucu
    {
        public sealed record FirmaBilgi(int Id, string Ad);

        /// <param name="aktif">Kalem aktif mi. Pasif kalem asla açık değildir: kaydı varsa salt okunur, yoksa atanmamış gibi.</param>
        public static HucreTuru HucreTuruBul(bool atanmis, bool donemde, bool kayitVar, bool aktif = true)
        {
            if (aktif && atanmis && donemde) return HucreTuru.Acik;
            if (kayitVar) return HucreTuru.SaltOkunur;
            if (!aktif) return HucreTuru.Atanmamis;
            return atanmis ? HucreTuru.DonemDisi : HucreTuru.Atanmamis;
        }

        /// <summary>
        /// Kalem bu dönemin görünümüne girer mi? Aktif kalem her zaman; PASİF kalem yalnız gösterilen
        /// firmalardan birinde o ay kaydı varsa (salt okunur geçmiş). Kaydı olmayan ayda pasif kalem hiç görünmez.
        /// </summary>
        public static bool GorunurMu(KontrolKalemi k, IReadOnlySet<(int FirmaId, int KalemId)> kayitAnahtarlari,
                                     IEnumerable<int> firmaIdleri)
            => k.Aktif || firmaIdleri.Any(f => kayitAnahtarlari.Contains((f, k.Id)));

        public static int? Yuzde(int tamam, int payda)
            => payda > 0 ? (int)Math.Round(100m * tamam / payda, MidpointRounding.AwayFromZero) : null;

        public static MatrisKolonDto Kolon(KontrolKalemi k) => new()
        {
            KalemId = k.Id,
            Ad = k.Ad,
            HesapKodu = k.HesapKodu,
            KisaAd = k.KisaAd,
            Grup = k.Grup,
            Periyot = KapanisAyMaskesi.Aciklama(k.AyMaskesi),
            Aktif = k.Aktif
        };

        public static IEnumerable<KontrolKalemi> Sirala(IEnumerable<KontrolKalemi> kalemler)
            => kalemler.OrderBy(k => k.Grup).ThenBy(k => k.Sira).ThenBy(k => k.Id);

        /// <param name="kalemler">Bütün kalemler (pasifler dahil; görünürlük <see cref="GorunurMu"/>'da).</param>
        /// <param name="atamalar">(FirmaId, KalemId) çiftleri.</param>
        /// <param name="kayitlar">Bu yıl + ayın kayıtları.</param>
        public static MatrisDto Kur(int yil, int ay, KontrolGrubu? grup,
                                    IReadOnlyList<FirmaBilgi> firmalar,
                                    IReadOnlyList<KontrolKalemi> kalemler,
                                    IReadOnlySet<(int FirmaId, int KalemId)> atamalar,
                                    IReadOnlyList<AylikKapanisKontrol> kayitlar)
        {
            var kayit = kayitlar.ToDictionary(x => (x.FirmaId, x.KontrolKalemiId));
            var kayitAnahtarlari = kayit.Keys.ToHashSet();
            var firmaIdleri = firmalar.Select(f => f.Id).ToList();

            var kapsam = kalemler.Where(k => (grup is null || k.Grup == grup) && GorunurMu(k, kayitAnahtarlari, firmaIdleri)).ToList();
            var genel = Sirala(kapsam.Where(k => k.FirmaId is null)).ToList();

            var dto = new MatrisDto
            {
                Yil = yil,
                Ay = ay,
                Grup = grup,
                Kolonlar = genel.Select(Kolon).ToList()
            };

            foreach (var firma in firmalar)
            {
                var satir = new MatrisSatirDto { FirmaId = firma.Id, FirmaAdi = firma.Ad };

                foreach (var k in genel)
                {
                    kayit.TryGetValue((firma.Id, k.Id), out var r);
                    var tur = HucreTuruBul(atamalar.Contains((firma.Id, k.Id)), KapanisAyMaskesi.DonemdeMi(k.AyMaskesi, ay), r is not null, k.Aktif);
                    var durum = r?.Durum ?? KontrolDurumu.Bakilmadi;

                    satir.Hucreler.Add(new MatrisHucreDto
                    {
                        KalemId = k.Id,
                        Tur = tur,
                        Durum = tur is HucreTuru.Acik or HucreTuru.SaltOkunur ? durum : KontrolDurumu.Bakilmadi,
                        NotVar = !string.IsNullOrWhiteSpace(r?.Not),
                        Not = r?.Not,
                        GuncelleyenKullanici = r?.GuncelleyenKullanici,
                        GuncellemeTarihi = r?.GuncellemeTarihi
                    });

                    if (tur == HucreTuru.Acik) Say(dto.Ozet, satir, durum, ozel: false);
                }

                foreach (var k in kapsam.Where(k => k.FirmaId == firma.Id))
                {
                    kayit.TryGetValue((firma.Id, k.Id), out var r);
                    var tur = HucreTuruBul(atamalar.Contains((firma.Id, k.Id)), KapanisAyMaskesi.DonemdeMi(k.AyMaskesi, ay), r is not null, k.Aktif);
                    if (tur == HucreTuru.Acik) Say(dto.Ozet, satir, r?.Durum ?? KontrolDurumu.Bakilmadi, ozel: true);
                }

                satir.Yuzde = Yuzde(satir.Tamam, satir.Payda);
                if (satir.Payda > 0 && satir.Tamam == satir.Payda) dto.Ozet.BitenFirma++;
                dto.Satirlar.Add(satir);
            }

            dto.Ozet.FirmaSayisi = firmalar.Count;
            return dto;
        }

        private static void Say(KapanisOzetDto ozet, MatrisSatirDto satir, KontrolDurumu durum, bool ozel)
        {
            switch (durum)
            {
                case KontrolDurumu.Tamam: ozet.Tamam++; break;
                case KontrolDurumu.Sorunlu: ozet.Sorunlu++; break;
                case KontrolDurumu.BuAyYok: ozet.BuAyYok++; break;
                default: ozet.Bakilmadi++; break;
            }

            if (durum == KontrolDurumu.BuAyYok) return;   // paydaya girmez

            satir.Payda++;
            if (ozel) satir.OzelToplam++;
            if (durum != KontrolDurumu.Tamam) return;
            satir.Tamam++;
            if (ozel) satir.OzelTamam++;
        }

        /// <summary>
        /// Firmanın o aydaki kalemleri: açık hücreler + salt okunur geçmiş kayıtlar. Dönem dışı
        /// ve atanmamış (kaydı olmayan) kalemler listelenmez. Sıra: grup, sıra, Id.
        /// </summary>
        /// <param name="kalemler">Genel + bu firmanın özel kalemleri, pasifler dahil (pasif yalnız kaydı varsa salt okunur listelenir).</param>
        public static FirmaGorunumDto Firma(int yil, int ay, FirmaBilgi firma,
                                            IReadOnlyList<KontrolKalemi> kalemler,
                                            IReadOnlySet<int> atananKalemIdleri,
                                            IReadOnlyList<AylikKapanisKontrol> kayitlar)
        {
            var kayit = kayitlar.Where(x => x.FirmaId == firma.Id).ToDictionary(x => x.KontrolKalemiId);
            var dto = new FirmaGorunumDto { FirmaId = firma.Id, FirmaAdi = firma.Ad, Yil = yil, Ay = ay };

            foreach (var k in Sirala(kalemler.Where(k => k.FirmaId is null || k.FirmaId == firma.Id)))
            {
                kayit.TryGetValue(k.Id, out var r);
                var tur = HucreTuruBul(atananKalemIdleri.Contains(k.Id), KapanisAyMaskesi.DonemdeMi(k.AyMaskesi, ay), r is not null, k.Aktif);
                if (tur is not (HucreTuru.Acik or HucreTuru.SaltOkunur)) continue;

                var durum = r?.Durum ?? KontrolDurumu.Bakilmadi;
                dto.Satirlar.Add(new FirmaKalemSatirDto
                {
                    KalemId = k.Id,
                    Ad = k.Ad,
                    HesapKodu = k.HesapKodu,
                    KisaAd = k.KisaAd,
                    Grup = k.Grup,
                    Periyot = KapanisAyMaskesi.Aciklama(k.AyMaskesi),
                    FirmayaOzel = k.FirmaId is not null,
                    SaltOkunur = tur == HucreTuru.SaltOkunur,
                    Durum = durum,
                    Not = r?.Not,
                    GuncelleyenKullanici = r?.GuncelleyenKullanici,
                    GuncellemeTarihi = r?.GuncellemeTarihi
                });

                if (tur != HucreTuru.Acik || durum == KontrolDurumu.BuAyYok) continue;
                dto.Payda++;
                if (durum == KontrolDurumu.Tamam) dto.Tamam++;
            }

            dto.Yuzde = Yuzde(dto.Tamam, dto.Payda);
            return dto;
        }
    }
}
