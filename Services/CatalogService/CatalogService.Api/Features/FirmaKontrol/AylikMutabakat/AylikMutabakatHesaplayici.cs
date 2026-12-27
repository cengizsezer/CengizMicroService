using System.Text.RegularExpressions;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Features.Firmalar.Domain;
using static CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.MutabakatMetni;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat
{
    /// <summary>Hesabın girdileri. <paramref name="Defter"/> null: muavin yüklenmemiş.</summary>
    public sealed record AylikMutabakatGirdisi(
        int Yil,
        MuavinDefteri? Defter,
        IReadOnlyCollection<BordroIcmalAyDto> Icmal,
        BordroHesapEslemesiDto Esleme,
        MuhtasarDonemi MuhtasarDonemi,
        IReadOnlyCollection<AylikBeyanTutari> Beyanlar,
        IReadOnlyCollection<AylikEkstreBakiyesi> Ekstreler);

    /// <summary>
    /// Aylık Mutabakat: 12 ay × Banka, KDV, Muhtasar, SGK, Bordro — TEK hesap yeri. Saf; DB ve ekran bilmez.
    /// Yeşil ("✓ Tutuyor") yalnız defter, girilen beyan/ekstre ile de tutuyorsa verilir; yalnız defter kontrol
    /// edilebildiyse "Defter tutuyor", kontrol edilemiyorsa gri.
    /// </summary>
    public static class AylikMutabakatHesaplayici
    {
        /// <summary>Muhtasar ve KDV ertesi ayın 26-28'ine kadar ödenir.</summary>
        private const int MuhtasarVadeGunu = 26;

        private static readonly Regex DovizAdi = new(
            "(?<![A-Z])(USD|EURO?|GBP|CHF|JPY|CAD|AUD|SEK|NOK|DKK|SAR|RUB|CNY|DOLAR|STERLIN|AVRO|YEN)(?![A-Z])", RegexOptions.Compiled);

        public static bool DovizHesabiMi(string hesapAdi) => DovizAdi.IsMatch(SadeMetin.Yap(hesapAdi));

        public static AylikMutabakatDto Hesapla(AylikMutabakatGirdisi g)
        {
            var sonuc = new AylikMutabakatDto
            {
                Yil = g.Yil,
                BordroAySayisi = g.Icmal.Select(a => a.Ay).Distinct().Count(),
                BeyanAySayisi = g.Beyanlar.Count(b => !b.Bos),
                EkstreAySayisi = g.Ekstreler.Select(e => e.Ay).Distinct().Count(),
            };

            var h = new Hesap(g, sonuc);
            for (var ay = 1; ay <= 12; ay++)
                sonuc.Aylar.Add(new AylikMutabakatAyDto { Ay = ay, Hucreler = [h.Banka(ay), h.Kdv(ay), h.Muhtasar(ay), h.Sgk(ay), h.Bordro(ay)] });
            h.GenelUyarilar();
            return sonuc;
        }

        private sealed class Hesap
        {
            private readonly AylikMutabakatGirdisi _g;
            private readonly AylikMutabakatDto _sonuc;
            private readonly MuavinDefteri? _d;
            private readonly BordroAyAyDto? _bordro;
            private readonly Func<MuavinFisi, bool> _bordroFisiMi;
            private readonly IReadOnlyList<string> _bankalar = [], _odenecekKdv = [], _muhtasar = [], _sgk = [];

            public Hesap(AylikMutabakatGirdisi g, AylikMutabakatDto sonuc)
            {
                (_g, _sonuc, _d) = (g, sonuc, g.Defter);
                _bordroFisiMi = BordroFisMutabakati.BordroFisiMi(g.Esleme);
                if (_d is null) return;
                _bordro = BordroFisMutabakati.Hesapla(_d, g.Icmal, g.Esleme);
                _bankalar = _d.AltHesaplar("102");
                _odenecekKdv = VergiHesaplari.OdenecekKdv(_d, g.Esleme);
                _muhtasar = VergiHesaplari.Muhtasar(_d, g.Esleme);
                _sgk = VergiHesaplari.Sgk(_d, g.Esleme);
            }

            private AylikBeyanTutari? Beyan(int ay) => _g.Beyanlar.FirstOrDefault(b => b.Ay == ay);

            private void Konu(int ay, MutabakatTuru tur, string baslik, string aciklama) =>
                _sonuc.Konular.Add(new MutabakatKonusuDto { Ay = ay, Tur = tur, Baslik = baslik, Aciklama = aciklama });

            private static MutabakatHucresiDto Yaz(MutabakatHucresiDto h, HucreTonu ton, string metin, string aciklama)
            {
                (h.Ton, h.Metin, h.Aciklama) = (ton, metin, aciklama);
                return h;
            }

            /// <summary>Muavin yoksa ya da bu aya gelmiyorsa hücreyi griye çeker.</summary>
            private bool MuavinYok(MutabakatHucresiDto h, int ay)
            {
                if (_d is not null && _d.AyVar(ay)) return false;
                Yaz(h, HucreTonu.Belirsiz, "Muavin yok", _d is null ? "Luca muavini yüklenmemiş." : $"Muavin {_d.SonFisTarihi:dd.MM.yyyy} tarihinde bitiyor.");
                return true;
            }

            // ── Banka ──

            public MutabakatHucresiDto Banka(int ay)
            {
                var h = new MutabakatHucresiDto { Tur = MutabakatTuru.Banka };
                if (MuavinYok(h, ay)) return h;

                var tablo = new DetayTablosuDto { Kolonlar = ["Ekstre", "Defter", "Fark"] };
                var farklar = new List<(string Hesap, decimal Fark)>();
                var eksiler = new List<(string Hesap, decimal Bakiye)>();
                int tl = 0, doviz = 0, girilen = 0;

                foreach (var kod in _bankalar.Where(k => _d!.Fisler.Any(f => f.Tarih <= _d.AySonu(ay) && f.Satirlar.Any(s => s.HesapKodu == k))))
                {
                    var etiket = $"{HesapKodlari.Goster(kod)} {_d!.Hesaplar[kod]}";
                    if (DovizHesabiMi(_d.Hesaplar[kod]))
                    {
                        doviz++;
                        tablo.Satirlar.Add(new DetaySatiriDto { Etiket = $"{etiket} · döviz muavini gerekir", Tutarlar = [null, null, null] });
                        continue;
                    }

                    tl++;
                    var defter = _d.AySonuBakiyesi(ay, kod);
                    var ekstre = _g.Ekstreler.FirstOrDefault(e => e.Ay == ay && e.HesapKodu == kod)?.Bakiye;
                    var fark = defter - ekstre;
                    if (ekstre is not null) girilen++;
                    if (fark is { } f && !MuavinDefteri.Tutar(f)) farklar.Add((HesapKodlari.Goster(kod), f));
                    if (defter <= -MuavinDefteri.Tolerans) eksiler.Add((HesapKodlari.Goster(kod), defter));

                    tablo.Satirlar.Add(new DetaySatiriDto
                    {
                        Etiket = etiket, Tutarlar = [ekstre, defter, fark], Girilmedi = ekstre is null,
                        Sorunlu = fark is { } x && !MuavinDefteri.Tutar(x),
                    });
                    h.Girisler.Add(new GirisAlaniDto { HesapKodu = kod, Etiket = etiket, Tutar = ekstre });
                }

                if (tl + doviz == 0) return Yaz(h, HucreTonu.Belirsiz, "Kayıt yok", "Muavinde banka hareketi yok.");
                h.Tablo = tablo;
                if (doviz > 0) h.Notlar.Add("Döviz hesapları karşılaştırılmadı: Luca muavini TL tutar taşır, döviz muavini gerekir.");
                foreach (var (hesap, bakiye) in eksiler)
                {
                    h.Notlar.Add($"{hesap} ay sonunda {Para(-bakiye)} alacak bakiyesi veriyor.");
                    Konu(ay, MutabakatTuru.Banka, $"{AyAdi(ay)} banka bakiyesi eksi", $"{hesap} defterde {Para(-bakiye)} alacak bakiyesi veriyor.");
                }
                foreach (var (hesap, fark) in farklar)
                    Konu(ay, MutabakatTuru.Banka, $"{AyAdi(ay)} banka farkına bak", $"{hesap}: defter ekstreden {Para(Math.Abs(fark))} {(fark > 0m ? "fazla" : "eksik")}.");

                if (farklar.Count > 0) return Yaz(h, HucreTonu.Bakilacak, $"Fark {Para(farklar.MaxBy(f => Math.Abs(f.Fark)).Fark)}", "Defter bakiyesi ekstre bakiyesiyle aynı değil.");
                if (eksiler.Count > 0) return Yaz(h, HucreTonu.Bakilacak, "Alacak bakiyesi", "Banka hesabı ay sonunda alacak bakiyesi veriyor.");
                if (tl == 0) return Yaz(h, HucreTonu.Belirsiz, "Döviz muavini gerekir", "Yalnız döviz hesabı var.");
                if (girilen == 0) return Yaz(h, HucreTonu.Belirsiz, "Ekstre yok", "Ay sonu ekstre bakiyesi girilmedi.");
                if (girilen < tl) return Yaz(h, HucreTonu.Belirsiz, "Ekstre eksik", $"{tl} TL hesabının {girilen} tanesinde ekstre bakiyesi girildi; girilenler tutuyor.");
                return doviz > 0
                    ? Yaz(h, HucreTonu.DefterTutuyor, "TL tutuyor", "TL hesapları ekstreyle tutuyor; döviz hesapları kontrol edilemedi.")
                    : Yaz(h, HucreTonu.Tutuyor, Tutuyor, "Defter bakiyeleri ekstreyle tutuyor.");
            }

            // ── KDV ──

            public MutabakatHucresiDto Kdv(int ay)
            {
                var beyan = Beyan(ay);
                var h = new MutabakatHucresiDto
                {
                    Tur = MutabakatTuru.Kdv,
                    Girisler =
                    [
                        new() { Alan = nameof(AylikBeyanTutari.KdvDevreden), Etiket = "Beyan: sonraki aya devreden KDV", Tutar = beyan?.KdvDevreden },
                        new() { Alan = nameof(AylikBeyanTutari.KdvOdenecek), Etiket = "Beyan: ödenecek KDV", Tutar = beyan?.KdvOdenecek },
                    ]
                };
                if (MuavinYok(h, ay)) return h;
                var d = _d!;

                static bool H190(string k) => HesapKodlari.Kapsar("190", k);
                static bool H191(string k) => HesapKodlari.Kapsar("191", k);
                static bool H391(string k) => HesapKodlari.Kapsar("391", k);

                // Kapanış fişi: 191'i alacaklandıran ve/veya 391'i borçlandıran, aynı fişte 190 ya da ödenecek KDV bulunan.
                var fisler = d.AyFisleri(ay).ToList();
                var kapanis = fisler.Where(f =>
                    f.Satirlar.Any(s => (H191(s.HesapKodu) && s.Alacak > 0m) || (H391(s.HesapKodu) && s.Borc > 0m))
                    && f.Satirlar.Any(s => H190(s.HesapKodu) || _odenecekKdv.Contains(s.HesapKodu))).ToList();
                var olagan = fisler.Except(kapanis).ToList();

                if (kapanis.Count == 0 && !olagan.Any(f => f.Satirlar.Any(s => H191(s.HesapKodu) || H391(s.HesapKodu))))
                    return Yaz(h, HucreTonu.Belirsiz, "Kayıt yok", "Bu ay KDV hareketi yok.");

                var onceki = d.AySonuBakiyesi(ay - 1, H190);
                var indirilecek = olagan.Sum(f => f.NetBorc(H191));
                var hesaplanan = -olagan.Sum(f => f.NetBorc(H391));
                var beklenen = onceki + indirilecek - hesaplanan;
                decimal devredenOlmali = Math.Max(0m, beklenen), odenecekOlmali = Math.Max(0m, -beklenen);
                var devreden = d.AySonuBakiyesi(ay, H190);
                var odenecek = -kapanis.Sum(f => f.NetBorc(k => _odenecekKdv.Contains(k)));
                var son191 = d.AySonuBakiyesi(ay, H191);
                var son391 = -d.AySonuBakiyesi(ay, H391);

                DetaySatiriDto Satir(string etiket, decimal? beyanT, decimal? olmali, decimal defter, bool kalin = false, bool girisli = false)
                {
                    var fark = defter - olmali;
                    return new()
                    {
                        Etiket = etiket, Tutarlar = [beyanT, olmali, defter, fark], Kalin = kalin,
                        Girilmedi = girisli && beyanT is null, Sorunlu = fark is { } x && !MuavinDefteri.Tutar(x),
                    };
                }
                h.Tablo = new DetayTablosuDto
                {
                    Kolonlar = ["Beyan", "Olması gereken", "Defter", "Fark"],
                    Satirlar =
                    [
                        Satir("Önceki aydan devreden (190)", null, null, onceki),
                        Satir("+ İndirilecek KDV (191)", null, null, indirilecek),
                        Satir("− Hesaplanan KDV (391)", null, null, hesaplanan),
                        Satir("Sonraki aya devreden (190)", beyan?.KdvDevreden, devredenOlmali, devreden, kalin: true, girisli: true),
                        Satir("Ödenecek KDV (360)", beyan?.KdvOdenecek, odenecekOlmali, odenecek, kalin: true, girisli: true),
                        Satir("191 ay sonu bakiyesi", null, 0m, son191),
                        Satir("391 ay sonu bakiyesi", null, 0m, son391),
                    ]
                };

                if (kapanis.Count > 0) h.Notlar.Add($"KDV kapanış fişi: {FisListesi(kapanis.Select(f => f.No))}.");
                decimal acik191 = d.AySonuBakiyesi(ay - 1, H191), acik391 = -d.AySonuBakiyesi(ay - 1, H391);
                if (!MuavinDefteri.Tutar(acik191) || !MuavinDefteri.Tutar(acik391))
                    h.Notlar.Add($"Önceki aydan kapatılmamış KDV var (191: {Para(acik191)}, 391: {Para(acik391)}); olması gereken tutara katılmadı.");
                if (odenecekOlmali >= MuavinDefteri.Tolerans && _odenecekKdv.Count == 0)
                    h.Notlar.Add("Ödenecek KDV hesabı bulunamadı; Hesap eşleştirmesi'nden seçin.");

                var olmaliMetni = odenecekOlmali > 0m ? $"Ödenecek KDV {Para(odenecekOlmali)} olmalı." : $"Devreden KDV {Para(devredenOlmali)} olmalı.";
                if (kapanis.Count == 0)
                {
                    if (!d.AyTamam(ay)) return Yaz(h, HucreTonu.Belirsiz, "Ay tamamlanmadı", $"Muavin {d.SonFisTarihi:dd.MM.yyyy} tarihinde bitiyor. {olmaliMetni}");
                    Konu(ay, MutabakatTuru.Kdv, $"{AyAdi(ay)} KDV tahakkuk fişini kes", olmaliMetni);
                    return Yaz(h, HucreTonu.Bakilacak, "Fiş yok", $"KDV hareketi var ama kapanış fişi yok. {olmaliMetni}");
                }

                var farklar = h.Tablo.Satirlar.Where(s => s.Sorunlu).Select(s => (s.Etiket, Fark: s.Tutarlar[3]!.Value)).ToList();
                if (farklar.Count > 0)
                {
                    var (etiket, fark) = farklar.MaxBy(f => Math.Abs(f.Fark));
                    Konu(ay, MutabakatTuru.Kdv, $"{AyAdi(ay)} KDV fişini kontrol et", $"{etiket}: {Para(Math.Abs(fark))} {(fark > 0m ? "fazla" : "eksik")}. {olmaliMetni}");
                    return Yaz(h, HucreTonu.Bakilacak, $"Fark {Para(fark)}", $"Defterdeki KDV hareketleri kapanış fişiyle uyuşmuyor. {olmaliMetni}");
                }

                var beyanFarklari = new[] { (Ad: "devreden", Fark: devreden - beyan?.KdvDevreden), (Ad: "ödenecek", Fark: odenecek - beyan?.KdvOdenecek) }
                    .Where(x => x.Fark is { } f && !MuavinDefteri.Tutar(f)).ToList();
                if (beyanFarklari.Count > 0) return BeyanFarki(h, ay, $"KDV ({beyanFarklari[0].Ad})", beyanFarklari[0].Fark!.Value);

                var gerekliGirildi = MuavinDefteri.Tutar(beklenen) ? beyan?.KdvDevreden is not null || beyan?.KdvOdenecek is not null
                    : beklenen > 0m ? beyan?.KdvDevreden is not null : beyan?.KdvOdenecek is not null;
                return DefterYaDaBeyan(h, gerekliGirildi);
            }

            // ── Muhtasar ve SGK ──

            public MutabakatHucresiDto Muhtasar(int ay)
            {
                var ucAylik = _g.MuhtasarDonemi == MuhtasarDonemi.UcAylik;
                if (ucAylik && ay % 3 != 0)
                {
                    var ara = new MutabakatHucresiDto { Tur = MutabakatTuru.Muhtasar };
                    return MuavinYok(ara, ay) ? ara
                        : Yaz(ara, HucreTonu.Belirsiz, "Dönem sonunda", $"Firma 3 aylık muhtasar veriyor; {AyAdi((ay + 2) / 3 * 3)} ayında dönem toplamıyla kontrol edilir.");
                }

                var h = Odeme(ay, ucAylik ? ay - 2 : ay, MutabakatTuru.Muhtasar, "muhtasar", _muhtasar, MuhtasarVadeGunu,
                    new() { Alan = nameof(AylikBeyanTutari.MuhtasarToplam), Etiket = ucAylik ? "Beyan: muhtasar dönem toplamı" : "Beyan: muhtasar toplamı", Tutar = Beyan(ay)?.MuhtasarToplam });
                if (_d is not null && HesapKodlari.Temizle(_g.Esleme.MuhtasarHesaplari).Count == 0 && _muhtasar.Count > 0)
                    h.Notlar.Add($"Muhtasar hesapları varsayılan kuraldan geldi: {string.Join(", ", _muhtasar.Select(HesapKodlari.Goster))}. Hesap eşleştirmesi'nden değiştirebilirsiniz.");
                return h;
            }

            public MutabakatHucresiDto Sgk(int ay) => Odeme(ay, ay, MutabakatTuru.Sgk, "SGK", _sgk, BordroFisMutabakati.SgkVadeGunu,
                new() { Alan = nameof(AylikBeyanTutari.SgkToplam), Etiket = "Tahakkuk: SGK toplamı", Tutar = Beyan(ay)?.SgkToplam });

            private MutabakatHucresiDto Odeme(
                int ay, int basAy, MutabakatTuru tur, string ad, IReadOnlyList<string> hesaplar, int vadeGunu, GirisAlaniDto giris)
            {
                var h = new MutabakatHucresiDto { Tur = tur, Girisler = [giris] };
                if (MuavinYok(h, ay)) return h;

                var o = OdemeHesaplayici.Hesapla(_d!, hesaplar, _bordroFisiMi, basAy, ay, vadeGunu);
                var ertesiVar = _d!.AyVar(ay + 1);
                var beyanFarki = o.Tahakkuk - giris.Tutar;

                h.Tablo = new DetayTablosuDto { Kolonlar = ["Tahakkuk", $"{AyAdi(ay + 1)} ödemesi", "Yazılması gereken", "Fark"] };
                foreach (var x in o.Hesaplar)
                    h.Tablo.Satirlar.Add(OdemeSatiri($"{HesapKodlari.Goster(x.Kod)} {x.Ad}", x.Tahakkuk, x.Odenen, x.Olmali));
                if (o.Hesaplar.Count > 0)
                {
                    var toplam = OdemeSatiri("Toplam", o.Tahakkuk, o.Hesaplar.Sum(x => x.Odenen), o.Hesaplar.Sum(x => x.Olmali));
                    toplam.Kalin = true;
                    h.Tablo.Satirlar.Add(toplam);
                }
                h.Tablo.Satirlar.Add(new DetaySatiriDto
                {
                    Etiket = tur == MutabakatTuru.Sgk ? "SGK tahakkuk belgesi" : "Beyanname", Tutarlar = [giris.Tutar, null, null, beyanFarki],
                    Girilmedi = giris.Tutar is null, Sorunlu = beyanFarki is { } b && !MuavinDefteri.Tutar(b),
                });

                foreach (var x in o.Hesaplar.Where(x => !MuavinDefteri.Tutar(x.ErkenOdeme) && MuavinDefteri.Tutar(x.Fazla)))
                    h.Notlar.Add($"{HesapKodlari.Goster(x.Kod)}: {AyAdi(ay + 1)} tahakkukunun {Para(x.ErkenOdeme)} kadarı aynı ay ödenmiş görünüyor; erken ödeme değilse fazla ödemedir.");

                var (metin, ton) = MutabakatMetni.Odeme(o, ay);
                switch (o.Durum)
                {
                    case OdemeDurumu.DagilimYanlis:
                        DagilimNotlari(h, o);
                        var fisler = FisListesi(o.FazlaFisler);
                        Konu(ay, tur, $"{AyAdi(ay)} {ad} ödemesini dağıt", $"{fisler}: {Para(o.Fazla)} fazla yazılan, {Para(o.Acik)} açık kalan tutar var.");
                        return Yaz(h, ton, metin, $"{fisler}: ödeme yanlış alt hesaba yazılmış.");
                    case OdemeDurumu.Acik:
                        Konu(ay, tur, $"{AyAdi(ay)} {ad} ödemesi eksik", $"{Para(o.Acik)} {AyAdi(ay + 1)} sonunda ödenmemiş görünüyor.");
                        return Yaz(h, ton, metin, $"{Para(o.Acik)} {AyAdi(ay + 1)} sonunda ödenmemiş görünüyor.");
                    case OdemeDurumu.Fazla:
                        Konu(ay, tur, $"{AyAdi(ay)} {ad} ödemesi fazla", $"{FisListesi(o.FazlaFisler)}: borçtan {Para(o.Fazla)} fazla ödenmiş.");
                        return Yaz(h, ton, metin, $"{FisListesi(o.FazlaFisler)}: borçtan {Para(o.Fazla)} fazla ödenmiş.");
                }

                if (beyanFarki is { } f && !MuavinDefteri.Tutar(f)) return BeyanFarki(h, ay, ad, f);
                return o.Durum switch
                {
                    OdemeDurumu.KayitYok => Yaz(h, ton, metin, "Bu ay tahakkuk yok."),
                    OdemeDurumu.Odenecek => Yaz(h, ton, metin, $"Tahakkuk {Para(o.Tahakkuk)}."),
                    _ => DefterYaDaBeyan(h, giris.Tutar is not null),
                };

                DetaySatiriDto OdemeSatiri(string etiket, decimal tahakkuk, decimal odenen, decimal olmali) => new()
                {
                    Etiket = etiket,
                    Tutarlar = ertesiVar ? [tahakkuk, odenen, olmali, odenen - olmali] : [tahakkuk, null, null, null],
                    Sorunlu = ertesiVar && o.Durum != OdemeDurumu.Odenecek && !MuavinDefteri.Tutar(odenen - olmali),
                };
            }

            private static void DagilimNotlari(MutabakatHucresiDto h, OdemeSonucu o)
            {
                h.Notlar.Add($"{FisListesi(o.FazlaFisler)} şöyle yazılmalı: " + string.Join("; ", o.Hesaplar
                    .Where(x => !MuavinDefteri.Tutar(x.Acik) || !MuavinDefteri.Tutar(x.Fazla))
                    .Select(x => $"{HesapKodlari.Goster(x.Kod)} hesabına {Para(x.Olmali)} (yazılan {Para(x.Odenen)})")) + ".");
                var kalan = o.Fazla - o.Acik;
                if (kalan >= MuavinDefteri.Tolerans)
                    h.Notlar.Add($"Fazlanın {Para(kalan)} kadarı bu hesaplardaki hiçbir açığı karşılamıyor; tahakkuku yapılmamış damga vergisi ya da gecikme zammı olabilir.");
                else if (kalan <= -MuavinDefteri.Tolerans)
                    h.Notlar.Add($"Dağıtım düzeltildikten sonra {Para(-kalan)} yine açık kalır.");
            }

            // ── Bordro: Bordro Mutabakatı'ndaki hesabın aynısı ──

            public MutabakatHucresiDto Bordro(int ay)
            {
                var h = new MutabakatHucresiDto { Tur = MutabakatTuru.Bordro };
                if (MuavinYok(h, ay)) return h;

                var b = _bordro!.Aylar[ay - 1];
                if (b.Durum != BordroAyDurumu.KayitYok)
                    h.Tablo = new DetayTablosuDto
                    {
                        Kolonlar = ["Bordro", "Fiş", "Fark"],
                        Satirlar = b.Kalemler.Select(k => new DetaySatiriDto
                        {
                            Etiket = KalemAdi(k.HesapGrubu), Tutarlar = [k.Bordro, k.Fis, k.Fark], Sorunlu = k.Fark is not null && !k.Tutuyor,
                        }).ToList()
                    };
                var fisler = b.Fisler.Count == 0 ? "" : FisListesi(b.Fisler.Select(f => f.No));

                switch (b.Durum)
                {
                    case BordroAyDurumu.Tutuyor:
                        return Yaz(h, HucreTonu.Tutuyor, Tutuyor, $"{fisler} bordroyla tutuyor.");
                    case BordroAyDurumu.Fark:
                        var k = b.Kalemler.Where(x => !x.Tutuyor).MaxBy(x => Math.Abs(x.Fark ?? 0m))!;
                        var fark = k.Fark ?? 0m;
                        Konu(ay, h.Tur, $"{AyAdi(ay)} bordrosunu fişle karşılaştır", $"{fisler}: {KalemAdi(k.HesapGrubu)} bordrodan {Para(Math.Abs(fark))} {(fark > 0m ? "fazla" : "eksik")}.");
                        return Yaz(h, HucreTonu.Bakilacak, $"Fark {Para(fark)}", $"{fisler} bordroyla tutmuyor.");
                    case BordroAyDurumu.FisYok when !_d!.AyTamam(ay):
                        return Yaz(h, HucreTonu.Belirsiz, "Ay tamamlanmadı", $"Muavin {_d.SonFisTarihi:dd.MM.yyyy} tarihinde bitiyor, bordro fişi henüz yok.");
                    case BordroAyDurumu.FisYok when _g.Esleme.VarsayilanMi && _bordro.Aylar.All(x => x.Fisler.Count == 0):
                        return Yaz(h, HucreTonu.Belirsiz, "Eşleştirme yok", "Hesap eşleştirmesi yapılmadı; varsayılan kodlarla hiçbir ayda bordro fişi bulunamadı.");
                    case BordroAyDurumu.FisYok:
                        Konu(ay, h.Tur, $"{AyAdi(ay)} bordro fişi yok", "Bordro yüklü ama muavinde bordro fişi bulunamadı.");
                        return Yaz(h, HucreTonu.Bakilacak, "Fiş yok", "Bordro yüklü ama muavinde bordro fişi bulunamadı.");
                    case BordroAyDurumu.BordroYok:
                        return Yaz(h, HucreTonu.Belirsiz, "Bordro yok", $"{fisler} var, bu ayın bordrosu yüklenmemiş.");
                    default:
                        return Yaz(h, HucreTonu.Belirsiz, "Kayıt yok", "Bu ay bordro ve bordro fişi yok.");
                }
            }

            // ── Ortak ──

            private MutabakatHucresiDto BeyanFarki(MutabakatHucresiDto h, int ay, string ad, decimal fark)
            {
                var metin = $"Defter, girilen tutardan {Para(Math.Abs(fark))} {(fark > 0m ? "fazla" : "eksik")}.";
                Konu(ay, h.Tur, $"{AyAdi(ay)} {ad} beyanını karşılaştır", metin);
                return Yaz(h, HucreTonu.Bakilacak, $"Fark {Para(fark)}", metin);
            }

            private static MutabakatHucresiDto DefterYaDaBeyan(MutabakatHucresiDto h, bool beyanGirildi) => beyanGirildi
                ? Yaz(h, HucreTonu.Tutuyor, Tutuyor, "Defter ve girilen tutar tutuyor.")
                : Yaz(h, HucreTonu.DefterTutuyor, DefterTutuyor, "Defter kendi içinde tutuyor; beyan tutarı girilmediği için karşılaştırılmadı.");

            private static string FisListesi(IEnumerable<string> nolar) => $"Fiş {string.Join(", ", nolar)}";

            private static string KalemAdi(MutabakatHesapGrubu g) => g switch
            {
                MutabakatHesapGrubu.PersonelGideri => "7'li gider",
                MutabakatHesapGrubu.PersoneleBorclar335 => "335 net ücret",
                MutabakatHesapGrubu.OdenecekVergiler360 => "360 vergi ve damga",
                MutabakatHesapGrubu.OdenecekSgk361 => "361 SGK",
                _ => "602 teşvik"
            };

            public void GenelUyarilar()
            {
                if (_d is null) return;
                if (!_d.AcilisVar) _sonuc.Uyarilar.Add("Muavinde 1 Ocak tarihli açılış fişi yok; bakiyeye dayanan kontroller yanlış çıkabilir.");

                foreach (var k in VergiHesaplari.DigerKdv(_d, _odenecekKdv))
                    _sonuc.Uyarilar.Add($"{HesapKodlari.Goster(k)} {_d.Hesaplar[k]} KDV hesabına katılmadı, ayrıca incelenmeli.");

                // Geçen yılın Aralık tahakkuku ızgarada yok; Ocak'taki ödemesi tutmuyorsa söylenir.
                foreach (var (ad, hesaplar, vade) in new[] { ("muhtasar", _muhtasar, MuhtasarVadeGunu), ("SGK", _sgk, BordroFisMutabakati.SgkVadeGunu) })
                {
                    var o = OdemeHesaplayici.Hesapla(_d, hesaplar, _bordroFisiMi, 1, 0, vade);
                    if (o.Durum is OdemeDurumu.Acik or OdemeDurumu.Fazla or OdemeDurumu.DagilimYanlis)
                        _sonuc.Uyarilar.Add($"Geçen yıldan devreden {ad} borcunun Ocak ödemesi tutmuyor: açık {Para(o.Acik)}, fazla {Para(o.Fazla)}.");
                }

                foreach (var u in _bordro!.Uyarilar) _sonuc.Uyarilar.Add(u);
            }
        }
    }
}
