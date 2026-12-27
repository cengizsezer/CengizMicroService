using CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Models;

namespace CatalogService.Api.Features.FirmaKontrol.LucaMuavin
{
    /// <summary>Aynı tarih ve fiş numaralı satırlar.</summary>
    public sealed class MuavinFisi
    {
        public required DateTime Tarih { get; init; }
        public required string No { get; init; }
        public required IReadOnlyList<MuavinSatiri> Satirlar { get; init; }

        /// <summary>1 Ocak tarihli, açıklamasında "AÇILIŞ" geçen fiş: aylık harekete girmez, bakiyeye girer.</summary>
        public bool Acilis { get; init; }

        /// <summary>
        /// 31 Aralık'ta 6'lı ve 7'li hesapları kapatan (yansıtma dahil) ya da bilançoyu kapatan fiş.
        /// Ne harekete ne bakiyeye girer: yıl sonu bakiyesi kapanıştan önceki bakiyedir.
        /// </summary>
        public bool Kapanis { get; init; }

        /// <summary>Verilen hesaplarda fişin net borcu (borç − alacak).</summary>
        public decimal NetBorc(Func<string, bool> hesapMi) =>
            Satirlar.Where(s => hesapMi(s.HesapKodu)).Sum(s => s.Borc - s.Alacak);
    }

    /// <summary>
    /// Muavinin fişlere ayrılmış hâli ve mutabakatların ORTAK KAVRAMLARI (açılış, kapanış/yansıtma, bordro fişi,
    /// ay sonu bakiyesi) — TEK yer. Saf; DB ve ekran bilmez.
    /// </summary>
    public sealed class MuavinDefteri
    {
        /// <summary>|fark| bundan küçükse tutuyor sayılır; Bordro Mutabakatı'ndaki toleransla aynı.</summary>
        public const decimal Tolerans = BordroMutabakat.BordroMutabakatHesaplayici.Tolerans;

        public static bool Tutar(decimal fark) => Math.Abs(fark) < Tolerans;

        /// <summary>Muavin bir ayın bu gününe ulaştıysa ay tamam sayılır: beyanname vadeleri ve ay sonu fişleri bundan sonradır.</summary>
        private const int AyTamamGunu = 26;

        private readonly Dictionary<string, List<(DateTime Tarih, decimal Net)>> _bakiyeHareketleri;

        public MuavinDefteri(int yil, IEnumerable<MuavinSatiri> satirlar)
        {
            ArgumentNullException.ThrowIfNull(satirlar);
            Yil = yil;

            Fisler = satirlar
                .GroupBy(s => (s.Tarih.Date, s.FisNo))
                .Select(g => FisKur(g.Key.Date, g.Key.FisNo, g.ToList()))
                .OrderBy(f => f.Tarih).ThenBy(f => f.No, StringComparer.Ordinal)
                .ToList();

            Hesaplar = Fisler.SelectMany(f => f.Satirlar)
                .GroupBy(s => s.HesapKodu, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().HesapAdi, StringComparer.Ordinal);

            SonFisTarihi = Fisler.Count == 0 ? null : Fisler[^1].Tarih;

            _bakiyeHareketleri = Fisler.Where(f => !f.Kapanis)
                .SelectMany(f => f.Satirlar)
                .GroupBy(s => s.HesapKodu, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(s => (s.Tarih.Date, s.Borc - s.Alacak)).ToList(), StringComparer.Ordinal);
        }

        public int Yil { get; }
        public IReadOnlyList<MuavinFisi> Fisler { get; }

        /// <summary>Hareketi olan hesaplar: normalize kod → ad. Luca yalnız en alt hesapları listeler.</summary>
        public IReadOnlyDictionary<string, string> Hesaplar { get; }

        public DateTime? SonFisTarihi { get; }
        public bool AcilisVar => Fisler.Any(f => f.Acilis);

        public IReadOnlyList<string> AltHesaplar(params string[] ustler) =>
            Hesaplar.Keys.Where(k => HesapKodlari.Kapsar(ustler, k)).ToList();

        /// <summary>Ayın sonundaki bakiye (borç − alacak); açılış dahil, yıl sonu kapanış fişleri hariç. Ay 0: açılış bakiyesi (önceki yıl sonu).</summary>
        public decimal AySonuBakiyesi(int ay, Func<string, bool> hesapMi)
        {
            if (ay < 1) return Fisler.Where(f => f.Acilis).Sum(f => f.NetBorc(hesapMi));
            var son = AySonu(ay);
            return _bakiyeHareketleri.Where(h => hesapMi(h.Key)).Sum(h => h.Value.Where(x => x.Tarih <= son).Sum(x => x.Net));
        }

        public decimal AySonuBakiyesi(int ay, string hesap) => AySonuBakiyesi(ay, k => k == hesap);

        /// <summary>Ayın olağan fişleri: açılış ve yıl sonu kapanış/yansıtma fişleri hariç.</summary>
        public IEnumerable<MuavinFisi> AyFisleri(int ay) =>
            Fisler.Where(f => f.Tarih.Month == ay && !f.Acilis && !f.Kapanis);

        /// <summary>Muavinde bu aya ya da sonrasına ait fiş var.</summary>
        public bool AyVar(int ay) => ay <= 12 && SonFisTarihi is { } s && s.Month >= ay;

        /// <summary>Muavin ayın sonuna ulaşıyor; yarım aydaki eksik fiş ya da ödeme sorun sayılmaz.</summary>
        public bool AyTamam(int ay, int gun = AyTamamGunu) =>
            ay <= 12 && SonFisTarihi is { } s && (s.Month > ay || (s.Month == ay && s.Day >= gun));

        public DateTime AySonu(int ay) => new(Yil, ay, DateTime.DaysInMonth(Yil, ay));

        /// <summary>
        /// Bordro fişi: eşleştirilen 7'li gider hesaplarını borçlandıran VE aynı fişte 335 veya 361'i alacaklandıran fiş.
        /// 770'ten 740'a virman, açılış ve yıl sonu yansıtma fişleri değildir. Hariç hesaplar iki tarafta da sayılmaz.
        /// </summary>
        public static bool BordroFisiMi(MuavinFisi fis, IReadOnlyCollection<string> giderKodlari, IReadOnlyCollection<string> haricKodlar)
        {
            if (fis.Acilis || fis.Kapanis) return false;
            bool Say(string kod) => !HesapKodlari.Kapsar(haricKodlar, kod);
            return fis.Satirlar.Any(s => s.Borc > 0m && Say(s.HesapKodu) && HesapKodlari.Kapsar(giderKodlari, s.HesapKodu))
                && fis.Satirlar.Any(s => s.Alacak > 0m && Say(s.HesapKodu) && Ana(s) is "335" or "361");

            static string Ana(MuavinSatiri s) => s.HesapKodu.Split(' ')[0];
        }

        private static MuavinFisi FisKur(DateTime tarih, string no, List<MuavinSatiri> satirlar) => new()
        {
            Tarih = tarih,
            No = no,
            Satirlar = satirlar,
            Acilis = tarih is { Month: 1, Day: 1 } && satirlar.Any(s => SadeMetin.Gecer(s.Aciklama, "ACILIS")),
            Kapanis = tarih is { Month: 12, Day: 31 } && KapanisMi(satirlar),
        };

        private static bool KapanisMi(List<MuavinSatiri> satirlar)
        {
            // Bilanço kapanışı: öz kaynak dahil bütün hesaplar. "KDV kapanış" gibi fişler 5'li hesap taşımaz.
            if (satirlar.Any(s => s.HesapKodu.StartsWith('5')) && satirlar.Any(s => SadeMetin.Gecer(s.Aciklama, "KAPANIS")))
                return true;

            // 6'lı ve 7'li kapanışı: 69x ya da 7x1 yansıtma hesabı, ya da yalnız gelir/gider/maliyet hesapları.
            var kodlar = satirlar.Select(s => s.HesapKodu).ToList();
            if (satirlar.Any(s => s.Alacak > 0m && (s.HesapKodu.StartsWith("335", StringComparison.Ordinal) || s.HesapKodu.StartsWith("361", StringComparison.Ordinal))))
                return false;
            if (kodlar.Any(k => k.StartsWith("69", StringComparison.Ordinal) || (k.Length >= 3 && k[0] == '7' && k[2] == '1')))
                return true;
            return kodlar.Any(k => k[0] == '6') && kodlar.Any(k => k[0] == '7')
                && kodlar.All(k => k[0] is '6' or '7' || k.StartsWith("15", StringComparison.Ordinal) || k.StartsWith("59", StringComparison.Ordinal));
        }
    }
}
