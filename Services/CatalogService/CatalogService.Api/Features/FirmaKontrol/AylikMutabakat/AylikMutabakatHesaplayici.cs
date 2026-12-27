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
        IReadOnlyCollection<AylikEkstreBakiyesi> Ekstreler,
        IReadOnlyCollection<MuhtasarBeyani>? Muhtasarlar = null);

    /// <summary>
    /// Aylık Mutabakat: 12 ay × Banka, KDV, Muhtasar, SGK, Bordro — TEK hesap yeri. Saf; DB ve ekran bilmez.
    /// Yeşil ("✓ Tutuyor") yalnız defter, girilen beyan/ekstre ile de tutuyorsa verilir; yalnız defter kontrol
    /// edilebildiyse "Defter tutuyor", kontrol edilemiyorsa gri.
    /// </summary>
    public static partial class AylikMutabakatHesaplayici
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
                BeyanAySayisi = g.Beyanlar.Where(b => !b.Bos).Select(b => b.Ay).Union((g.Muhtasarlar ?? []).Select(b => b.Ay)).Count(),
                EkstreAySayisi = g.Ekstreler.Select(e => e.Ay).Distinct().Count(),
            };

            var h = new Hesap(g, sonuc);
            for (var ay = 1; ay <= 12; ay++)
                sonuc.Aylar.Add(new AylikMutabakatAyDto { Ay = ay, Hucreler = [h.Banka(ay), h.Kdv(ay), h.Muhtasar(ay), h.Sgk(ay), h.Bordro(ay)] });
            h.GenelUyarilar();
            return sonuc;
        }

        private sealed partial class Hesap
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
                var h = new MutabakatHucresiDto { Tur = MutabakatTuru.Kdv, Girisler = KdvGirisleri(beyan) };
                if (beyan is { PdfVar: true })
                    h.Notlar.Add($"KDV1 beyannamesi PDF'ten okundu: onay {Zaman(beyan.KdvOnayZamani)}, dönem tipi {beyan.KdvDonemTipi}"
                        + (beyan.KdvTeslimBedeli is { } bedel ? $", aylık teslim ve hizmet bedeli {Para(bedel)}." : "."));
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
                var hareketYok = kapanis.Count == 0 && !olagan.Any(f => f.Satirlar.Any(s => H191(s.HesapKodu) || H391(s.HesapKodu)));
                if (hareketYok && beyan is not { PdfVar: true })
                    return Yaz(h, HucreTonu.Belirsiz, "Kayıt yok", "Bu ay KDV hareketi yok.");

                var onceki = d.AySonuBakiyesi(ay - 1, H190);
                var indirilecek = olagan.Sum(f => f.NetBorc(H191));
                var hesaplanan = -olagan.Sum(f => f.NetBorc(H391));
                var beklenen = onceki + indirilecek - hesaplanan;
                // Beyandaki iade devredenden, tecil ödenecekten düşer; PDF yoksa ikisi de 0.
                decimal devredenOlmali = Math.Max(0m, beklenen - (beyan?.KdvIade ?? 0m)), odenecekOlmali = Math.Max(0m, -beklenen - (beyan?.KdvTecil ?? 0m));
                var devreden = d.AySonuBakiyesi(ay, H190);
                var odenecek = -kapanis.Sum(f => f.NetBorc(k => _odenecekKdv.Contains(k)));
                var son191 = d.AySonuBakiyesi(ay, H191);
                var son391 = -d.AySonuBakiyesi(ay, H391);

                // Fiş kesilmemiş ayda 190 henüz önceki ayın bakiyesindedir; beyan hareketlerden hesaplananla karşılaştırılır.
                var fisYok = kapanis.Count == 0;
                var k = new KdvKarsilastirmasi(beyan, onceki, indirilecek, hesaplanan,
                    fisYok ? devredenOlmali : devreden, fisYok ? odenecekOlmali : odenecek);
                h.BeyanTablosu = KdvBeyanTablosu(k, fisYok, -fisler.Sum(f => f.NetBorc(x => HesapKodlari.Kapsar("601", x))));

                static DetaySatiriDto Satir(string etiket, decimal? olmali, decimal defter, bool kalin = false)
                {
                    var fark = defter - olmali;
                    return new() { Etiket = etiket, Tutarlar = [olmali, defter, fark], Kalin = kalin, Sorunlu = fark is { } x && !MuavinDefteri.Tutar(x) };
                }
                h.Tablo = new DetayTablosuDto
                {
                    Kolonlar = ["Olması gereken", "Defter", "Fark"],
                    Satirlar =
                    [
                        Satir("Sonraki aya devreden (190)", devredenOlmali, devreden, kalin: true),
                        Satir("Ödenecek KDV (360)", odenecekOlmali, odenecek, kalin: true),
                        Satir("191 ay sonu bakiyesi", 0m, son191),
                        Satir("391 ay sonu bakiyesi", 0m, son391),
                    ]
                };

                if (kapanis.Count > 0) h.Notlar.Add($"KDV kapanış fişi: {FisListesi(kapanis.Select(f => f.No))}.");
                if (beyan is { KdvIade: > 0m }) h.Notlar.Add($"Beyanda iade edilmesi gereken KDV {Para(beyan.KdvIade.Value)}; devreden tutardan düşüldü.");
                if (beyan is { KdvTecil: > 0m }) h.Notlar.Add($"Beyanda tecil edilecek KDV {Para(beyan.KdvTecil.Value)}; ödenecek tutardan düşüldü.");
                decimal acik191 = d.AySonuBakiyesi(ay - 1, H191), acik391 = -d.AySonuBakiyesi(ay - 1, H391);
                if (!MuavinDefteri.Tutar(acik191) || !MuavinDefteri.Tutar(acik391))
                    h.Notlar.Add($"Önceki aydan kapatılmamış KDV var (191: {Para(acik191)}, 391: {Para(acik391)}); olması gereken tutara katılmadı.");
                if (odenecekOlmali >= MuavinDefteri.Tolerans && _odenecekKdv.Count == 0)
                    h.Notlar.Add("Ödenecek KDV hesabı bulunamadı; Hesap eşleştirmesi'nden seçin.");
                if (k.SiniflamaFarki) h.Notlar.Add(SiniflamaMetni);

                var olmaliMetni = odenecekOlmali > 0m ? $"Ödenecek KDV {Para(odenecekOlmali)} olmalı." : $"Devreden KDV {Para(devredenOlmali)} olmalı.";
                var gerekliGirildi = MuavinDefteri.Tutar(beklenen) ? beyan?.KdvDevreden is not null || beyan?.KdvOdenecek is not null
                    : beklenen > 0m ? beyan?.KdvDevreden is not null : beyan?.KdvOdenecek is not null;

                if (kapanis.Count == 0)
                {
                    if (!d.AyTamam(ay)) return Yaz(h, HucreTonu.Belirsiz, "Ay tamamlanmadı", $"Muavin {d.SonFisTarihi:dd.MM.yyyy} tarihinde bitiyor. {olmaliMetni}");
                    if (hareketYok)
                        return k.IlkFark is { } hf ? BeyanFarki(h, ay, $"KDV ({hf.Ad})", hf.Fark)
                            : Yaz(h, HucreTonu.Belirsiz, "Kayıt yok", "Bu ay defterde KDV hareketi yok; beyan ile tutuyor.");

                    var beyanMetni = !gerekliGirildi ? string.Empty
                        : k.IlkFark is { } ff ? $" Beyan ile hareketler tutmuyor: {ff.Ad} farkı {Para(ff.Fark)}."
                        : " Beyan ile hareketler tutuyor, yalnız fiş eksik.";
                    Konu(ay, MutabakatTuru.Kdv, $"{AyAdi(ay)} KDV tahakkuk fişini kes", olmaliMetni + beyanMetni);
                    return Yaz(h, HucreTonu.Bakilacak, "Fiş yok", $"KDV hareketi var ama kapanış fişi yok. {olmaliMetni}{beyanMetni}");
                }

                var farklar = h.Tablo.Satirlar.Where(s => s.Sorunlu).Select(s => (s.Etiket, Fark: s.Tutarlar[^1]!.Value)).ToList();
                if (farklar.Count > 0)
                {
                    var (etiket, fark) = farklar.MaxBy(f => Math.Abs(f.Fark));
                    Konu(ay, MutabakatTuru.Kdv, $"{AyAdi(ay)} KDV fişini kontrol et", $"{etiket}: {Para(Math.Abs(fark))} {(fark > 0m ? "fazla" : "eksik")}. {olmaliMetni}");
                    return Yaz(h, HucreTonu.Bakilacak, $"Fark {Para(fark)}", $"Defterdeki KDV hareketleri kapanış fişiyle uyuşmuyor. {olmaliMetni}");
                }

                if (k.IlkFark is { } bf) return BeyanFarki(h, ay, $"KDV ({bf.Ad})", bf.Fark);
                if (k.SiniflamaFarki) return Yaz(h, HucreTonu.Uyari, "Sınıflama farkı", "Devreden ve ödenecek KDV beyanla tutuyor; 191 ve 391 farkları birbirini götürüyor.");
                return DefterYaDaBeyan(h, gerekliGirildi);
            }

            private const string SiniflamaMetni =
                "191 ve 391'deki farklar birbirini götürüyor. Olası neden: alış iadesinin KDV'si beyanda hesaplanan KDV'ye, defterde 391 yerine 191'in alacağına yazılmış.";

            /// <summary>Defter − beyan. Beyan tutarı yoksa (girilmedi, PDF okunmadı) fark da yoktur.</summary>
            private sealed record KdvKarsilastirmasi(AylikBeyanTutari? Beyan, decimal Onceki, decimal Indirilecek, decimal Hesaplanan, decimal Devreden, decimal Odenecek)
            {
                private decimal? F191 => Indirilecek - Beyan?.KdvIndirilecek;
                private decimal? F391 => Hesaplanan - Beyan?.KdvToplam;

                private bool GotururMu => F191 is { } a && F391 is { } b && MuavinDefteri.Tutar(a - b) && !(MuavinDefteri.Tutar(a) && MuavinDefteri.Tutar(b));

                /// <summary>Kırmızı yapan ilk fark. Önce sonuç tutarları; birbirini götüren 191/391 farkı sayılmaz.</summary>
                public (string Ad, decimal Fark)? IlkFark
                {
                    get
                    {
                        (string Ad, decimal? Fark)[] hepsi =
                        [
                            ("devreden", Devreden - Beyan?.KdvDevreden), ("ödenecek", Odenecek - Beyan?.KdvOdenecek), ("önceki devreden 190", Onceki - Beyan?.KdvOncekiDevreden),
                            ("191", GotururMu ? null : F191), ("391", GotururMu ? null : F391)
                        ];
                        foreach (var (ad, fark) in hepsi) if (fark is { } f && !MuavinDefteri.Tutar(f)) return (ad, f);
                        return null;
                    }
                }

                public bool SiniflamaFarki => GotururMu && IlkFark is null;
            }

            private static DetayTablosuDto KdvBeyanTablosu(KdvKarsilastirmasi k, bool fisYok, decimal defter601)
            {
                var b = k.Beyan;
                static DetaySatiriDto Satir(string etiket, decimal? beyan, decimal? defter, bool kalin = false, bool girisli = false, bool bilgi = false)
                {
                    var fark = defter - beyan;
                    return new()
                    {
                        Etiket = etiket, Tutarlar = [beyan, defter, fark], Kalin = kalin,
                        Girilmedi = girisli && beyan is null, Sorunlu = !bilgi && fark is { } x && !MuavinDefteri.Tutar(x),
                    };
                }

                var kaynak = fisYok ? ", hareketlerden hesaplanan" : string.Empty;
                var t = new DetayTablosuDto { Kolonlar = ["Beyan", "Defter", "Fark"] };
                t.Satirlar.Add(Satir("Önceki aydan devreden (190)", b?.KdvOncekiDevreden, k.Onceki));
                t.Satirlar.Add(Satir("+ İndirilecek KDV (191)", b?.KdvIndirilecek, k.Indirilecek));
                if (b?.KdvSorumluIndirim is { } sorumlu) t.Satirlar.Add(Satir("içinde: 109 sorumlu sıfatıyla ödenen", sorumlu, null, bilgi: true));
                t.Satirlar.Add(Satir("− Hesaplanan KDV (391)", b?.KdvToplam, k.Hesaplanan));
                t.Satirlar.Add(Satir($"Sonraki aya devreden (190{kaynak})", b?.KdvDevreden, k.Devreden, kalin: true, girisli: true));
                t.Satirlar.Add(Satir($"Ödenecek KDV (360{kaynak})", b?.KdvOdenecek, k.Odenecek, kalin: true, girisli: true));
                if (b?.KdvIstisnaTeslim is { } istisna) t.Satirlar.Add(Satir("Bilgi: istisna teslim ile 601", istisna, defter601, bilgi: true));
                return t;
            }

            private static List<GirisAlaniDto> KdvGirisleri(AylikBeyanTutari? b)
            {
                var pdf = b?.PdfTutarlari();
                GirisAlaniDto Giris(string alan, string etiket, decimal? tutar, TutarKaynagi? kaynak, decimal? pdfTutari, decimal? oteki) => new()
                {
                    Alan = alan, Etiket = etiket, Tutar = tutar,
                    Kaynak = tutar is null ? null : kaynak == TutarKaynagi.Pdf ? "PDF'ten" : "elle",
                    Uyari = kaynak is null && pdfTutari is { } p && p != tutar ? $"PDF'teki tutardan farklı (PDF: {Para(p)})" : null,
                    BosaltmakBeyaniSiler = pdf is not null && tutar is not null && oteki is null,
                };
                return
                [
                    Giris(nameof(AylikBeyanTutari.KdvDevreden), "Beyan: sonraki aya devreden KDV", b?.KdvDevreden, b?.KdvDevredenKaynak, pdf?.Devreden, b?.KdvOdenecek),
                    Giris(nameof(AylikBeyanTutari.KdvOdenecek), "Beyan: ödenecek KDV", b?.KdvOdenecek, b?.KdvOdenecekKaynak, pdf?.Odenecek, b?.KdvDevreden),
                ];
            }

            // ── Muhtasar ve SGK ──

            public MutabakatHucresiDto Muhtasar(int ay)
            {
                var ceyrekSonu = (ay + 2) / 3 * 3;
                var ceyrekBelgesi = Muhsgk(ceyrekSonu) is { UcAylik: true } u ? u : null;
                var aylikBelge = Enumerable.Range(ceyrekSonu - 2, 3).Any(a => Muhsgk(a) is { UcAylik: false });
                // Belge varsa dönemi o belirler; firma kartı yalnız belge yokken geçerlidir.
                var ucAylik = ceyrekBelgesi is not null || (_g.MuhtasarDonemi == MuhtasarDonemi.UcAylik && !aylikBelge);
                var celiski = (_g.MuhtasarDonemi, ceyrekBelgesi is not null, aylikBelge) switch
                {
                    (MuhtasarDonemi.Aylik, true, _) => "Firma kartında muhtasar aylık, belgede 3 aylık; belge esas alındı.",
                    (MuhtasarDonemi.UcAylik, false, true) => "Firma kartında muhtasar 3 aylık, belgede aylık; belge esas alındı.",
                    _ => null
                };

                if (ucAylik && ay != ceyrekSonu)
                {
                    var ara = new MutabakatHucresiDto { Tur = MutabakatTuru.Muhtasar };
                    if (ceyrekBelgesi is not null)
                        ara.Notlar.Add($"3 aylık MUHSGK PDF'ten okundu: onay {Zaman(ceyrekBelgesi.OnayZamani)}, dönem toplamı {Para(ceyrekBelgesi.OdenecekToplam)}. Ayrıntı {AyAdi(ceyrekSonu)} ayında.");
                    if (Muhsgk(ay) is { } ayrica) ara.Notlar.Add($"Bu ay için ayrıca aylık MUHSGK kayıtlı ({Para(ayrica.OdenecekToplam)}); dönem toplamına katılmadı.");
                    if (celiski is not null) ara.Notlar.Add(celiski);
                    return MuavinYok(ara, ay) ? ara
                        : Yaz(ara, HucreTonu.Belirsiz, "Dönem sonunda", $"{(ceyrekBelgesi is null ? "Firma 3 aylık muhtasar veriyor" : "Beyanname 3 aylık")}; {AyAdi(ceyrekSonu)} ayında dönem toplamıyla kontrol edilir.");
                }

                var belge = Muhsgk(ay);
                var elle = Beyan(ay)?.MuhtasarToplam;
                var tutar = elle ?? belge?.OdenecekToplam;
                GirisAlaniDto giris = new()
                {
                    Alan = nameof(AylikBeyanTutari.MuhtasarToplam), Etiket = ucAylik ? "Beyan: muhtasar dönem toplamı" : "Beyan: muhtasar toplamı", Tutar = tutar,
                    Kaynak = tutar is null ? null : elle is null ? "PDF'ten" : "elle",
                    Uyari = elle is not null && belge is not null ? $"PDF'teki tutardan farklı (PDF: {Para(belge.OdenecekToplam)}). Kutu boşaltılırsa PDF tutarına döner." : null,
                    BosaltmakBeyaniSiler = belge is not null && elle is null,
                };
                var h = belge is null ? Odeme(ay, ucAylik ? ay - 2 : ay, MutabakatTuru.Muhtasar, "muhtasar", _muhtasar, MuhtasarVadeGunu, giris)
                    : MuhsgkHucresi(ay, ucAylik ? ay - 2 : ay, belge, giris);
                if (celiski is not null) h.Notlar.Add(celiski);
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
                var beyanFarki = o.Tahakkuk - giris.Tutar;
                OdemeTablosu(h, o, ay, giris.Tutar, beyanFarki);
                if (OdemeSorunu(h, o, ay, ad) is { } sorunlu) return sorunlu;

                if (beyanFarki is { } f && !MuavinDefteri.Tutar(f)) return BeyanFarki(h, ay, ad, f);
                return OdemeSonucuYaz(h, o, ay, giris.Tutar is not null);
            }

            /// <param name="mazur">Ödeme farkının nedeni biliniyor (ör. beyannamenin sabit damgası); kırmızı gösterilmez.</param>
            private void OdemeTablosu(MutabakatHucresiDto h, OdemeSonucu o, int ay, decimal? beyan, decimal? beyanFarki, bool mazur = false)
            {
                var ertesiVar = _d!.AyVar(ay + 1);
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
                    Etiket = h.Tur == MutabakatTuru.Sgk ? "SGK tahakkuk belgesi" : "Beyanname", Tutarlar = [beyan, null, null, beyanFarki],
                    Girilmedi = beyan is null, Sorunlu = !mazur && beyanFarki is { } b && !MuavinDefteri.Tutar(b),
                });

                foreach (var x in o.Hesaplar.Where(x => !MuavinDefteri.Tutar(x.ErkenOdeme) && MuavinDefteri.Tutar(x.Fazla)))
                    h.Notlar.Add($"{HesapKodlari.Goster(x.Kod)}: {AyAdi(ay + 1)} tahakkukunun {Para(x.ErkenOdeme)} kadarı aynı ay ödenmiş görünüyor; erken ödeme değilse fazla ödemedir.");

                DetaySatiriDto OdemeSatiri(string etiket, decimal tahakkuk, decimal odenen, decimal olmali) => new()
                {
                    Etiket = etiket,
                    Tutarlar = ertesiVar ? [tahakkuk, odenen, olmali, odenen - olmali] : [tahakkuk, null, null, null],
                    Sorunlu = !mazur && ertesiVar && o.Durum != OdemeDurumu.Odenecek && !MuavinDefteri.Tutar(odenen - olmali),
                };
            }

            /// <summary>Kırmızı ödeme durumu; sorun yoksa null.</summary>
            private MutabakatHucresiDto? OdemeSorunu(MutabakatHucresiDto h, OdemeSonucu o, int ay, string ad, decimal? sabitDamga = null)
            {
                var (metin, ton) = MutabakatMetni.Odeme(o, ay);
                switch (o.Durum)
                {
                    case OdemeDurumu.DagilimYanlis:
                        DagilimNotlari(h, o, sabitDamga);
                        var fisler = FisListesi(o.FazlaFisler);
                        Konu(ay, h.Tur, $"{AyAdi(ay)} {ad} ödemesini dağıt", $"{fisler}: {Para(o.Fazla)} fazla yazılan, {Para(o.Acik)} açık kalan tutar var.");
                        return Yaz(h, ton, metin, $"{fisler}: ödeme yanlış alt hesaba yazılmış.");
                    case OdemeDurumu.Acik:
                        Konu(ay, h.Tur, $"{AyAdi(ay)} {ad} ödemesi eksik", $"{Para(o.Acik)} {AyAdi(ay + 1)} sonunda ödenmemiş görünüyor.");
                        return Yaz(h, ton, metin, $"{Para(o.Acik)} {AyAdi(ay + 1)} sonunda ödenmemiş görünüyor.");
                    case OdemeDurumu.Fazla:
                        Konu(ay, h.Tur, $"{AyAdi(ay)} {ad} ödemesi fazla", $"{FisListesi(o.FazlaFisler)}: borçtan {Para(o.Fazla)} fazla ödenmiş.");
                        return Yaz(h, ton, metin, $"{FisListesi(o.FazlaFisler)}: borçtan {Para(o.Fazla)} fazla ödenmiş.");
                    default:
                        return null;
                }
            }

            private static MutabakatHucresiDto OdemeSonucuYaz(MutabakatHucresiDto h, OdemeSonucu o, int ay, bool beyanGirildi)
            {
                var (metin, ton) = MutabakatMetni.Odeme(o, ay);
                return o.Durum switch
                {
                    OdemeDurumu.KayitYok => Yaz(h, ton, metin, "Bu ay tahakkuk yok."),
                    OdemeDurumu.Odenecek => Yaz(h, ton, metin, $"Tahakkuk {Para(o.Tahakkuk)}."),
                    _ => DefterYaDaBeyan(h, beyanGirildi),
                };
            }

            private static void DagilimNotlari(MutabakatHucresiDto h, OdemeSonucu o, decimal? sabitDamga)
            {
                h.Notlar.Add($"{FisListesi(o.FazlaFisler)} şöyle yazılmalı: " + string.Join("; ", o.Hesaplar
                    .Where(x => !MuavinDefteri.Tutar(x.Acik) || !MuavinDefteri.Tutar(x.Fazla))
                    .Select(x => $"{HesapKodlari.Goster(x.Kod)} hesabına {Para(x.Olmali)} (yazılan {Para(x.Odenen)})")) + ".");
                var kalan = o.Fazla - o.Acik;
                if (sabitDamga is { } s && MuavinDefteri.Tutar(kalan - s))
                    h.Notlar.Add($"Fazlanın {Para(kalan)} kadarı beyannamenin sabit damga vergisidir; fark sayılmaz.");
                else if (kalan >= MuavinDefteri.Tolerans)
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
