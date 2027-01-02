namespace CatalogService.Api.Features.Payroll.Parametreler
{
    public enum BordroParametreBirimi
    {
        /// <summary>TL.</summary>
        Tutar = 0,
        /// <summary>Yüzde; %14 için 14 yazılır.</summary>
        Oran = 1,
        /// <summary>Prim puanı; 2 puan için 2.</summary>
        Puan = 2,
        /// <summary>Asgari ücretin katı.</summary>
        Kat = 3,
        /// <summary>1 var, 0 yok.</summary>
        VarYok = 4,
        /// <summary>1-12.</summary>
        Ay = 5
    }

    /// <param name="Yillik">Gelir vergisi dilimleri ve kâr dağıtımı: yıl içinde değişmez.</param>
    /// <param name="SonYil">Kuralın yürürlükte olduğu son yıl. Sonrası için değer yeni dayanakla tek tek girilir.</param>
    /// <param name="Bitis">Süreyi bitiren hüküm.</param>
    public sealed record BordroParametreAlani(
        string Anahtar, string Grup, string Ad, BordroParametreBirimi Birim, bool Yillik = false, string? Not = null,
        int? SonYil = null, string? Bitis = null)
    {
        public bool SuresiBitti(int yil) => SonYil is { } son && yil > son;
    }

    /// <summary>
    /// Bordro, huzur hakkı ve kâr dağıtımı hesabına giren mevzuat değerlerinin TEK alan listesi (85).
    /// Değerler <see cref="BordroParametreSeti"/>'nde bu anahtarlarla durur; parametre ekranı da bu listeyi sunucudan
    /// alır. Teşvikin hangi tabana uygulandığı, hangi primi karşıladığı, emekliye uygulanıp uygulanmadığı gibi
    /// kurallar değer değildir; <c>PayrollTesvikKurallari</c>'nda, kodda kalır.
    /// </summary>
    public static class BordroParametreAlanlari
    {
        private const BordroParametreBirimi TL = BordroParametreBirimi.Tutar;
        private const BordroParametreBirimi Yuzde = BordroParametreBirimi.Oran;
        private const BordroParametreBirimi Puan = BordroParametreBirimi.Puan;
        private const BordroParametreBirimi Kat = BordroParametreBirimi.Kat;
        private const BordroParametreBirimi VarYok = BordroParametreBirimi.VarYok;
        private const BordroParametreBirimi Ay = BordroParametreBirimi.Ay;

        private const string Asgari = "Asgari ücret ve SGK tavanı";
        private const string Calisan = "Çalışan kesintileri";
        private const string Dilim = "Gelir vergisi dilimleri (ücret)";
        private const string Isveren = "İşveren payları";
        private const string Engel = "Engellilik indirimi (aylık)";
        private const string YolYemek = "Yol ve yemek, günlük istisna";
        private const string Tesvik = "SGK teşvikleri, işveren";
        private const string GvTesvik = "Gelir vergisi teşvikleri (4691 / 5746)";
        private const string Kar = "Kâr dağıtımı karşılaştırması";

        // 4447 s. Kanun geçici 36 (RG 31.07.2026). 06111 burada YOK: 4447 geçici 10'un süresini 7599 m.3
        // (RG 10.12.2026) 31/12/2028'e uzattı.
        private const string TurizmBitis = "7590 s. Kanun m.11, yalnız Mayıs–Aralık 2026";

        public static readonly IReadOnlyList<BordroParametreAlani> Tumu = new BordroParametreAlani[]
        {
            new("au", Asgari, "Asgari ücret (brüt, aylık)", TL),
            new("kat", Asgari, "SGK tavan katsayısı", Kat),

            new("sgkI", Calisan, "SGK işçi payı", Yuzde),
            new("ispI", Calisan, "İşsizlik işçi payı", Yuzde),
            new("sgdpI", Calisan, "Emekli (SGDP) işçi payı", Yuzde),
            new("sgdpIsp", Calisan, "Emekli işsizlik işçi payı", Yuzde),
            new("bes", Calisan, "Zorunlu BES", Yuzde),
            new("dv", Calisan, "Damga vergisi", Yuzde),

            new("d1", Dilim, "1. dilim üst sınırı", TL, true),
            new("o1", Dilim, "1. dilim oranı", Yuzde, true),
            new("d2", Dilim, "2. dilim üst sınırı", TL, true),
            new("o2", Dilim, "2. dilim oranı", Yuzde, true),
            new("d3", Dilim, "3. dilim üst sınırı", TL, true),
            new("o3", Dilim, "3. dilim oranı", Yuzde, true),
            new("d4", Dilim, "4. dilim üst sınırı", TL, true),
            new("o4", Dilim, "4. dilim oranı", Yuzde, true),
            new("o5", Dilim, "4. dilimin üzeri, oran", Yuzde, true),

            new("myo", Isveren, "MYÖ işveren", Yuzde),
            new("gss", Isveren, "GSS işveren", Yuzde),
            new("kvsk", Isveren, "Kısa vadeli sigorta kolları", Yuzde),
            new("ispV", Isveren, "İşsizlik işveren", Yuzde),
            new("sgdpV", Isveren, "Emekli (SGDP) işveren", Yuzde),

            new("e1", Engel, "1. derece", TL),
            new("e2", Engel, "2. derece", TL),
            new("e3", Engel, "3. derece", TL),

            new("ykg", YolYemek, "Yemek kartı, vergi (KDV dahil)", TL),
            new("yks", YolYemek, "Yemek kartı, SGK", TL),
            new("yng", YolYemek, "Nakit yemek, vergi", TL),
            new("yns", YolYemek, "Nakit yemek, SGK", TL),
            new("lkg", YolYemek, "Yol kartı, vergi", TL),
            new("lks", YolYemek, "Yol kartı, SGK", TL),
            new("lng", YolYemek, "Nakit yol, vergi", TL),
            new("lns", YolYemek, "Nakit yol, SGK", TL),

            new("a05510", Tesvik, "05510 genel indirim", VarYok),
            new("tes", Tesvik, "05510 imalat dışı", Puan),
            new("tesI", Tesvik, "05510 imalat", Puan),
            new("a04691", Tesvik, "04691 Teknopark", VarYok),
            new("s04691", Tesvik, "04691 karşılanan işveren primi", Yuzde),
            new("a05746", Tesvik, "05746 Ar-Ge / Tasarım", VarYok),
            new("s05746", Tesvik, "05746 karşılanan işveren primi", Yuzde),
            new("aTEKMER", Tesvik, "TEKMER", VarYok),
            new("sTEKMER", Tesvik, "TEKMER karşılanan işveren primi", Yuzde),
            new("a14857", Tesvik, "14857 Engelli istihdam", VarYok),
            new("s14857", Tesvik, "14857 karşılanan işveren primi", Yuzde),
            new("a06111", Tesvik, "06111 Genç / Kadın", VarYok),
            new("s06111", Tesvik, "06111 karşılanan işveren primi", Yuzde),
            new("a15921", Tesvik, "15921 İşsizlik ödeneği alan", VarYok),
            new("s15921", Tesvik, "15921 karşılanan işveren primi", Yuzde),
            new("kv1", Tesvik, "15921 kapsamındaki KVSK", Puan),
            new("aYATIRIM", Tesvik, "16322 / 26322 Yatırım teşviki", VarYok),
            new("s16322", Tesvik, "1–5. bölge, karşılanan işveren primi", Yuzde),
            new("s26322", Tesvik, "6. bölge, karşılanan işveren primi", Yuzde),
            new("a03294", Tesvik, "03294 Sosyal yardım alan", VarYok),
            new("s03294", Tesvik, "03294 karşılanan işveren primi", Yuzde),
            new("a02828", Tesvik, "02828 Sosyal hizmet", VarYok),
            new("s02828", Tesvik, "02828 karşılanan işveren primi", Yuzde),
            new("a05225", Tesvik, "05225 Kültür", VarYok),
            new("k50", Tesvik, "05225 yatırım dönemi", Yuzde),
            new("k25", Tesvik, "05225 işletme dönemi", Yuzde),
            new("aTURIZM", Tesvik, "Turizm ücret desteği", VarYok, SonYil: 2026, Bitis: TurizmBitis),
            new("tur", Tesvik, "Turizm günlük destek", TL, SonYil: 2026, Bitis: TurizmBitis),
            new("turB", Tesvik, "Turizm desteği ilk ay", Ay, SonYil: 2026, Bitis: TurizmBitis),
            new("turS", Tesvik, "Turizm desteği son ay", Ay, SonYil: 2026, Bitis: TurizmBitis),
            new("aISG", Tesvik, "İSG desteği", VarYok),
            new("aMANUEL", Tesvik, "Özel / manuel teşvik", VarYok),

            new("g4691", GvTesvik, "4691 vergi teşviki", Yuzde),
            new("gDok", GvTesvik, "5746 doktora", Yuzde),
            new("gYl", GvTesvik, "5746 yüksek lisans", Yuzde),
            new("gDig", GvTesvik, "5746 diğer", Yuzde),
            new("kat40", GvTesvik, "Ücret sınırı (asgari ücretin katı)", Kat),

            new("gec", Kar, "Geçici vergi oranı", Yuzde, true),
            new("ist", Kar, "Kâr payı istisnası", Yuzde, true),
            // Sınır ücretin 4. dilimiyle aynı tutarda; kâr payında GVK 86/1-c'nin 2. dilimi aranıyor olabilir.
            new("bey", Kar, "Beyan sınırı", TL, true,
                "Kontrol edilecek: kâr payında sınırın GVK 86/1-c'ye göre 2. dilim tutarı olması gerekebilir."),
            new("x1", Kar, "Ücret dışı 1. dilim üst sınırı", TL, true),
            new("w1", Kar, "Ücret dışı 1. dilim oranı", Yuzde, true),
            new("x2", Kar, "Ücret dışı 2. dilim üst sınırı", TL, true),
            new("w2", Kar, "Ücret dışı 2. dilim oranı", Yuzde, true),
            new("x3", Kar, "Ücret dışı 3. dilim üst sınırı", TL, true),
            new("w3", Kar, "Ücret dışı 3. dilim oranı", Yuzde, true),
            new("x4", Kar, "Ücret dışı 4. dilim üst sınırı", TL, true),
            new("w4", Kar, "Ücret dışı 4. dilim oranı", Yuzde, true),
            new("w5", Kar, "4. dilimin üzeri, oran", Yuzde, true),
            new("st1", Kar, "1. stopaj seçeneği", Yuzde, true),
            new("st2", Kar, "2. stopaj seçeneği", Yuzde, true),
            new("st3", Kar, "3. stopaj seçeneği (varsayılan)", Yuzde, true),
        };

        /// <summary>Asgari ücret, dilim sınırları ve istisna tutarları: her yıl yeniden belirlenir.</summary>
        public static readonly IReadOnlySet<string> HerYilBelirlenen = new HashSet<string>
        {
            "au", "d1", "d2", "d3", "d4", "e1", "e2", "e3", "ykg", "yks", "yng", "yns", "lkg", "lks",
            "bey", "x1", "x2", "x3", "x4"
        };

        private static readonly Dictionary<string, BordroParametreAlani> Sozluk = Tumu.ToDictionary(x => x.Anahtar);

        public static BordroParametreAlani? Bul(string? anahtar) =>
            anahtar is not null && Sozluk.TryGetValue(anahtar, out var a) ? a : null;
    }
}
