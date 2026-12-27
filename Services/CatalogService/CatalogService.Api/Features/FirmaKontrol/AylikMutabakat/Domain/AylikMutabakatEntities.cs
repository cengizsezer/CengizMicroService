using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler;
using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain
{
    /// <summary>Tutarın nereden geldiği. Sütunda null = elle girildi.</summary>
    public enum TutarKaynagi : byte { Pdf = 1 }

    /// <summary>
    /// Kullanıcının beyanname ve tahakkuktan elle girdiği ya da KDV1 PDF'inden okunan ay tutarları. (FirmaId, Yil, Ay) tekil. Null = girilmedi;
    /// bütün alanlar null olunca kayıt silinir.
    /// </summary>
    public class AylikBeyanTutari
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>1-12.</summary>
        public int Ay { get; set; }

        public decimal? KdvDevreden { get; set; }
        public decimal? KdvOdenecek { get; set; }

        public TutarKaynagi? KdvDevredenKaynak { get; set; }
        public TutarKaynagi? KdvOdenecekKaynak { get; set; }

        // ---- Yalnız KDV1 PDF'inden gelir; PDF okunmadıysa hepsi null ----

        /// <summary>Beyannamedeki yerel saat (UTC değil). Dolu = bu ayın KDV1'i PDF'ten okundu.</summary>
        public DateTime? KdvOnayZamani { get; set; }
        public string? KdvDonemTipi { get; set; }
        public decimal? KdvOncekiDevreden { get; set; }
        public decimal? KdvIndirilecek { get; set; }

        /// <summary>109 kodlu indirim; <see cref="KdvIndirilecek"/> toplamına dahildir. Beyannamede yoksa null.</summary>
        public decimal? KdvSorumluIndirim { get; set; }

        /// <summary>Hesaplanan + ilave edilecek KDV.</summary>
        public decimal? KdvToplam { get; set; }
        public decimal? KdvTecil { get; set; }
        public decimal? KdvIade { get; set; }
        public decimal? KdvIstisnaTeslim { get; set; }
        public decimal? KdvTeslimBedeli { get; set; }

        /// <summary>Yalnız elle girilir (PDF: <see cref="MuhtasarBeyani"/>). 3 aylık muhtasarda dönemin son ayında, dönem toplamı.</summary>
        public decimal? MuhtasarToplam { get; set; }
        public decimal? SgkToplam { get; set; }

        /// <summary>UTC.</summary>
        public DateTime GuncellenmeTarihi { get; set; } = DateTime.UtcNow;

        public bool PdfVar => KdvOnayZamani is not null;
        public bool KdvVar => PdfVar || KdvDevreden is not null || KdvOdenecek is not null;
        public bool Bos => !KdvVar && MuhtasarToplam is null && SgkToplam is null;

        public static AylikBeyanTutari PdftenKur(Kdv1Beyani b)
        {
            var t = new AylikBeyanTutari();
            t.PdfYaz(b);
            return t;
        }

        /// <summary>KDV alanlarının tamamını beyannamedekilerle değiştirir; Muhtasar ve SGK'ya dokunmaz.</summary>
        public void PdfYaz(Kdv1Beyani b)
        {
            (KdvDevreden, KdvOdenecek) = (b.SonrakiDevreden, b.Odenecek);
            (KdvDevredenKaynak, KdvOdenecekKaynak) = (TutarKaynagi.Pdf, TutarKaynagi.Pdf);
            (KdvOnayZamani, KdvDonemTipi) = (b.OnayZamani, b.DonemTipi);
            (KdvOncekiDevreden, KdvIndirilecek, KdvSorumluIndirim, KdvToplam) = (b.OncekiDevreden, b.Indirilecek, b.SorumluIndirim, b.Toplam);
            (KdvTecil, KdvIade, KdvIstisnaTeslim, KdvTeslimBedeli) = (b.Tecil, b.Iade, b.IstisnaTeslim, b.TeslimBedeli);
        }

        public void KdvSil()
        {
            (KdvDevreden, KdvOdenecek, KdvDevredenKaynak, KdvOdenecekKaynak, KdvOnayZamani, KdvDonemTipi) = (null, null, null, null, null, null);
            (KdvOncekiDevreden, KdvIndirilecek, KdvSorumluIndirim, KdvToplam) = (null, null, null, null);
            (KdvTecil, KdvIade, KdvIstisnaTeslim, KdvTeslimBedeli) = (null, null, null, null);
        }

        public bool KdvAyni(AylikBeyanTutari o) =>
            (KdvOnayZamani, KdvDonemTipi, KdvDevreden, KdvOdenecek, KdvDevredenKaynak, KdvOdenecekKaynak)
                == (o.KdvOnayZamani, o.KdvDonemTipi, o.KdvDevreden, o.KdvOdenecek, o.KdvDevredenKaynak, o.KdvOdenecekKaynak)
            && (KdvOncekiDevreden, KdvIndirilecek, KdvSorumluIndirim, KdvToplam) == (o.KdvOncekiDevreden, o.KdvIndirilecek, o.KdvSorumluIndirim, o.KdvToplam)
            && (KdvTecil, KdvIade, KdvIstisnaTeslim, KdvTeslimBedeli) == (o.KdvTecil, o.KdvIade, o.KdvIstisnaTeslim, o.KdvTeslimBedeli);

        /// <summary>
        /// PDF'teki iki sonuç tutarı. Elle değiştirilenin özgün hali saklanmaz, sağlamadan geri bulunur:
        /// önceki devreden + indirilecek − toplam = sonraki devreden + iade − ödenecek − tecil. PDF yoksa null.
        /// </summary>
        public (decimal Devreden, decimal Odenecek)? PdfTutarlari()
        {
            if (!PdfVar) return null;
            var net = (KdvOncekiDevreden ?? 0m) + (KdvIndirilecek ?? 0m) - (KdvToplam ?? 0m) - (KdvIade ?? 0m) + (KdvTecil ?? 0m);   // devreden − ödenecek
            if (KdvDevredenKaynak == TutarKaynagi.Pdf) return (KdvDevreden ?? 0m, (KdvDevreden ?? 0m) - net);
            if (KdvOdenecekKaynak == TutarKaynagi.Pdf) return (net + (KdvOdenecek ?? 0m), KdvOdenecek ?? 0m);
            return (Math.Max(0m, net), Math.Max(0m, -net));
        }
    }

    /// <summary>
    /// PDF'ten okunan MUHSGK. (FirmaId, Yil, Ay) tekil; 3 aylık belge çeyreğin son ayındadır. Elle girilen
    /// <see cref="AylikBeyanTutari.MuhtasarToplam"/> ayrı durur ve doluysa toplam karşılaştırmasında o kullanılır.
    /// Çalışan bilgisi (ad, TCKN, sicil, ücret) saklanmaz.
    /// </summary>
    public class MuhtasarBeyani
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>1-12.</summary>
        public int Ay { get; set; }

        /// <summary>"AYLIK" ya da "3 AYLIK".</summary>
        public string DonemTipi { get; set; } = string.Empty;

        /// <summary>Beyannamedeki yerel saat (UTC değil).</summary>
        public DateTime OnayZamani { get; set; }

        /// <summary>302 hariç.</summary>
        public decimal ToplamGayrisafi { get; set; }
        public decimal ToplamKesinti { get; set; }
        public decimal Terkin { get; set; }
        public decimal Mahsup { get; set; }
        public decimal Tecil { get; set; }
        public decimal Iade { get; set; }
        public decimal OdenecekVergi { get; set; }
        public decimal OdenecekDamga { get; set; }

        /// <summary>İkramiye dahil; belgede prim bölümü yoksa null. Yalnız bilgi.</summary>
        public decimal? PrimeEsasKazanc { get; set; }
        public decimal? Ikramiye { get; set; }
        public int? CalisanSayisi { get; set; }

        public List<MuhtasarBeyanSatiri> Satirlar { get; set; } = new();

        /// <summary>UTC.</summary>
        public DateTime GuncellenmeTarihi { get; set; } = DateTime.UtcNow;

        public decimal OdenecekToplam => OdenecekVergi + OdenecekDamga;
        public bool UcAylik => DonemTipi == MuhsgkOkuyucu.UcAylikDonem;
        public bool Incelenmeli => Terkin != 0m || Mahsup != 0m || Tecil != 0m || Iade != 0m;
        public bool PrimBolumuVar => PrimeEsasKazanc is not null;

        public static MuhtasarBeyani PdftenKur(MuhsgkBeyani b)
        {
            var m = new MuhtasarBeyani();
            m.PdfYaz(b);
            return m;
        }

        /// <summary>Bütün tutarları belgedekilerle değiştirir. Satırlar yerinde güncellenir: (beyan, kod) tekildir.</summary>
        public void PdfYaz(MuhsgkBeyani b)
        {
            (DonemTipi, OnayZamani) = (b.DonemTipi, b.OnayZamani ?? default);
            (ToplamGayrisafi, ToplamKesinti, Terkin, Mahsup) = (b.ToplamGayrisafi, b.ToplamKesinti, b.Terkin, b.Mahsup);
            (Tecil, Iade, OdenecekVergi, OdenecekDamga) = (b.Tecil, b.Iade, b.OdenecekVergi, b.OdenecekDamga);
            (PrimeEsasKazanc, Ikramiye, CalisanSayisi) = (b.PrimeEsasKazanc, b.Ikramiye, b.CalisanSayisi);

            Satirlar.RemoveAll(s => b.Satirlar.All(y => y.Kod != s.TurKodu));
            foreach (var y in b.Satirlar)
            {
                var satir = Satirlar.FirstOrDefault(s => s.TurKodu == y.Kod);
                if (satir is null) Satirlar.Add(satir = new() { TurKodu = y.Kod });
                (satir.Gayrisafi, satir.Kesinti) = (y.Gayrisafi, y.Kesinti);
            }
        }

        public bool Ayni(MuhtasarBeyani o) =>
            (OnayZamani, DonemTipi, ToplamGayrisafi, ToplamKesinti, Terkin, Mahsup) == (o.OnayZamani, o.DonemTipi, o.ToplamGayrisafi, o.ToplamKesinti, o.Terkin, o.Mahsup)
            && (Tecil, Iade, OdenecekVergi, OdenecekDamga) == (o.Tecil, o.Iade, o.OdenecekVergi, o.OdenecekDamga)
            && (PrimeEsasKazanc, Ikramiye, CalisanSayisi) == (o.PrimeEsasKazanc, o.Ikramiye, o.CalisanSayisi)
            && Kodlar().SequenceEqual(o.Kodlar());

        private IEnumerable<(string, decimal, decimal)> Kodlar() => Satirlar.OrderBy(s => s.TurKodu, StringComparer.Ordinal).Select(s => (s.TurKodu, s.Gayrisafi, s.Kesinti));
    }

    /// <summary>"Matrah ve Vergi Bildirimi"nin bir tür kodu.</summary>
    public class MuhtasarBeyanSatiri
    {
        public int Id { get; set; }
        public int BeyanId { get; set; }
        public string TurKodu { get; set; } = string.Empty;
        public decimal Gayrisafi { get; set; }
        public decimal Kesinti { get; set; }
    }

    /// <summary>Banka hesabının elle girilen ay sonu ekstre bakiyesi. (FirmaId, Yil, Ay, HesapKodu) tekil; silmek = girilmedi.</summary>
    public class AylikEkstreBakiyesi
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>1-12.</summary>
        public int Ay { get; set; }

        /// <summary>Muavindeki 102 alt hesabının normalize kodu.</summary>
        public string HesapKodu { get; set; } = string.Empty;

        public decimal Bakiye { get; set; }

        /// <summary>UTC.</summary>
        public DateTime GuncellenmeTarihi { get; set; } = DateTime.UtcNow;
    }
}
