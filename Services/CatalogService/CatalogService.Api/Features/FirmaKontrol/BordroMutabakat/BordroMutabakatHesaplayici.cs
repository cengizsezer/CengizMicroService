using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    /// <summary>
    /// Bordro icmali ile mizanın karşılaştırılması — TEK hesap yeri. Saf; DB, UI, parser bilmez.
    ///
    /// - 7'li gider: Ocak..karşılaştırma ayı kümülatif maliyet.
    /// - 602 (yalnız teşvik gelir yazılıyorsa): Ocak..karşılaştırma ayı kümülatif teşvik.
    /// - 335 / 360 / 361: karşılaştırma ayının tahakkuku.
    ///
    /// Ocak..karşılaştırma ayı arasında eksik ay varsa yalnız kümülatif satırlar (7'li gider, 602)
    /// hesaplanmaz (<see cref="MutabakatSatiri.EksikAyVar"/>); 335 / 360 / 361 yine hesaplanır.
    ///
    /// İşaret mantığı yalnız buradadır: mizan bakiyesi borç − alacak gelir; alacak karakterli
    /// hesaplarda (335, 360, 361, 602) işaret çevrilerek beklenenle karşılaştırılır.
    /// </summary>
    public static class BordroMutabakatHesaplayici
    {
        /// <summary>|fark| bundan küçükse tutuyor sayılır.</summary>
        public const decimal Tolerans = 1.00m;

        private static readonly string[] AyAdlari =
        {
            "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran",
            "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"
        };

        /// <summary>Ekranın varsayılan karşılaştırma ayı: icmaldeki son ay. İcmal boşsa null.</summary>
        public static int? VarsayilanKarsilastirmaAyi(IEnumerable<BordroIcmalAySatiri> aylar)
        {
            ArgumentNullException.ThrowIfNull(aylar);
            var gecerli = aylar.Where(a => a.Ay is >= 1 and <= 12).Select(a => a.Ay).ToList();
            return gecerli.Count == 0 ? null : gecerli.Max();
        }

        // ── Bir ayın bordrodan beklenen tutarları; fişle karşılaştırma da (BordroFisMutabakati) bunları kullanır ──

        /// <summary>Brüt + işveren SGK (teşvik öncesi) + işveren işsizlik − (giderden düşülüyorsa) teşvik.</summary>
        public static decimal Gider(BordroIcmalAySatiri a, TesvikKayitSekli sekil) =>
            a.Brut + a.SgkIsveren + a.IssizlikIsveren - (sekil == TesvikKayitSekli.Gelir602 ? 0m : a.TesvikIndirimi);

        /// <summary>602'ye yazılması beklenen teşvik; giderden düşülüyorsa 0.</summary>
        public static decimal Tesvik602(BordroIcmalAySatiri a, TesvikKayitSekli sekil) =>
            sekil == TesvikKayitSekli.Gelir602 ? a.TesvikIndirimi : 0m;

        public static decimal Vergi360(BordroIcmalAySatiri a) => a.OdenecekGv + a.OdenecekDv;

        public static decimal Sgk361(BordroIcmalAySatiri a) =>
            a.SgkIsci + a.IssizlikIsci + a.SgkIsveren - a.TesvikIndirimi + a.IssizlikIsveren;

        /// <summary>Bordrodaki özel kesinti (sigorta, icra, avans …): brütten yasal kesintiler ve net düşülünce kalan.</summary>
        public static decimal OzelKesinti(BordroIcmalAySatiri a) =>
            a.Brut - a.SgkIsci - a.IssizlikIsci - a.OdenecekGv - a.OdenecekDv - a.Net;

        /// <param name="mizanBakiyesi">
        /// Kodla mizan bakiyesi (borç − alacak); bulunamazsa null. Genelde
        /// <see cref="MizanBakiyeOkuyucu.Olustur"/> sonucu.
        /// </param>
        public static BordroMutabakatSonucu Hesapla(
            IReadOnlyCollection<BordroIcmalAySatiri> aylar,
            BordroHesapEslemesi esleme,
            int karsilastirmaAyi,
            TesvikKayitSekli tesvikKayitSekli,
            bool maasAyIcindeOdendi,
            Func<string, decimal?> mizanBakiyesi)
        {
            ArgumentNullException.ThrowIfNull(aylar);
            ArgumentNullException.ThrowIfNull(esleme);
            ArgumentNullException.ThrowIfNull(mizanBakiyesi);

            var hatalar = new List<string>();
            var uyarilar = new List<string>();
            var gelir602 = tesvikKayitSekli == TesvikKayitSekli.Gelir602;

            IcmaliDogrula(aylar, karsilastirmaAyi, gelir602, hatalar, uyarilar);
            if (hatalar.Count > 0)
                return new BordroMutabakatSonucu(karsilastirmaAyi, [], hatalar, uyarilar);

            var ay = AyAdlari[karsilastirmaAyi - 1];
            var donem = karsilastirmaAyi == 1 ? "Ocak" : $"Ocak–{ay}";
            var kumulatif = aylar.Where(a => a.Ay <= karsilastirmaAyi).ToList();
            var secilen = aylar.Single(a => a.Ay == karsilastirmaAyi);
            var eksikAylar = EksikAylar(aylar, karsilastirmaAyi);

            var satirlar = new List<MutabakatSatiri>();

            // 7'li gider: brüt + işveren SGK (teşvik öncesi) + işveren işsizlik − (giderden düşülüyorsa) teşvik.
            var gider = kumulatif.Sum(a => Gider(a, tesvikKayitSekli));
            satirlar.Add(KumulatifSatir(
                MutabakatHesapGrubu.PersonelGideri,
                gelir602
                    ? $"7'li personel giderleri — {donem} kümülatif (brüt + işveren SGK + işveren işsizlik; teşvik 602'de)"
                    : $"7'li personel giderleri — {donem} kümülatif (brüt + işveren SGK + işveren işsizlik − teşvik)",
                gider, esleme.GiderHesaplari, alacakKarakterli: false));

            if (gelir602)
            {
                satirlar.Add(KumulatifSatir(
                    MutabakatHesapGrubu.TesvikGeliri602,
                    $"Teşvik geliri (602) — {donem} kümülatif teşvik indirimi",
                    kumulatif.Sum(a => a.TesvikIndirimi),
                    esleme.TesvikGelirHesaplari, alacakKarakterli: true));
            }

            satirlar.Add(Satir(
                MutabakatHesapGrubu.PersoneleBorclar335,
                maasAyIcindeOdendi
                    ? $"Personele borçlar (335) — {ay} maaşı ay içinde ödendi, bakiye beklenmez"
                    : $"Personele borçlar (335) — {ay} net ücret",
                maasAyIcindeOdendi ? 0m : secilen.Net,
                esleme.NetHesaplari, alacakKarakterli: true, mizanBakiyesi, uyarilar));

            satirlar.Add(Satir(
                MutabakatHesapGrubu.OdenecekVergiler360,
                $"Ödenecek vergiler (360) — {ay} gelir vergisi + damga vergisi",
                Vergi360(secilen),
                esleme.GvHesaplari.Concat(esleme.DvHesaplari).ToList(),
                alacakKarakterli: true, mizanBakiyesi, uyarilar));

            satirlar.Add(Satir(
                MutabakatHesapGrubu.OdenecekSgk361,
                $"Ödenecek SGK primleri (361) — {ay} işçi + işveren SGK ve işsizlik − teşvik",
                Sgk361(secilen),
                esleme.SgkHesaplari, alacakKarakterli: true, mizanBakiyesi, uyarilar));

            return new BordroMutabakatSonucu(karsilastirmaAyi, satirlar, hatalar, uyarilar);

            // Eksik ay varken beklenen tutar yarım toplam olur: satır yalnız mizan bakiyesini taşır.
            MutabakatSatiri KumulatifSatir(
                MutabakatHesapGrubu grup, string aciklama, decimal beklenen, IReadOnlyList<string> kodlar, bool alacakKarakterli)
            {
                if (eksikAylar.Count == 0)
                    return Satir(grup, aciklama, beklenen, kodlar, alacakKarakterli, mizanBakiyesi, uyarilar);

                var metin = $"{aciklama.Split(" — ")[0]} — {donem} toplamı hesaplanmadı, eksik ay: {AyListesi(eksikAylar)}";
                return Satir(grup, metin, 0m, kodlar, alacakKarakterli, mizanBakiyesi, uyarilar)
                    with { Fark = null, Tutuyor = false, EksikAyVar = true };
            }
        }

        /// <summary>Ocak'tan karşılaştırma ayının bir öncesine kadar icmalde kaydı olmayan aylar ("bordro yok" işareti kayıttır).</summary>
        private static List<int> EksikAylar(IReadOnlyCollection<BordroIcmalAySatiri> aylar, int karsilastirmaAyi) =>
            Enumerable.Range(1, karsilastirmaAyi - 1).Where(m => aylar.All(a => a.Ay != m)).ToList();

        private static void IcmaliDogrula(
            IReadOnlyCollection<BordroIcmalAySatiri> aylar,
            int karsilastirmaAyi,
            bool gelir602,
            List<string> hatalar,
            List<string> uyarilar)
        {
            if (aylar.Count == 0)
            {
                hatalar.Add("İcmalde hiç ay yok.");
                return;
            }

            var gecersiz = aylar.Where(a => a.Ay is < 1 or > 12).Select(a => a.Ay).Distinct().OrderBy(x => x).ToList();
            if (gecersiz.Count > 0)
                hatalar.Add($"İcmalde geçersiz ay numarası: {string.Join(", ", gecersiz)} (1-12 olmalı).");

            var tekrar = aylar.GroupBy(a => a.Ay).Where(g => g.Count() > 1 && g.Key is >= 1 and <= 12)
                .Select(g => AyAdlari[g.Key - 1]).ToList();
            if (tekrar.Count > 0)
                hatalar.Add($"İcmalde aynı ay birden fazla kez var: {string.Join(", ", tekrar)}.");

            if (karsilastirmaAyi is < 1 or > 12)
            {
                hatalar.Add($"Karşılaştırma ayı geçersiz: {karsilastirmaAyi} (1-12 olmalı).");
                return;
            }

            var mevcut = aylar.Select(a => a.Ay).ToHashSet();
            var ayAdi = AyAdlari[karsilastirmaAyi - 1];

            if (!mevcut.Contains(karsilastirmaAyi))
                hatalar.Add($"Karşılaştırma ayı ({ayAdi}) icmalde yok.");

            // Karşılaştırma ayına kadar eksik ay yalnız kümülatif satırları durdurur: uyarı.
            var eksikOnce = EksikAylar(aylar, karsilastirmaAyi);
            if (eksikOnce.Count > 0)
                uyarilar.Add(
                    $"İcmalde eksik ay var: {AyListesi(eksikOnce)}. 7'li gider{(gelir602 ? " ve 602 teşvik" : "")} karşılaştırması için " +
                    "bu ayları yükleyin ya da \"bordro yok\" işaretleyin; 335, 360 ve 361 bundan etkilenmez.");

            // Karşılaştırma ayından sonraki boşluklar sonucu etkilemez: yalnız uyarı.
            var sonAy = mevcut.Where(m => m is >= 1 and <= 12).DefaultIfEmpty(0).Max();
            var eksikSonra = Enumerable.Range(karsilastirmaAyi + 1, Math.Max(0, sonAy - karsilastirmaAyi))
                .Where(m => !mevcut.Contains(m)).ToList();
            if (eksikSonra.Count > 0)
                uyarilar.Add(
                    $"İcmalde eksik ay var: {AyListesi(eksikSonra)}. {ayAdi} karşılaştırmasını etkilemez.");
        }

        private static MutabakatSatiri Satir(
            MutabakatHesapGrubu grup,
            string aciklama,
            decimal beklenen,
            IReadOnlyList<string> kodlar,
            bool alacakKarakterli,
            Func<string, decimal?> mizanBakiyesi,
            List<string> uyarilar)
        {
            beklenen = Round2(beklenen);
            var grupAdi = aciklama.Split(" — ")[0];

            var normalKodlar = kodlar
                .Select(MizanBakiyeOkuyucu.Normalize)
                .Where(k => k.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (normalKodlar.Count == 0)
            {
                uyarilar.Add($"{grupAdi}: hesap eşlemesi tanımlı değil.");
                return new MutabakatSatiri(grup, aciklama, beklenen, null, null, false);
            }

            // Üst hesabın bakiyesi alt hesabını zaten içerir. Üstü mizanda bulunan alt hesap toplanmaz;
            // üstü mizanda yoksa alt hesap sayılır.
            var bakiyeler = normalKodlar.ToDictionary(k => k, mizanBakiyesi, StringComparer.Ordinal);
            var ustundeSayilan = normalKodlar
                .Where(alt => normalKodlar.Any(ust => bakiyeler[ust] is not null && alt.StartsWith(ust + " ", StringComparison.Ordinal)))
                .ToList();
            if (ustundeSayilan.Count > 0)
                uyarilar.Add(
                    $"{grupAdi}: ana hesap ve alt hesabı birlikte eşli; {string.Join(", ", ustundeSayilan)} ana hesabın içinde olduğu için ayrıca toplanmadı.");

            decimal? toplam = null;
            var bulunamayan = new List<string>();
            foreach (var kod in normalKodlar.Except(ustundeSayilan))
            {
                if (bakiyeler[kod] is { } b) toplam = (toplam ?? 0m) + b;
                else bulunamayan.Add(kod);
            }

            if (bulunamayan.Count > 0)
            {
                uyarilar.Add(toplam is null
                    ? $"{grupAdi}: hesap mizanda yok ({string.Join(", ", bulunamayan)})."
                    : $"{grupAdi}: bazı hesaplar mizanda yok ({string.Join(", ", bulunamayan)}); toplam bulunanlardan alındı.");
            }

            if (toplam is null)
                return new MutabakatSatiri(grup, aciklama, beklenen, null, null, false);

            var mizan = Round2(alacakKarakterli ? -toplam.Value : toplam.Value);
            var fark = Round2(mizan - beklenen);
            return new MutabakatSatiri(grup, aciklama, beklenen, mizan, fark, Math.Abs(fark) < Tolerans);
        }

        private static string AyListesi(IEnumerable<int> aylar) =>
            string.Join(", ", aylar.Select(m => AyAdlari[m - 1]));

        private static decimal Round2(decimal x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
    }
}
