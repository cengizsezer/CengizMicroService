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

            IcmaliDogrula(aylar, karsilastirmaAyi, hatalar, uyarilar);
            if (hatalar.Count > 0)
                return new BordroMutabakatSonucu(karsilastirmaAyi, [], hatalar, uyarilar);

            var ay = AyAdlari[karsilastirmaAyi - 1];
            var donem = karsilastirmaAyi == 1 ? "Ocak" : $"Ocak–{ay}";
            var kumulatif = aylar.Where(a => a.Ay <= karsilastirmaAyi).ToList();
            var secilen = aylar.Single(a => a.Ay == karsilastirmaAyi);
            var gelir602 = tesvikKayitSekli == TesvikKayitSekli.Gelir602;

            var satirlar = new List<MutabakatSatiri>();

            // 7'li gider: brüt + işveren SGK (teşvik öncesi) + işveren işsizlik − (giderden düşülüyorsa) teşvik.
            var gider = kumulatif.Sum(a =>
                a.Brut + a.SgkIsveren + a.IssizlikIsveren - (gelir602 ? 0m : a.TesvikIndirimi));
            satirlar.Add(Satir(
                MutabakatHesapGrubu.PersonelGideri,
                gelir602
                    ? $"7'li personel giderleri — {donem} kümülatif (brüt + işveren SGK + işveren işsizlik; teşvik 602'de)"
                    : $"7'li personel giderleri — {donem} kümülatif (brüt + işveren SGK + işveren işsizlik − teşvik)",
                gider, esleme.GiderHesaplari, alacakKarakterli: false, mizanBakiyesi, uyarilar));

            if (gelir602)
            {
                satirlar.Add(Satir(
                    MutabakatHesapGrubu.TesvikGeliri602,
                    $"Teşvik geliri (602) — {donem} kümülatif teşvik indirimi",
                    kumulatif.Sum(a => a.TesvikIndirimi),
                    esleme.TesvikGelirHesaplari, alacakKarakterli: true, mizanBakiyesi, uyarilar));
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
                secilen.OdenecekGv + secilen.OdenecekDv,
                esleme.GvHesaplari.Concat(esleme.DvHesaplari).ToList(),
                alacakKarakterli: true, mizanBakiyesi, uyarilar));

            satirlar.Add(Satir(
                MutabakatHesapGrubu.OdenecekSgk361,
                $"Ödenecek SGK primleri (361) — {ay} işçi + işveren SGK ve işsizlik − teşvik",
                secilen.SgkIsci + secilen.IssizlikIsci + secilen.SgkIsveren - secilen.TesvikIndirimi + secilen.IssizlikIsveren,
                esleme.SgkHesaplari, alacakKarakterli: true, mizanBakiyesi, uyarilar));

            return new BordroMutabakatSonucu(karsilastirmaAyi, satirlar, hatalar, uyarilar);
        }

        private static void IcmaliDogrula(
            IReadOnlyCollection<BordroIcmalAySatiri> aylar,
            int karsilastirmaAyi,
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

            // Karşılaştırma ayına kadar eksik ay kümülatif gideri eksik gösterir: hata.
            var eksikOnce = Enumerable.Range(1, karsilastirmaAyi - 1).Where(m => !mevcut.Contains(m)).ToList();
            if (eksikOnce.Count > 0)
                hatalar.Add(
                    $"İcmalde eksik ay var: {AyListesi(eksikOnce)}. Ocak–{ayAdi} kümülatif gider hesaplanamaz; eksik ayları yükleyin.");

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

            decimal? toplam = null;
            var bulunamayan = new List<string>();
            foreach (var kod in normalKodlar)
            {
                var b = mizanBakiyesi(kod);
                if (b is null) bulunamayan.Add(kod);
                else toplam = (toplam ?? 0m) + b.Value;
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
