using System.Globalization;
using WebApp.Domain.Models.FirmaKontrol;

namespace WebApp.Application.Services.Analiz
{
    public enum OranDurumu
    {
        Olumlu,
        Olumsuz,
        Referanssiz,

        /// <summary>Hesaplandı ama orana ters bakiyeli hesap giriyor: referansla karşılaştırılmaz.</summary>
        TersBakiye,
        Hesaplanamadi
    }

    /// <summary>Payın ya da paydanın bir parçası.</summary>
    /// <param name="Zorunlu">Kalem mizanda hiç yoksa oran kurulmaz; değilse 0 sayılır.</param>
    public sealed record Terim(Kalem Kalem, int Isaret = 1, bool Zorunlu = false);

    public sealed record Ifade(params Terim[] Terimler)
    {
        public decimal? Deger =>
            Terimler.Any(t => t.Zorunlu && t.Kalem.Tutar is null) || Terimler.All(t => t.Kalem.Tutar is null)
                ? null
                : Terimler.Sum(t => t.Isaret * (t.Kalem.Tutar ?? 0m));

        public string Ad => string.Concat(Terimler.Select((t, i) =>
            (i == 0 ? "" : t.Isaret < 0 ? " − " : " + ") + t.Kalem.Ad));
    }

    /// <summary>Oranın girdisi: hesaplanan dönem ve (devir oranları için) bir önceki dönem.</summary>
    public sealed record OranBaglami(DonemKalemleri D, DonemKalemleri? Oncesi);

    public sealed record OranTanimi(
        string Alan, string Ad, string Formul, string Aciklama,
        Func<OranBaglami, Ifade> Pay, Func<OranBaglami, Ifade> Payda)
    {
        public decimal? Referans { get; init; }
        public bool DusukIyi { get; init; }
        public bool Yuzde { get; init; }
        public string Birim { get; init; } = string.Empty;
        public int Ondalik { get; init; } = 2;

        /// <summary>Payda ortalama bakiyedir; önceki dönem mizanı olmadan hesaplanmaz.</summary>
        public bool IkiDonem { get; init; }

        /// <summary>Süre oranı: 365 / bu devir hızı.</summary>
        public string? Hiz { get; init; }

        /// <summary>Pay dönem net kârıdır; vergi düşülmemişse not gösterilir.</summary>
        public bool NetKarli { get; init; }

        public string ReferansMetni => Referans is not { } r ? "Referans yok"
            : (DusukIyi ? "≤ " : "≥ ") + (Yuzde ? "%" + (r * 100m).ToString("N0", OranHesaplayici.Tr) : r.ToString("N2", OranHesaplayici.Tr));

        public string Bicim(decimal? deger) => deger is not { } d ? "—"
            : Yuzde ? (d < 0m ? "−%" : "%") + Math.Abs(d * 100m).ToString("N2", OranHesaplayici.Tr)
            : d.ToString("N" + Ondalik, OranHesaplayici.Tr) + Birim;
    }

    public sealed record OranSonucu(OranTanimi Tanim, Ifade? Pay, Ifade? Payda, decimal? Deger, string? Sebep)
    {
        public IReadOnlyList<KalemHesabi> TersHesaplar { get; init; } = Array.Empty<KalemHesabi>();

        /// <summary>Tutarların geldiği kalemler (süre oranlarında devir hızının kalemleri).</summary>
        public IReadOnlyList<Kalem> Kaynaklar { get; init; } = Array.Empty<Kalem>();
        public decimal? Onceki { get; init; }
        public string? OncekiSebep { get; init; }
        public string? Not { get; init; }

        public decimal? Degisim => Deger - Onceki;

        public OranDurumu Durum =>
            Deger is not { } d ? OranDurumu.Hesaplanamadi
            : TersHesaplar.Count > 0 ? OranDurumu.TersBakiye
            : Tanim.Referans is not { } r ? OranDurumu.Referanssiz
            : (Tanim.DusukIyi ? d <= r : d >= r) ? OranDurumu.Olumlu : OranDurumu.Olumsuz;

        public string Yorum => Durum switch
        {
            OranDurumu.Hesaplanamadi => $"Hesaplanmadı: {Sebep}",
            OranDurumu.TersBakiye => "Orana ters bakiyeli hesap giriyor. Hesap düzeltilene kadar sonuç yorumlanmamalı.",
            OranDurumu.Olumlu => (Tanim.DusukIyi ? "Referansın altında, olumlu. " : "Referansın üstünde, olumlu. ") + Tanim.Aciklama,
            OranDurumu.Olumsuz => (Tanim.DusukIyi ? "Referansın üstünde, olumsuz. " : "Referansın altında, olumsuz. ") + Tanim.Aciklama,
            _ => (Deger < 0m && Pay is { Terimler: [{ Kalem.Sonuc: true }] } ? $"{Pay.Ad} eksi, oran da eksi. " : "") + Tanim.Aciklama
        };
    }

    /// <summary>
    /// 31 oranın TEK hesap yeri. Tutarlar gerçek işaretleriyle girer, mutlak değer alınmaz: zarar eksi oran verir.
    /// Sonuç yalnız iki durumda gizlenir: payda 0/eksi/yok, ya da orana giren bir kalemin toplamı ters.
    /// Tek bir hesabın ters bakiyesi sonucu gizlemez, <see cref="OranSonucu.TersHesaplar"/> ile işaretler.
    /// </summary>
    public static class OranHesaplayici
    {
        internal static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public const string OncekiYok = "önceki dönem mizanı yüklü değil (ortalama bakiye iki dönem gerektirir)";

        public const string Likidite = "Likidite";
        public const string Faaliyet = "Faaliyet";
        public const string FinansalYapi = "Finansal Yapı";
        public const string SatisKarliligi = "Satış Kârlılığı";
        public const string SermayeKarliligi = "Sermaye / Varlık Kârlılığı";

        private static Ifade T(Kalem k) => new(new Terim(k, Zorunlu: true));

        /// <summary>(önceki + cari) / 2, gerçek işaretlerle. Kalem dönemlerden birinde yoksa o dönem 0'dır.</summary>
        private static Kalem Ort(OranBaglami b, Func<DonemKalemleri, Kalem> sec)
        {
            var c = sec(b.D);
            var o = sec(b.Oncesi!);
            return new Kalem("Ortalama " + c.Ad,
                c.Tutar is null && o.Tutar is null ? null : ((c.Tutar ?? 0m) + (o.Tutar ?? 0m)) / 2m,
                c.Hesaplar.Concat(o.Hesaplar).ToList())
            { ToplamTers = c.ToplamTers || o.ToplamTers };
        }

        private static OranTanimi Lik(string ad, string formul, string aciklama, decimal? referans,
            Func<DonemKalemleri, Ifade> pay, Func<DonemKalemleri, Ifade> payda) =>
            new(Likidite, ad, formul, aciklama, b => pay(b.D), b => payda(b.D)) { Referans = referans };

        private static OranTanimi Devir(string ad, string formul, string aciklama,
            Func<DonemKalemleri, Kalem> pay, params Func<DonemKalemleri, Kalem>[] ortalamalar) =>
            new(Faaliyet, ad, formul, aciklama, b => T(pay(b.D)),
                b => new Ifade(ortalamalar.Select(o => new Terim(Ort(b, o))).ToArray()))
            { Birim = " defa", IkiDonem = true };

        private static OranTanimi Sure(string ad, string hiz, string aciklama) =>
            new(Faaliyet, ad, $"365 / {hiz}", aciklama, _ => new Ifade(), _ => new Ifade())
            { Birim = " gün", Ondalik = 0, IkiDonem = true, Hiz = hiz };

        private static OranTanimi Yapi(string ad, string formul, string aciklama, decimal? referans, bool dusukIyi, bool yuzde,
            Func<DonemKalemleri, Ifade> pay, Func<DonemKalemleri, Ifade> payda) =>
            new(FinansalYapi, ad, formul, aciklama, b => pay(b.D), b => payda(b.D))
            { Referans = referans, DusukIyi = dusukIyi, Yuzde = yuzde };

        private static OranTanimi Marj(string ad, string formul, string aciklama, Func<DonemKalemleri, Kalem> kar, bool netKarli = false) =>
            new(SatisKarliligi, ad, formul, aciklama, b => T(kar(b.D)), b => T(b.D.NetSatis)) { Yuzde = true, NetKarli = netKarli };

        private static OranTanimi Getiri(string ad, string formul, string aciklama, Func<DonemKalemleri, Kalem> payda) =>
            new(SermayeKarliligi, ad, formul, aciklama, b => T(b.D.NetKar), b => T(payda(b.D))) { Yuzde = true, NetKarli = true };

        private static Ifade YabanciKaynak(DonemKalemleri d) => new(new Terim(d.Kvyk), new Terim(d.Uvyk));

        public static readonly IReadOnlyList<OranTanimi> Tanimlar = new[]
        {
            // ── Likidite ──
            Lik("Cari Oran", "Dönen Varlıklar / KVYK", "Kısa vadeli borç ödeme gücü.", 1.50m,
                d => T(d.Donen), d => T(d.Kvyk)),
            Lik("Asit-Test Oranı", "(Dönen Varlıklar − Stok) / KVYK", "Stok hariç kısa vadeli ödeme gücü.", 1.00m,
                d => new(new Terim(d.Donen, Zorunlu: true), new Terim(d.Stok, -1)), d => T(d.Kvyk)),
            Lik("Stok Bağımlılık Oranı", "(KVYK − (Hazır Değer + Menkul Kıymet)) / Stok",
                "Kısa vadeli borcu karşılamada stoklara bağımlılığı ölçer.", null,
                d => new(new Terim(d.Kvyk, Zorunlu: true), new Terim(d.Hazir, -1), new Terim(d.Menkul, -1)), d => T(d.Stok)),
            Lik("Nakit Oran", "(Hazır Değer + Menkul Kıymet) / KVYK", "Stok ve alacaklar olmadan kısa vadeli borcu karşılama gücü.", 0.20m,
                d => new(new Terim(d.Hazir), new Terim(d.Menkul)), d => T(d.Kvyk)),
            Lik("Çabuk Oran", "Ticari Alacaklar (12) / Ticari Borçlar (32)", "Ticari alacakların ticari borçları karşılama gücü.", 1.00m,
                d => T(d.TicariAlacak), d => T(d.TicariBorc)),
            Lik("Faiz Karşılama Oranı", "Faaliyet Karı / Finansman Gideri", "Faaliyet kârının finansman giderini kaç kez karşıladığı.", 8.00m,
                d => T(d.FaaliyetKar), d => T(d.Finansman)),

            // ── Faaliyet ──
            Devir("Stok Devir Hızı", "Satışların Maliyeti / Ortalama Stok", "Stokun yılda kaç kez döndüğü.", d => d.Smm, d => d.Stok),
            Sure("Stok Devir Süresi", "Stok Devir Hızı", "Stokun ortalama kaç günde eridiği."),
            Devir("Alacak Devir Hızı", "Net Satışlar / Ortalama Ticari Alacak (12)", "Ticari alacakların yılda kaç kez tahsil edildiği.",
                d => d.NetSatis, d => d.TicariAlacak),
            Sure("Alacak Tahsil Süresi", "Alacak Devir Hızı", "Alacakların ortalama kaç günde tahsil edildiği."),
            Devir("Borç Devir Hızı", "Satışların Maliyeti / Ortalama Ticari Borç (32)", "Ticari borçların yılda kaç kez ödendiği.",
                d => d.Smm, d => d.TicariBorc),
            Sure("Borç Ödeme Süresi", "Borç Devir Hızı", "Borçların ortalama kaç günde ödendiği."),
            Devir("Dönen Varlık Devir Hızı", "Net Satışlar / Ortalama Dönen Varlıklar", "Dönen varlıkların satışa dönüşme verimi.",
                d => d.NetSatis, d => d.Donen),
            Devir("Duran Varlık Devir Hızı", "Net Satışlar / Ortalama Duran Varlıklar", "Duran varlıkların satışa dönüşme verimi.",
                d => d.NetSatis, d => d.Duran),
            Devir("Aktif Devir Hızı", "Net Satışlar / Ortalama Aktif Toplamı", "Toplam varlıkların satış üretme verimi (dönen + duran).",
                d => d.NetSatis, d => d.Donen, d => d.Duran),

            // ── Finansal yapı ──
            Yapi("Finansal Kaldıraç (Borç) Oranı", "Yabancı Kaynak / Pasif", "Varlıkların ne kadarının borçla finanse edildiği.", 0.50m, true, true,
                YabanciKaynak, d => T(d.PasifToplam)),
            Yapi("Özkaynak Oranı", "Özkaynaklar / Pasif", "Varlıkların ne kadarının özkaynakla finanse edildiği.", 0.50m, false, true,
                d => T(d.Ozkaynak), d => T(d.PasifToplam)),
            Yapi("Devamlı Sermaye Oranı", "(UVYK + Özkaynak) / Pasif", "Uzun vadeli kaynakların pasif içindeki payı.", null, false, true,
                d => new(new Terim(d.Uvyk), new Terim(d.Ozkaynak)), d => T(d.PasifToplam)),
            Yapi("Finansman Oranı", "Özkaynak / Yabancı Kaynak", "Özkaynağın yabancı kaynağa oranı.", 1.00m, false, false,
                d => T(d.Ozkaynak), YabanciKaynak),

            // ── Satış kârlılığı ──
            Marj("Brüt Satış Karlılığı", "Brüt Satış Karı / Net Satışlar", "Brüt kârın satışlara oranı.", d => d.BrutKar),
            Marj("Faaliyet Karlılığı", "Faaliyet Karı / Net Satışlar", "Esas faaliyet kârının satışlara oranı.", d => d.FaaliyetKar),
            Marj("Olağan Karlılık", "Olağan Kar / Net Satışlar", "Olağan kârın satışlara oranı.", d => d.OlaganKar),
            Marj("Ticari Karlılık", "Ticari Kar (690) / Net Satışlar", "Dönem ticari kârının satışlara oranı.", d => d.TicariKar),
            Marj("Net Kar Marjı", "Dönem Net Karı / Net Satışlar", "Dönem net kârının satışlara oranı.", d => d.NetKar, netKarli: true),

            // ── Sermaye / varlık kârlılığı ──
            Getiri("Dönem Net Karı / Dönen Varlıklar", "Dönem Net Karı / Dönen Varlıklar", "Net kârın dönen varlıklara getirisi.", d => d.Donen),
            Getiri("Dönem Net Karı / Duran Varlıklar", "Dönem Net Karı / Duran Varlıklar", "Net kârın duran varlıklara getirisi.", d => d.Duran),
            Getiri("Aktif Karlılığı (ROA)", "Dönem Net Karı / Aktif Toplam", "Net kârın toplam varlıklara getirisi.", d => d.AktifToplam),
            Getiri("Dönem Net Karı / KVYK", "Dönem Net Karı / KVYK", "Net kârın kısa vadeli yabancı kaynağa oranı.", d => d.Kvyk),
            Getiri("Dönem Net Karı / UVYK", "Dönem Net Karı / UVYK", "Net kârın uzun vadeli yabancı kaynağa oranı.", d => d.Uvyk),
            Getiri("Özkaynak Karlılığı (ROE)", "Dönem Net Karı / Özkaynak", "Net kârın özkaynağa getirisi.", d => d.Ozkaynak),
            Getiri("Dönem Net Karı / Pasif Toplam", "Dönem Net Karı / Pasif Toplam", "Net kârın toplam kaynaklara getirisi.", d => d.PasifToplam),
        };

        public static IReadOnlyList<OranSonucu> Hesapla(DonemKalemleri cari, DonemKalemleri? onceki)
        {
            var simdi = new OranBaglami(cari, onceki);
            var gecmis = onceki is null ? null : new OranBaglami(onceki, null);

            return Tanimlar.Select(t =>
            {
                var s = Tek(t, simdi);
                if (gecmis is null)
                    return s with { OncekiSebep = "önceki dönem mizanı yüklü değil" };

                var o = Tek(t, gecmis);
                var notlar = new[]
                {
                    t.NetKarli && cari.NetKarVergiOncesi ? "Net kâr vergi öncesi: mizanda 691/692 yok, hesaplanan vergi 0." : null,
                    t.NetKarli && onceki!.NetKarVergiOncesi ? "Önceki dönemin net kârı vergi öncesi: önceki mizanda 691/692 yok." : null,
                    o.TersHesaplar.Count > 0 && !t.IkiDonem ? "Önceki dönem değerine de ters bakiyeli hesap giriyor." : null
                }.Where(n => n is not null);

                return s with
                {
                    Onceki = o.Deger,
                    OncekiSebep = t.IkiDonem ? "bir önceki yılın da mizanı gerekir" : o.Sebep,
                    Not = string.Join(" ", notlar) is { Length: > 0 } n ? n : null
                };
            }).ToList();
        }

        private static OranSonucu Tek(OranTanimi t, OranBaglami b)
        {
            if (t.IkiDonem && b.Oncesi is null) return new OranSonucu(t, null, null, null, OncekiYok);

            if (t.Hiz is not null)
            {
                var hiz = Tek(Tanimlar.First(x => x.Ad == t.Hiz), b);
                if (hiz.Deger is not { } h) return hiz with { Tanim = t, Pay = null, Payda = null };

                var payda365 = new Ifade(new Terim(new Kalem(t.Hiz, h, Array.Empty<KalemHesabi>())));
                var pay365 = new Ifade(new Terim(new Kalem("Gün", 365m, Array.Empty<KalemHesabi>())));
                return h == 0m
                    ? hiz with { Tanim = t, Pay = pay365, Payda = payda365, Deger = null, Sebep = $"{t.Hiz} sıfır" }
                    : hiz with { Tanim = t, Pay = pay365, Payda = payda365, Deger = 365m / h };
            }

            var pay = t.Pay(b);
            var payda = t.Payda(b);
            var kalemler = pay.Terimler.Concat(payda.Terimler).Select(x => x.Kalem).ToList();
            var sebep = Engel(kalemler, pay, payda);

            return new OranSonucu(t, pay, payda, sebep is null ? pay.Deger / payda.Deger : null, sebep)
            {
                Kaynaklar = kalemler,
                TersHesaplar = kalemler.SelectMany(k => k.Hesaplar).Where(h => h.Ters)
                    .DistinctBy(h => (h.Kod, h.Donem)).ToList()
            };
        }

        /// <summary>Sonucu gizleyen neden; yoksa null.</summary>
        private static string? Engel(List<Kalem> kalemler, Ifade pay, Ifade payda)
        {
            if (kalemler.FirstOrDefault(k => k.ToplamTers) is { } ters) return $"{ters.Ad} toplamı ters bakiyeli";
            if (payda.Deger is not { } p) return $"{payda.Ad} mizanda yok";
            if (p == 0m) return $"{payda.Ad} sıfır";
            if (p < 0m) return $"{payda.Ad} eksi";
            return pay.Deger is null ? $"{pay.Ad} mizanda yok" : null;
        }
    }
}
