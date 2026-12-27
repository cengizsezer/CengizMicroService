using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat
{
    /// <summary>Eşleştirme boşken muavindeki hesap ADLARINDAN gelen varsayılanlar — tek yer. Hariç hesaplar her listeden düşer.</summary>
    public static class VergiHesaplari
    {
        private static readonly string[] MuhtasarDisi = ["KDV", "GECICI", "KURUMLAR", "SOZLESME"];

        /// <summary>Muhtasarla ödenen hesaplar: eşleştirilenler, boşsa 360 altında adında KDV, Geçici, Kurumlar, Sözleşme geçmeyenler.</summary>
        public static IReadOnlyList<string> Muhtasar(MuavinDefteri d, BordroHesapEslemesiDto e)
            => Sec(d, e, e.MuhtasarHesaplari, MuhtasarVarsayilan);

        public static IReadOnlyList<string> MuhtasarVarsayilan(MuavinDefteri d)
            => d.AltHesaplar("360").Where(k => !SadeMetin.Gecer(d.Hesaplar[k], MuhtasarDisi)).ToList();

        /// <summary>1 No.lu KDV beyannamesinin ödenecek hesabı: eşleştirilenler, boşsa 360 altında adında KDV geçenler (sorumlu sıfatıyla olan hariç).</summary>
        public static IReadOnlyList<string> OdenecekKdv(MuavinDefteri d, BordroHesapEslemesiDto e)
            => Sec(d, e, e.OdenecekKdvHesaplari, OdenecekKdvVarsayilan);

        public static IReadOnlyList<string> OdenecekKdvVarsayilan(MuavinDefteri d)
            => d.AltHesaplar("360").Where(k => SadeMetin.Gecer(d.Hesaplar[k], "KDV")
                && !SadeMetin.Gecer(d.Hesaplar[k], "SORUMLU", "TEVKIFAT", "KDV2", "KDV 2", "2 NO")).ToList();

        public static IReadOnlyList<string> Sgk(MuavinDefteri d, BordroHesapEslemesiDto e)
            => Sec(d, e, e.SgkHesaplari, _ => []);

        /// <summary>Hesaba katılmayan, ayrıca incelenmesi gereken KDV hesapları: 192, adında KDV geçen 193 ve seçilmemiş 360'lar.</summary>
        public static IReadOnlyList<string> DigerKdv(MuavinDefteri d, IReadOnlyList<string> odenecekKdv)
            => d.AltHesaplar("192").Concat(d.AltHesaplar("193", "360").Where(k => SadeMetin.Gecer(d.Hesaplar[k], "KDV") && !odenecekKdv.Contains(k))).ToList();

        private static IReadOnlyList<string> Sec(MuavinDefteri d, BordroHesapEslemesiDto e, List<string>? kodlar, Func<MuavinDefteri, IReadOnlyList<string>> varsayilan)
        {
            var secili = HesapKodlari.Temizle(kodlar);
            var haric = HesapKodlari.Temizle(e.HaricHesaplar);
            return (secili.Count > 0 ? d.AltHesaplar([.. secili]) : varsayilan(d)).Where(k => !HesapKodlari.Kapsar(haric, k)).ToList();
        }
    }
}
