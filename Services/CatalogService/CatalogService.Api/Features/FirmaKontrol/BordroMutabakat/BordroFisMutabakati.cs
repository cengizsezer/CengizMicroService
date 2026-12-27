using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    /// <summary>
    /// Her ayın bordrosu ile o ayın bordro FİŞİNİN karşılaştırması (Luca muavininden) — TEK hesap yeri. Bordro
    /// Mutabakatı'nın "Ay ay" ve "Yıl sonu" görünümleri ile Aylık Mutabakat'ın Bordro sütunu bunu kullanır. Saf.
    /// Bordrodan beklenen tutarlar <see cref="BordroMutabakatHesaplayici"/>'dedir.
    /// </summary>
    public static class BordroFisMutabakati
    {
        public const string SgkNotu = "Aralık primi Ocak içinde ödenmezse gider yazılamaz.";

        /// <summary>SGK primi ayın sonuna kadar ödenir.</summary>
        public const int SgkVadeGunu = 28;

        private static readonly MutabakatHesapGrubu[] KalemSirasi =
        [
            MutabakatHesapGrubu.PersonelGideri, MutabakatHesapGrubu.PersoneleBorclar335, MutabakatHesapGrubu.OdenecekVergiler360,
            MutabakatHesapGrubu.OdenecekSgk361, MutabakatHesapGrubu.TesvikGeliri602
        ];

        private sealed record Kodlar(
            List<string> Gider, List<string> Net, List<string> Vergi, List<string> Sgk, List<string> Tesvik, List<string> Haric)
        {
            public List<string> Grup(MutabakatHesapGrubu g) => g switch
            {
                MutabakatHesapGrubu.PersonelGideri => Gider,
                MutabakatHesapGrubu.PersoneleBorclar335 => Net,
                MutabakatHesapGrubu.OdenecekVergiler360 => Vergi,
                MutabakatHesapGrubu.OdenecekSgk361 => Sgk,
                _ => Tesvik
            };

            public bool Say(MutabakatHesapGrubu g, string kod) => HesapKodlari.Kapsar(Grup(g), kod) && !HesapKodlari.Kapsar(Haric, kod);
        }

        private static Kodlar KodlariAl(BordroHesapEslemesiDto e) => new(
            HesapKodlari.Temizle(e.GiderHesaplari), HesapKodlari.Temizle(e.NetHesaplari),
            HesapKodlari.Temizle(e.GvHesaplari.Concat(e.DvHesaplari)), HesapKodlari.Temizle(e.SgkHesaplari),
            HesapKodlari.Temizle(e.TesvikGelirHesaplari), HesapKodlari.Temizle(e.HaricHesaplar));

        /// <summary>Eşleştirmeye göre fişin bordro fişi olup olmadığı.</summary>
        public static Func<MuavinFisi, bool> BordroFisiMi(BordroHesapEslemesiDto e)
        {
            var k = KodlariAl(e);
            return f => MuavinDefteri.BordroFisiMi(f, k.Gider, k.Haric);
        }

        public static BordroAyAyDto Hesapla(MuavinDefteri d, IReadOnlyCollection<BordroIcmalAyDto> icmal, BordroHesapEslemesiDto esleme)
        {
            var k = KodlariAl(esleme);
            var sekil = esleme.TesvikKayitSekli;
            var bordroFisleri = d.Fisler.Where(f => MuavinDefteri.BordroFisiMi(f, k.Gider, k.Haric)).ToList();

            var sonuc = new BordroAyAyDto { Yil = d.Yil };
            for (var ay = 1; ay <= 12; ay++)
                sonuc.Aylar.Add(AyKur(ay, icmal.FirstOrDefault(a => a.Ay == ay), bordroFisleri.Where(f => f.Tarih.Month == ay).ToList(), k, sekil));

            sonuc.Oneri = HaricOnerisi(d, icmal, bordroFisleri, sonuc.Aylar, k);
            sonuc.YilSonu = YilSonu(d, icmal, esleme, bordroFisleri, sonuc.Aylar, k);

            if (esleme.VarsayilanMi)
                sonuc.Uyarilar.Add("Hesap eşleştirmesi yapılmadı; varsayılan kodlar kullanılıyor. Gider 770 değilse bordro fişleri bulunamaz.");
            foreach (var a in sonuc.Aylar.Where(a => a.Fisler.Count > 0 && icmal.Any(i => i.Ay == a.Ay && i.BordroYok)))
                sonuc.Uyarilar.Add($"{MutabakatMetni.AyAdi(a.Ay)} \"bordro yok\" işaretli ama muavinde bordro fişi var: {string.Join(", ", a.Fisler.Select(f => f.No))}.");
            return sonuc;
        }

        private static BordroAyDto AyKur(int ay, BordroIcmalAyDto? kayit, List<MuavinFisi> fisler, Kodlar k, TesvikKayitSekli sekil)
        {
            var bordro = kayit is null ? null : Satir(kayit);
            var dto = new BordroAyDto
            {
                Ay = ay,
                Maliyet = bordro is null || kayit!.BordroYok ? null : BordroMutabakatHesaplayici.Gider(bordro, sekil),
                Fisler = fisler.Select(f => new BordroFisiDto
                {
                    No = f.No,
                    Tarih = f.Tarih,
                    Gider = f.NetBorc(h => k.Say(MutabakatHesapGrubu.PersonelGideri, h)),
                }).ToList(),
            };

            foreach (var g in KalemSirasi)
            {
                decimal? fis = fisler.Count == 0 ? null
                    : fisler.Sum(f => f.NetBorc(h => k.Say(g, h))) * (g == MutabakatHesapGrubu.PersonelGideri ? 1 : -1);
                dto.Kalemler.Add(Kalem(g, bordro is null ? null : Beklenen(g, bordro, sekil), fis));
            }

            var bordroVar = kayit is { BordroYok: false };
            dto.Durum = (bordroVar, fisler.Count > 0) switch
            {
                (true, false) => BordroAyDurumu.FisYok,
                (false, false) => BordroAyDurumu.KayitYok,
                (false, true) when kayit is null => BordroAyDurumu.BordroYok,
                _ => dto.Kalemler.All(x => x.Tutuyor) ? BordroAyDurumu.Tutuyor : BordroAyDurumu.Fark,
            };
            return dto;
        }

        private static BordroKalemDto Kalem(MutabakatHesapGrubu g, decimal? bordro, decimal? fis)
        {
            var fark = fis - bordro;
            return new BordroKalemDto { HesapGrubu = g, Bordro = bordro, Fis = fis, Fark = fark, Tutuyor = fark is { } x && MuavinDefteri.Tutar(x) };
        }

        private static decimal Beklenen(MutabakatHesapGrubu g, BordroIcmalAySatiri a, TesvikKayitSekli sekil) => g switch
        {
            MutabakatHesapGrubu.PersonelGideri => BordroMutabakatHesaplayici.Gider(a, sekil),
            MutabakatHesapGrubu.PersoneleBorclar335 => a.Net,
            MutabakatHesapGrubu.OdenecekVergiler360 => BordroMutabakatHesaplayici.Vergi360(a),
            MutabakatHesapGrubu.OdenecekSgk361 => BordroMutabakatHesaplayici.Sgk361(a),
            _ => BordroMutabakatHesaplayici.Tesvik602(a, sekil)
        };

        private static BordroIcmalAySatiri Satir(BordroIcmalAyDto a) => new(
            a.Ay, a.PersonelSayisi, a.Brut, a.SgkIsci, a.IssizlikIsci, a.SgkIsveren, a.IssizlikIsveren,
            a.TesvikIndirimi, a.OdenecekGv, a.OdenecekDv, a.Net);

        /// <summary>335 farkı bordrodaki özel kesintiye eşitse, o tutarı taşıyan 335 alt hesabını önerir.</summary>
        private static string? HaricOnerisi(
            MuavinDefteri d, IReadOnlyCollection<BordroIcmalAyDto> icmal, List<MuavinFisi> fisler, List<BordroAyDto> aylar, Kodlar k)
        {
            if (k.Haric.Count > 0) return null;

            var eslesen = new List<(int Ay, decimal Tutar)>();
            foreach (var a in aylar)
            {
                if (icmal.FirstOrDefault(i => i.Ay == a.Ay) is not { BordroYok: false } kayit) continue;
                var fark = a.Kalemler.Single(x => x.HesapGrubu == MutabakatHesapGrubu.PersoneleBorclar335).Fark;
                var kesinti = BordroMutabakatHesaplayici.OzelKesinti(Satir(kayit));
                if (fark is { } f && kesinti >= MuavinDefteri.Tolerans && MuavinDefteri.Tutar(f - kesinti)) eslesen.Add((a.Ay, kesinti));
            }
            if (eslesen.Count == 0) return null;

            var adaylar = d.Hesaplar.Keys.Where(h => k.Say(MutabakatHesapGrubu.PersoneleBorclar335, h))
                .Where(h => eslesen.All(e => MuavinDefteri.Tutar(-fisler.Where(f => f.Tarih.Month == e.Ay).Sum(f => f.NetBorc(x => x == h)) - e.Tutar)))
                .ToList();
            var bas = $"{eslesen.Count} ayda 335 farkı bordrodaki özel kesintiye eşit (toplam {MutabakatMetni.Para(eslesen.Sum(e => e.Tutar))}).";
            return adaylar.Count == 1
                ? $"{bas} {HesapKodlari.Goster(adaylar[0])} {d.Hesaplar[adaylar[0]]} hesabını Hesap eşleştirmesi'nde \"Hariç hesaplar\"a ekleyebilirsiniz."
                : $"{bas} Özel kesintinin yazıldığı 335 alt hesabını Hesap eşleştirmesi'nde \"Hariç hesaplar\"a ekleyebilirsiniz.";
        }

        private static BordroYilSonuDto YilSonu(
            MuavinDefteri d, IReadOnlyCollection<BordroIcmalAyDto> icmal, BordroHesapEslemesiDto esleme,
            List<MuavinFisi> bordroFisleri, List<BordroAyDto> aylar, Kodlar k)
        {
            var dto = new BordroYilSonuDto
            {
                SgkNotu = SgkNotu,
                EksikBordroAylari = aylar.Where(a => a.Durum == BordroAyDurumu.BordroYok).Select(a => a.Ay).ToList(),
                BakiyeTarihi = d.AyTamam(12) || d.SonFisTarihi is null ? d.AySonu(12) : d.SonFisTarihi.Value,
            };

            foreach (var g in new[] { MutabakatHesapGrubu.PersonelGideri, MutabakatHesapGrubu.TesvikGeliri602 })
            {
                var kalemler = aylar.Select(a => a.Kalemler.Single(x => x.HesapGrubu == g)).ToList();
                var toplam = Kalem(g, Topla(kalemler.Select(x => x.Bordro)), Topla(kalemler.Select(x => x.Fis)));
                // 11 aylık bordro 12 aylık fişle kıyaslanmaz.
                if (dto.EksikBordroAylari.Count > 0) (toplam.Fark, toplam.Tutuyor) = (null, false);
                dto.Toplamlar.Add(toplam);
            }

            // Yıl sonunda borç hesaplarında yalnız Aralık tahakkuku kalmalı.
            foreach (var g in new[] { MutabakatHesapGrubu.PersoneleBorclar335, MutabakatHesapGrubu.OdenecekVergiler360, MutabakatHesapGrubu.OdenecekSgk361 })
                dto.Bakiyeler.Add(Kalem(g, aylar[11].Kalemler.Single(x => x.HesapGrubu == g).Bordro, -d.AySonuBakiyesi(12, h => k.Say(g, h))));

            var sgk = VergiHesaplari.Sgk(d, esleme);
            for (var ay = 1; ay <= 12; ay++)
            {
                var o = OdemeHesaplayici.Hesapla(d, sgk, bordroFisleri.Contains, ay, ay, SgkVadeGunu);
                var (metin, ton) = o.Durum == OdemeDurumu.Tutuyor ? ("Ödendi", HucreTonu.Tutuyor) : MutabakatMetni.Odeme(o, ay);
                dto.SgkOdemeleri.Add(new SgkOdemeDto
                {
                    Ay = ay, Tahakkuk = o.Tahakkuk, Odenen = o.Hesaplar.Sum(h => h.Odenen), Acik = o.Acik, Fazla = o.Fazla, Durum = metin, Ton = ton
                });
            }

            // Kardeş hesap: en az üç kırılımlı kodun yanındakiler. "740.01" eşliyse 740.07 bakım onarım gibi ilgisiz
            // gruplardır; yalnız 770.01.001 gibi kodların yanındaki 770.01.* sayılır.
            var ustler = k.Gider.Select(g => g.Split(' ')).Where(p => p.Length >= 3).Select(p => string.Join(' ', p[..^1])).Distinct().ToList();
            dto.BordroDisiHesaplar = d.Hesaplar
                .Where(h => HesapKodlari.Kapsar(ustler, h.Key) && !ustler.Contains(h.Key) && !HesapKodlari.Kapsar(k.Gider, h.Key) && !HesapKodlari.Kapsar(k.Haric, h.Key))
                .Select(h => new MuavinHesabiDto { Kod = h.Key, Ad = h.Value, Bakiye = d.AySonuBakiyesi(12, h.Key) })
                .ToList();

            dto.BordroDisiHareketler = d.Fisler.Except(bordroFisleri).Where(f => !f.Acilis && !f.Kapanis)
                .SelectMany(f => f.Satirlar)
                .Where(s => k.Say(MutabakatHesapGrubu.PersonelGideri, s.HesapKodu))
                .Select(s => new BordroDisiHareketDto
                {
                    Tarih = s.Tarih, FisNo = s.FisNo, HesapKodu = s.HesapKodu, HesapAdi = s.HesapAdi, Aciklama = s.Aciklama, Tutar = s.Borc - s.Alacak
                }).ToList();
            return dto;
        }

        private static decimal? Topla(IEnumerable<decimal?> tutarlar)
        {
            var dolu = tutarlar.OfType<decimal>().ToList();
            return dolu.Count == 0 ? null : dolu.Sum();
        }
    }
}
