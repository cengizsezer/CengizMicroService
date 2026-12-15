using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>
    /// Bordro Mutabakatı ekranının icmal türetmeleri — istemcide TEK yer. Yalnız gösterim
    /// içindir (aylık tablo, özet kartları). Mutabakatın kendisi (beklenen/fark/tutuyor)
    /// sunucuda BordroMutabakatHesaplayici'de hesaplanır; burada yeniden hesaplanmaz.
    /// Formüller o sınıftakilerle aynıdır.
    /// </summary>
    public static class BordroIcmalSunumu
    {
        /// <summary>360 tahakkuku = GV + DV.</summary>
        public static decimal Tahakkuk360(BordroIcmalAyDto a) => a.OdenecekGv + a.OdenecekDv;

        /// <summary>361 tahakkuku = SGK işçi + işsizlik işçi + SGK işveren − teşvik + işsizlik işveren.</summary>
        public static decimal Tahakkuk361(BordroIcmalAyDto a) =>
            a.SgkIsci + a.IssizlikIsci + a.SgkIsveren - a.TesvikIndirimi + a.IssizlikIsveren;

        /// <summary>
        /// İşveren maliyeti = brüt + SGK işveren + işsizlik işveren − teşvik (yalnız teşvik
        /// giderden düşülüyorsa; 602'ye gelir yazılıyorsa gider teşviksizdir).
        /// </summary>
        public static decimal Maliyet(BordroIcmalAyDto a, TesvikKayitSekli sekil) =>
            a.Brut + a.SgkIsveren + a.IssizlikIsveren
            - (sekil == TesvikKayitSekli.GiderdenDusulur ? a.TesvikIndirimi : 0m);

        /// <summary>Ocak..ay arası aylar (ay null ise hepsi).</summary>
        public static IEnumerable<BordroIcmalAyDto> AyaKadar(IEnumerable<BordroIcmalAyDto> aylar, int? ay) =>
            ay is { } a ? aylar.Where(x => x.Ay <= a) : aylar;

        public static readonly string[] AyAdlari =
        [
            "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran",
            "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"
        ];

        public static string AyAdi(int ay) => ay is >= 1 and <= 12 ? AyAdlari[ay - 1] : ay.ToString();

        /// <summary>Ekrandaki "Hesap" sütunu.</summary>
        public static string GrupEtiketi(MutabakatHesapGrubu g) => g switch
        {
            MutabakatHesapGrubu.PersonelGideri => "7xx Personel gideri",
            MutabakatHesapGrubu.TesvikGeliri602 => "602 Teşvik geliri",
            MutabakatHesapGrubu.PersoneleBorclar335 => "335 Personele borçlar",
            MutabakatHesapGrubu.OdenecekVergiler360 => "360 Ödenecek vergiler",
            MutabakatHesapGrubu.OdenecekSgk361 => "361 Ödenecek SGK",
            _ => g.ToString()
        };

        /// <summary>Grubun eşlenmiş kodları (360 = GV + DV).</summary>
        public static IReadOnlyList<string> GrupKodlari(BordroHesapEslemesiDto e, MutabakatHesapGrubu g) => g switch
        {
            MutabakatHesapGrubu.PersonelGideri => e.GiderHesaplari,
            MutabakatHesapGrubu.TesvikGeliri602 => e.TesvikGelirHesaplari,
            MutabakatHesapGrubu.PersoneleBorclar335 => e.NetHesaplari,
            MutabakatHesapGrubu.OdenecekVergiler360 => e.GvHesaplari.Concat(e.DvHesaplari).Distinct().ToList(),
            MutabakatHesapGrubu.OdenecekSgk361 => e.SgkHesaplari,
            _ => Array.Empty<string>()
        };
    }
}
