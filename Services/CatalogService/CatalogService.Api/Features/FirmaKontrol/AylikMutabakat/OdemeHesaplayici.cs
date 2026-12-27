using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat
{
    public enum OdemeDurumu { KayitYok, Odenecek, Tutuyor, DagilimYanlis, Acik, Fazla }

    /// <param name="Tahakkuk">Dönem içi net alacak (açılış hariç; bordro fişindeki teşvik borcu tahakkuku azaltır).</param>
    /// <param name="Odenen">Dönemi izleyen ayda ödenen.</param>
    /// <param name="Acik">Ertesi ay sonu bakiyesi − ertesi ayın tahakkuku; 0'dan küçükse 0.</param>
    /// <param name="Fazla">Ödeme günündeki borcu aşan kısım.</param>
    /// <param name="ErkenOdeme">Ertesi ayın tahakkukundan da ödenmiş görünen tutar; aynı ay içi ödeme de olabilir, durum değiştirmez.</param>
    public sealed record HesapOdemesi(string Kod, string Ad, decimal Tahakkuk, decimal Odenen, decimal Acik, decimal Fazla, decimal ErkenOdeme)
    {
        /// <summary>Ödeme fişinde bu hesaba yazılması gereken tutar.</summary>
        public decimal Olmali => Odenen + Acik - Fazla;
    }

    /// <param name="FazlaFisler">Fazla yazılan ödeme fişlerinin numaraları.</param>
    public sealed record OdemeSonucu(OdemeDurumu Durum, IReadOnlyList<HesapOdemesi> Hesaplar, IReadOnlyList<string> FazlaFisler)
    {
        public decimal Tahakkuk => Hesaplar.Sum(h => h.Tahakkuk);
        public decimal Acik => Hesaplar.Sum(h => h.Acik);
        public decimal Fazla => Hesaplar.Sum(h => h.Fazla);
    }

    /// <summary>
    /// 360/361 tahakkuk ve ertesi ay ödeme kontrolü, alt hesap bazında. Muhtasar, SGK ve Bordro Mutabakatı'nın
    /// "Yıl sonu" görünümü aynı hesabı kullanır. Saf.
    ///
    /// Fişte hesabın neti alacaksa tahakkuk, borçsa ödemedir. İki istisna: bordro fişi ve karşılığı yalnız 6'lı/7'li
    /// hesap olan fişler (teşvik, ters kayıt) tahakkuku azaltır; yalnız 360/361 hesapları arasındaki virman ödemenin
    /// yer değiştirmesidir (yanlış dağılımı düzelten fiş).
    /// </summary>
    public static class OdemeHesaplayici
    {
        private sealed record AyHareketi(decimal Tahakkuk, decimal Odenen, decimal Fazla);

        /// <param name="vadeGunu">Muavin ertesi ayın bu gününe ulaşmadıysa ödenmemiş tutar sorun sayılmaz.</param>
        public static OdemeSonucu Hesapla(
            MuavinDefteri d, IReadOnlyList<string> hesaplar, Func<MuavinFisi, bool> bordroFisiMi, int basAy, int bitAy, int vadeGunu)
        {
            var sonuc = Hesapla(d, hesaplar, bordroFisiMi, basAy, bitAy, vadeGunu, virmanOdeme: true);

            // 360/361 arası virman ödemeyi değil tahakkuku düzeltiyor olabilir; öyle sayınca tutuyorsa o yorum doğrudur.
            if (sonuc.Durum is OdemeDurumu.Acik or OdemeDurumu.Fazla or OdemeDurumu.DagilimYanlis
                && d.AyFisleri(bitAy + 1).Any(VirmanMi))
            {
                var diger = Hesapla(d, hesaplar, bordroFisiMi, basAy, bitAy, vadeGunu, virmanOdeme: false);
                if (diger.Durum == OdemeDurumu.Tutuyor) return diger;
            }
            return sonuc;
        }

        private static OdemeSonucu Hesapla(
            MuavinDefteri d, IReadOnlyList<string> hesaplar, Func<MuavinFisi, bool> bordroFisiMi, int basAy, int bitAy, int vadeGunu, bool virmanOdeme)
        {
            var ertesi = bitAy + 1;
            var ertesiVar = d.AyVar(ertesi);
            var fazlaFisler = new List<string>();

            var liste = new List<HesapOdemesi>();
            foreach (var kod in hesaplar)
            {
                var tahakkuk = Enumerable.Range(basAy, bitAy - basAy + 1).Sum(ay => Ay(d, kod, bordroFisiMi, ay, virmanOdeme, null).Tahakkuk);
                decimal odenen = 0m, acik = 0m, fazla = 0m, erken = 0m;
                if (ertesiVar)
                {
                    var e = Ay(d, kod, bordroFisiMi, ertesi, virmanOdeme, fazlaFisler);
                    var kalan = -d.AySonuBakiyesi(ertesi, kod) - e.Tahakkuk;
                    (odenen, acik, fazla) = (e.Odenen, Math.Max(0m, kalan), e.Fazla);
                    erken = Math.Max(0m, -kalan - fazla);
                }
                if (tahakkuk != 0m || odenen != 0m || acik != 0m || fazla != 0m)
                    liste.Add(new HesapOdemesi(kod, d.Hesaplar[kod], tahakkuk, odenen, acik, fazla, erken));
            }

            var acikVar = liste.Any(h => !MuavinDefteri.Tutar(h.Acik));
            var fazlaVar = liste.Any(h => !MuavinDefteri.Tutar(h.Fazla));
            var durum =
                !acikVar && !fazlaVar && liste.All(h => MuavinDefteri.Tutar(h.Tahakkuk)) ? OdemeDurumu.KayitYok
                : !ertesiVar || (acikVar && !d.AyTamam(ertesi, vadeGunu)) ? OdemeDurumu.Odenecek
                : acikVar && fazlaVar ? OdemeDurumu.DagilimYanlis
                : acikVar ? OdemeDurumu.Acik
                : fazlaVar ? OdemeDurumu.Fazla
                : OdemeDurumu.Tutuyor;
            return new OdemeSonucu(durum, liste, fazlaFisler.Distinct().ToList());
        }

        private static AyHareketi Ay(
            MuavinDefteri d, string kod, Func<MuavinFisi, bool> bordroFisiMi, int ay, bool virmanOdeme, List<string>? fazlaFisler)
        {
            var borc = -d.AySonuBakiyesi(ay - 1, kod);   // Ocak'ta açılış bakiyesi
            decimal tahakkuk = 0m, odenen = 0m, fazla = 0m;

            foreach (var gun in d.AyFisleri(ay).Where(f => f.Satirlar.Any(s => s.HesapKodu == kod)).GroupBy(f => f.Tarih).OrderBy(g => g.Key))
            {
                var odemeler = new List<(string No, decimal Tutar)>();
                foreach (var f in gun)
                {
                    var net = -f.NetBorc(k => k == kod);
                    var virman = VirmanMi(f);
                    var tahakkukMu = virman ? !virmanOdeme : net >= 0m || bordroFisiMi(f) || GelirGiderKarsilikli(f);
                    if (tahakkukMu) { tahakkuk += net; borc += net; }   // aynı gün önce tahakkuk
                    else odemeler.Add((f.No, -net));
                }

                foreach (var (no, tutar) in odemeler)
                {
                    if (tutar > 0m)
                    {
                        var asan = Math.Max(0m, tutar - Math.Max(0m, borc));
                        fazla += asan;
                        if (!MuavinDefteri.Tutar(asan)) fazlaFisler?.Add(no);
                    }
                    else fazla = Math.Max(0m, fazla + tutar);   // düzeltme virmanı fazlayı geri alır
                    borc -= tutar;
                    odenen += tutar;
                }
            }
            return new AyHareketi(tahakkuk, odenen, fazla);
        }

        private static string Ana(string kod) => kod.Split(' ')[0];

        private static bool VirmanMi(MuavinFisi f) => f.Satirlar.All(s => Ana(s.HesapKodu) is "360" or "361");

        /// <summary>Alacak satırlarının tamamı 6'lı/7'li ya da 360/361: ortada ödeme (kasa, banka, mahsup) yok.</summary>
        private static bool GelirGiderKarsilikli(MuavinFisi f) =>
            f.Satirlar.Where(s => s.Alacak > 0m).All(s => s.HesapKodu[0] is '6' or '7' || Ana(s.HesapKodu) is "360" or "361");
    }
}
