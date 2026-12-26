using WebApp.Domain.Models.FirmaKontrol;

namespace WebApp.Application.Services.Analiz
{
    /// <summary>Bir kalemin içindeki ana hesap.</summary>
    /// <param name="Tutar">Kalemdeki işaretiyle tutar (toplamı kalemin tutarını verir).</param>
    /// <param name="Ham">Mizandaki borç-pozitif bakiye.</param>
    public sealed record KalemHesabi(string Kod, string Ad, decimal Tutar, decimal Ham, bool Ters, Donem Donem);

    /// <summary>
    /// Orana giren tek kalem ("Stoklar", "KVYK"). Tutar gerçek işaretlidir, mutlak değeri alınmaz.
    /// </summary>
    /// <param name="Sonuc">Kâr/zarar ve özkaynak gibi eksi olması doğal kalem; eksiyse "ters" sayılmaz.</param>
    public sealed record Kalem(string Ad, decimal? Tutar, IReadOnlyList<KalemHesabi> Hesaplar, bool Sonuc = false)
    {
        /// <summary>Kalemin TOPLAMI ters (ör. Ticari Alacaklar eksi): bununla oran kurulmaz.</summary>
        public bool ToplamTers { get; init; } = !Sonuc && Tutar < 0m;
    }

    /// <summary>
    /// Oranların tek dönemlik girdileri. Tutarlar <see cref="MizanHesaplayici"/> ve
    /// <see cref="GelirTablosuCalculator"/>'dan okunur; burada yeniden toplanmaz.
    /// </summary>
    public sealed class DonemKalemleri
    {
        public Kalem Donen { get; }
        public Kalem Duran { get; }
        public Kalem AktifToplam { get; }
        public Kalem Hazir { get; }
        public Kalem Menkul { get; }
        public Kalem Stok { get; }
        public Kalem TicariAlacak { get; }

        public Kalem Kvyk { get; }
        public Kalem Uvyk { get; }
        public Kalem Ozkaynak { get; }
        public Kalem PasifToplam { get; }
        public Kalem TicariBorc { get; }

        public Kalem NetSatis { get; }
        public Kalem Smm { get; }
        public Kalem Finansman { get; }
        public Kalem BrutKar { get; }
        public Kalem FaaliyetKar { get; }
        public Kalem OlaganKar { get; }
        public Kalem TicariKar { get; }
        public Kalem NetKar { get; }

        /// <summary>692 mizanda da, vergi hesabında da vergisiz: net kâr vergi öncesidir.</summary>
        public bool NetKarVergiOncesi { get; }

        /// <summary>Ana hesaplardaki bütün ters bakiyeler (kontrol şeridi).</summary>
        public IReadOnlyList<KalemHesabi> TersHesaplar { get; }

        private readonly AnalizVerisi _veri;
        private readonly Donem _donem;
        private readonly List<GelirTablosuCalculator.ComputedRow> _gelir;
        private readonly string[] _gelirGruplari;

        public DonemKalemleri(AnalizVerisi veri, Donem donem)
        {
            _veri = veri;
            _donem = donem;

            var aktif = MizanHesaplayici.Compute(veri.Mizan.Aktif, MaliTabloBolumu.Aktif);
            var pasif = MizanHesaplayici.Compute(veri.Mizan.Pasif, MaliTabloBolumu.Pasif);
            _gelir = GelirTablosuCalculator.Compute(
                veri.Mizan.GelirTablosu, veri.HamCari, veri.HamOnceki, veri.HesaplananVergi691);
            _gelirGruplari = GrupAdlari(veri.Mizan.GelirTablosu);

            Kalem Grup(List<MizanHesaplayici.ComputedRow> liste, string planAdi, string ad, bool sonuc = false)
            {
                var i = liste.FindIndex(r => AdEsit(r.Source.Ad, planAdi));
                return i < 0
                    ? new Kalem(ad, null, Array.Empty<KalemHesabi>(), sonuc)
                    : new Kalem(ad, Deger(liste[i]), Hesaplar(liste, MizanHesaplayici.GrupHesaplari(RowsOf(liste), i)), sonuc);
            }

            // 12 / 32: kod önekiyle; düzenleyici hesaplar (122, 129, 322) kendi işaretiyle dahildir.
            Kalem Onek(List<MizanHesaplayici.ComputedRow> liste, string onek, string ad)
            {
                var sira = Enumerable.Range(0, liste.Count).Where(i =>
                    liste[i].Source.Tip == SatirTipi.Account && liste[i].Source.Kod?.StartsWith(onek) == true).ToList();
                var dolu = sira.Where(i => Deger(liste[i]).HasValue).ToList();
                return new Kalem(ad, dolu.Count == 0 ? null : dolu.Sum(i => Deger(liste[i])!.Value), Hesaplar(liste, sira));
            }

            Kalem Genel(List<MizanHesaplayici.ComputedRow> liste, string ad) => new(ad,
                liste.Where(r => r.Source.Tip == SatirTipi.Total).Select(Deger).LastOrDefault(v => v.HasValue),
                Hesaplar(liste, Enumerable.Range(0, liste.Count).Where(i => liste[i].Source.Tip == SatirTipi.Account)));

            Donen = Grup(aktif, "I -DÖNEN VARLIKLAR", "Dönen Varlıklar");
            Duran = Grup(aktif, "II -DURAN VARLIKLAR", "Duran Varlıklar");
            Hazir = Grup(aktif, "A-Hazır Değerler", "Hazır Değerler");
            Menkul = Grup(aktif, "B-Menkul Kıymetler", "Menkul Kıymetler");
            Stok = Grup(aktif, "E-Stoklar", "Stoklar");
            TicariAlacak = Onek(aktif, "12", "Ticari Alacaklar (12)");
            AktifToplam = Genel(aktif, "Aktif Toplamı");

            Kvyk = Grup(pasif, "III-KISA VADELİ YABANCI KAYNAKLAR", "KVYK");
            Uvyk = Grup(pasif, "IV -UZUN VADELİ YABANCI KAYNAKLAR", "UVYK");
            TicariBorc = Onek(pasif, "32", "Ticari Borçlar (32)");

            // ── Gelir tablosu ──
            var brut = GelirGrubu("A-BRÜT SATIŞLAR");
            var indirim = GelirGrubu("B-SATIŞ İNDİRİMLERİ (-)");
            NetSatis = new Kalem("Net Satışlar",
                brut.Tutar.HasValue || indirim.Tutar.HasValue ? (brut.Tutar ?? 0m) + (indirim.Tutar ?? 0m) : null,
                brut.Hesaplar.Concat(indirim.Hesaplar).ToList());
            Smm = Gider(GelirGrubu("D-SATIŞLARIN MALİYETİ (-)"), "Satışların Maliyeti");
            Finansman = Gider(GelirGrubu("H-FİNANSMAN GİDERLERİ (-)"), "Finansman Gideri");
            BrutKar = AraToplam(r => AdEsit(r.Source.Ad, "BRÜT SATIŞ KARI VEYA ZARARI"), "Brüt Satış Kârı");
            FaaliyetKar = AraToplam(r => AdEsit(r.Source.Ad, "FAALİYET KARI VEYA ZARARI"), "Faaliyet Kârı");
            OlaganKar = AraToplam(r => AdEsit(r.Source.Ad, "OLAĞAN KAR VEYA ZARAR"), "Olağan Kâr");
            TicariKar = MizandaVar("690")
                ? SonucHesabi("690", "Ticari Kâr (690)")
                : AraToplam(r => r.Source.Kod == "690", "Ticari Kâr (690)");
            NetKar = MizandaVar("692")
                ? SonucHesabi("692", "Dönem Net Kârı (692)")
                : new Kalem("Dönem Net Kârı (692)", GelirDeger("692"),
                    TicariKar.Hesaplar.Concat(SonucHesabi("691", "691").Hesaplar).ToList(), Sonuc: true);
            NetKarVergiOncesi = NetKar.Tutar > 0m && !MizandaVar("691") && !MizandaVar("692")
                                && (donem == Donem.Onceki || (veri.HesaplananVergi691 ?? 0m) == 0m);

            // ── Özkaynak ve pasif: kapanış atılmamışsa dönem kârı eklenir (Bilanço ile aynı kural) ──
            var duzeltme = OzkaynakDuzeltmesi.DonemKari(veri.Mizan.Pasif, TicariKar.Tutar, donem);
            Ozkaynak = KarEkle(Grup(pasif, "V-ÖZ KAYNAKLAR", "Özkaynaklar", sonuc: true), duzeltme);
            PasifToplam = KarEkle(Genel(pasif, "Pasif Toplamı"), duzeltme);

            TersHesaplar = AktifToplam.Hesaplar.Concat(PasifToplam.Hesaplar)
                .Concat(HesaplarGelir(Enumerable.Range(0, _gelir.Count)))
                .Where(h => h.Ters).ToList();
        }

        private static bool AdEsit(string? a, string b) => string.Equals(a?.Trim(), b, StringComparison.OrdinalIgnoreCase);

        private static List<MizanSatir> RowsOf(List<MizanHesaplayici.ComputedRow> l) => l.Select(r => r.Source).ToList();

        private decimal? Deger(MizanHesaplayici.ComputedRow r) => _donem == Donem.Cari ? r.Cari : r.Onceki;
        private decimal? Deger(GelirTablosuCalculator.ComputedRow r) => _donem == Donem.Cari ? r.Cari : r.OncekiCari;

        private List<KalemHesabi> Hesaplar(List<MizanHesaplayici.ComputedRow> liste, IEnumerable<int> sira) => sira
            .Where(i => (Deger(liste[i]) ?? 0m) != 0m)
            .Select(i =>
            {
                var s = liste[i].Source;
                var bolum = s.Kod.StartsWith('1') || s.Kod.StartsWith('2') ? MaliTabloBolumu.Aktif : MaliTabloBolumu.Pasif;
                var ham = Deger(liste[i])!.Value * MaliTabloIsareti.Yon(bolum);
                return new KalemHesabi(s.Kod, s.Ad.Trim(), Deger(liste[i])!.Value, ham,
                    TersBakiye.Bilanco(s.Kod, s.Ad, bolum, ham), _donem);
            }).ToList();

        /// <summary>Ara toplamlara giren gelir tablosu hesapları; 690–692 ve bilgi amaçlı 7'li satırlar girmez.</summary>
        private List<KalemHesabi> HesaplarGelir(IEnumerable<int> sira) => sira
            .Where(i => _gelir[i].Source.Tip == SatirTipi.Account
                        && !GelirTablosuCalculator.ToplamaGirmeyenKodlar.Contains(_gelir[i].Source.Kod)
                        && (Deger(_gelir[i]) ?? 0m) != 0m)
            .Select(i =>
            {
                var s = _gelir[i].Source;
                var tutar = Deger(_gelir[i])!.Value;
                var ham = tutar * MaliTabloIsareti.Yon(MaliTabloBolumu.GelirTablosu);
                var kod = _veri.KaynakKod(s.Kod, _donem);
                var ad = kod != s.Kod && _veri.Adlar.TryGetValue(kod, out var a) ? a : s.Ad.Trim();
                return new KalemHesabi(kod, ad, tutar, ham, TersBakiye.GelirTablosu(_gelirGruplari[i], ham), _donem);
            }).ToList();

        private Kalem GelirGrubu(string planAdi)
        {
            var i = _gelir.FindIndex(r => AdEsit(r.Source.Ad, planAdi));
            return i < 0
                ? new Kalem(planAdi, null, Array.Empty<KalemHesabi>())
                : new Kalem(planAdi, Deger(_gelir[i]),
                    HesaplarGelir(MizanHesaplayici.GrupHesaplari(_veri.Mizan.GelirTablosu, i)));
        }

        /// <summary>Gelir tablosunda eksi duran gideri, oranda kullanılan artı tutara çevirir (mutlak değer değil).</summary>
        private static Kalem Gider(Kalem k, string ad) =>
            new(ad, -k.Tutar, k.Hesaplar.Select(h => h with { Tutar = -h.Tutar }).ToList());

        private Kalem AraToplam(Predicate<GelirTablosuCalculator.ComputedRow> satir, string ad)
        {
            var i = _gelir.FindIndex(satir);
            return i < 0
                ? new Kalem(ad, null, Array.Empty<KalemHesabi>(), Sonuc: true)
                : new Kalem(ad, Deger(_gelir[i]), HesaplarGelir(Enumerable.Range(0, i)), Sonuc: true);
        }

        private bool MizandaVar(string kod) => _veri.Ham(_donem).TryGetValue(kod, out var v) && v.HasValue;

        private decimal? GelirDeger(string kod) =>
            _gelir.FirstOrDefault(r => r.Source.Kod == kod) is { } r ? Deger(r) : null;

        /// <summary>690/691/692: sonuç satırı, yönü ters bakiye sayılmaz.</summary>
        private Kalem SonucHesabi(string kod, string ad)
        {
            var tutar = GelirDeger(kod);
            var hesaplar = (tutar ?? 0m) == 0m
                ? Array.Empty<KalemHesabi>()
                : new[] { new KalemHesabi(kod, _gelir.First(r => r.Source.Kod == kod).Source.Ad.Trim(), tutar!.Value, -tutar.Value, false, _donem) };
            return new Kalem(ad, tutar, hesaplar, Sonuc: true);
        }

        private Kalem KarEkle(Kalem k, decimal duzeltme) => duzeltme == 0m
            ? k
            : new Kalem(k.Ad, (k.Tutar ?? 0m) + duzeltme,
                k.Hesaplar.Append(new KalemHesabi("690", "Dönem kârı/zararı (gelir tablosundan)", duzeltme, -duzeltme, false, _donem)).ToList(),
                k.Sonuc);

        private static string[] GrupAdlari(List<MizanSatir> satirlar)
        {
            var adlar = new string[satirlar.Count];
            var grup = string.Empty;
            for (var i = 0; i < satirlar.Count; i++)
            {
                if (satirlar[i].Tip is SatirTipi.SubGroup or SatirTipi.MainGroup or SatirTipi.Other) grup = satirlar[i].Ad;
                adlar[i] = grup;
            }
            return adlar;
        }
    }
}
