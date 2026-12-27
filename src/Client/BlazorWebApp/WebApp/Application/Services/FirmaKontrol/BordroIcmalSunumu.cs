using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>Genel durum rozetinin rengi: yeşil / sarı / kırmızı.</summary>
    public enum MutabakatDurumu { Iyi, Uyari, Fark }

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

        /// <summary>Ocak'tan seçilen aya kadar kaydı olmayan aylar; "bordro yok" işaretli ay eksik değildir.</summary>
        public static IReadOnlyList<int> EksikAylar(IEnumerable<BordroIcmalAyDto> aylar, int ay)
        {
            var kayitli = aylar.Select(a => a.Ay).ToHashSet();
            return Enumerable.Range(1, ay).Where(m => !kayitli.Contains(m)).ToList();
        }

        /// <summary>Özet kartlarının dönemi: "Ocak–Kasım kümülatif", "Yalnız Kasım", "3 ay yüklü, 2 ay bordro yok, 6 ay eksik".</summary>
        public static string DonemMetni(IReadOnlyCollection<BordroIcmalAyDto> aylar, int ay)
        {
            var eksik = EksikAylar(aylar, ay).Count;
            if (eksik == 0) return ay == 1 ? "Ocak" : $"Ocak–{AyAdi(ay)} kümülatif";

            var donem = AyaKadar(aylar, ay).ToList();
            var yuklu = donem.Where(a => !a.BordroYok).ToList();
            var bordroYok = donem.Count - yuklu.Count;
            if (yuklu.Count == 1 && bordroYok == 0) return $"Yalnız {AyAdi(yuklu[0].Ay)}";
            return $"{yuklu.Count} ay yüklü, {(bordroYok > 0 ? $"{bordroYok} ay bordro yok, " : "")}{eksik} ay eksik";
        }

        /// <summary>
        /// Karşılaştırmanın genel durumu. İyi yalnız her satır hesaplanıp tutuyorsa; mizanda olmayan ama
        /// bakiye de beklenmeyen satır sorun sayılmaz.
        /// </summary>
        public static (string Metin, MutabakatDurumu Durum) GenelDurum(IReadOnlyCollection<MutabakatSatiriDto> satirlar)
        {
            var bekleyen = satirlar.Count(s => s.EksikAyVar);
            var hesaplanan = satirlar.Where(s => !s.EksikAyVar).ToList();
            var yok = hesaplanan.Count(s => s.MizanBakiyesi is null && s.Beklenen != 0m);
            var farkli = hesaplanan.Count(s => s.MizanBakiyesi is not null && !s.Tutuyor);
            var tutan = hesaplanan.Count - yok - farkli;

            if (bekleyen + yok + farkli == 0) return ("Tüm hesaplar tutuyor", MutabakatDurumu.Iyi);

            var parcalar = new List<string>();
            if (farkli > 0) parcalar.Add($"{farkli} hesapta fark");
            else if (yok == 0 && tutan > 0) parcalar.Add($"Hesaplanan {tutan} hesap tutuyor");
            if (yok > 0) parcalar.Add($"{yok} hesap mizanda yok, eşleştirmeyi kontrol edin");
            if (bekleyen > 0) parcalar.Add($"{bekleyen} hesap eksik ay bekliyor");
            return (string.Join(" · ", parcalar), farkli > 0 ? MutabakatDurumu.Fark : MutabakatDurumu.Uyari);
        }

        /// <summary>"Ay ay" görünümünün başlığı: "11 ay tutuyor, Nisan'da fark var" yerine ek gerektirmeyen "11 ay tutuyor · fark: Nisan".</summary>
        public static string AyAyBaslik(IReadOnlyCollection<BordroAyDto> aylar)
        {
            var parcalar = new List<string>();
            var tutan = aylar.Count(a => a.Durum == BordroAyDurumu.Tutuyor);
            if (tutan > 0) parcalar.Add($"{tutan} ay tutuyor");
            Ekle("fark", BordroAyDurumu.Fark);
            Ekle("fiş yok", BordroAyDurumu.FisYok);
            Ekle("bordro yok", BordroAyDurumu.BordroYok);
            if (parcalar.Count == 0) return "Karşılaştırılacak ay yok";
            var metin = string.Join(" · ", parcalar);
            return char.ToUpper(metin[0], System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) + metin[1..];

            void Ekle(string ad, BordroAyDurumu durum)
            {
                var l = aylar.Where(a => a.Durum == durum).Select(a => AyAdi(a.Ay)).ToList();
                if (l.Count > 0) parcalar.Add($"{ad}: {string.Join(", ", l)}");
            }
        }

        /// <summary>"Ay ay" açılınca seçili ay: ilk sorunlu ay, yoksa kaydı olan son ay.</summary>
        public static int? VarsayilanFisAyi(IReadOnlyCollection<BordroAyDto> aylar) =>
            aylar.FirstOrDefault(a => a.Durum is BordroAyDurumu.Fark or BordroAyDurumu.FisYok)?.Ay
            ?? aylar.LastOrDefault(a => a.Durum != BordroAyDurumu.KayitYok)?.Ay;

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
