using System.Globalization;
using System.Text.RegularExpressions;
using static CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler.BeyannameMetni;
using static CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.MutabakatMetni;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler
{
    /// <summary>KDV1 beyannamesinden okunanlar.</summary>
    public sealed class Kdv1Beyani : BeyannameKunyesi
    {
        public decimal OncekiDevreden { get; set; }
        public decimal Indirilecek { get; set; }

        /// <summary>109 kodlu indirim; <see cref="Indirilecek"/> toplamının içindedir. Satır yoksa null.</summary>
        public decimal? SorumluIndirim { get; set; }

        /// <summary>Hesaplanan + ilave; MATRAH bölümü yoksa 0.</summary>
        public decimal Toplam { get; set; }
        public decimal Tecil { get; set; }
        public decimal Iade { get; set; }
        public decimal SonrakiDevreden { get; set; }
        public decimal Odenecek { get; set; }
        public decimal? IstisnaTeslim { get; set; }
        public decimal? TeslimBedeli { get; set; }
    }

    /// <summary><see cref="Beyan"/> null: KDV1 değil. <see cref="Hatalar"/> doluysa kaydedilemez.</summary>
    public sealed record Kdv1OkumaSonucu(Kdv1Beyani? Beyan, IReadOnlyList<string> Hatalar);

    /// <summary>1 No.lu KDV beyannamesinin (gerçek usul) metnini çözer. Saf; PDF, DB ve ekran bilmez.</summary>
    public static class Kdv1Okuyucu
    {
        public const string SorumluKodu = "109";
        public const string AylikDonem = "AYLIK";

        private static readonly Regex IndirimKodu = new(@"^(\d{3}) ?-", RegexOptions.Compiled);
        private static readonly Regex YilDeseni = new(@"(?<![A-Z])YIL ?: ?(\d{4})", RegexOptions.Compiled);
        private static readonly Regex AyDeseni = new(@"(?<![A-Z])AY ?: ?([A-Z]+)", RegexOptions.Compiled);
        private static readonly Regex TipDeseni = new(@"DONEM TIPI ?: ?([A-Z0-9]+(?: AYLIK)?)", RegexOptions.Compiled);
        private static readonly Regex DetayBasligi = new(@"^(MATRAH|INDIRIMLER|ISTISNALAR.*) DETAYI$", RegexOptions.Compiled);

        private sealed record Kalem(string Bolum, string Etiket, decimal Tutar);

        public static Kdv1OkumaSonucu Coz(IReadOnlyList<string> metin)
        {
            var satirlar = Satirlar(metin);

            var bas = string.Join(' ', satirlar.Take(6).Select(s => s.Sade));
            if (!bas.Contains("KATMA DEGER VERGISI BEYANNAMESI", StringComparison.Ordinal) || !bas.Contains("GERCEK USULDE", StringComparison.Ordinal))
                return new(null, []);

            var b = new Kdv1Beyani();
            var hatalar = new List<string>();
            var sade = satirlar.Select(s => s.Sade).ToList();

            KunyeOku(b, satirlar, hatalar);
            var ozet = OzetKalemleri(sade);
            TutarlariOku(b, sade, ozet, hatalar);
            IndirimleriOku(b, sade, ozet, hatalar);
            if (hatalar.Count == 0 && SaglamaHatasi(b) is { } h) hatalar.Add(h);
            return new(b, hatalar);
        }

        // ── Künye ──

        private static void KunyeOku(Kdv1Beyani b, List<(string Ham, string Sade)> satirlar, List<string> hatalar)
        {
            var hepsi = string.Join(' ', satirlar.Select(s => s.Sade));

            b.OnayZamani = OnayZamani(hepsi);
            if (b.OnayZamani is null) hatalar.Add(OnayYok);

            if (YilDeseni.Match(hepsi) is { Success: true } y) b.Yil = int.Parse(y.Groups[1].Value, CultureInfo.InvariantCulture);
            if (AyDeseni.Match(hepsi) is { Success: true } a) b.Ay = AyNo(a.Groups[1].Value);
            if (TipDeseni.Match(hepsi) is { Success: true } t) b.DonemTipi = t.Groups[1].Value;

            if (b.DonemTipi.Length == 0) hatalar.Add("Dönem tipi okunamadı.");
            else if (b.DonemTipi != AylikDonem) hatalar.Add($"Dönem tipi {b.DonemTipi}; yalnız aylık beyanname kaydedilir.");
            if (b.Yil is not (>= 2000 and <= 2100) || b.Ay is null) hatalar.Add("Yıl ve ay okunamadı.");

            // Yalnız "Mükellef Bilgileri" bölümü: aşağıda düzenleyen ve onaylayanın numaraları da var.
            var ilk = satirlar.FindIndex(s => s.Sade == "MUKELLEF BILGILERI");
            var bolum = ilk < 0 ? [] : satirlar.Skip(ilk + 1)
                .TakeWhile(s => !YilDeseni.IsMatch(s.Sade) && !s.Sade.Contains("DUZENLEYEN", StringComparison.Ordinal) && !s.Sade.Contains("HANGI SIFATLA", StringComparison.Ordinal)).ToList();
            for (var i = 0; i < bolum.Count; i++)
            {
                var (ham, s) = bolum[i];
                if (KimlikOku(b, s)) continue;
                if (s.StartsWith("ADI SOYADI", StringComparison.Ordinal))
                {
                    var parcalar = new List<string> { Regex.Replace(ham, @"^\S+ \S+", string.Empty).Trim() };   // "Adı Soyadı/Ünvanı" iki sözcük
                    while (i + 1 < bolum.Count && !Regex.IsMatch(bolum[i + 1].Sade, "^(E-POSTA|TELEFON|VERGI|T\\.?C)")) parcalar.Add(bolum[++i].Ham);
                    b.Unvan = KimlikMaskesi.Uygula(string.Join(' ', parcalar.Where(p => p.Length > 0)));
                }
            }
            if (b.Vkn is null && b.MaskeliTckn is null) hatalar.Add(KimlikYok);
        }

        // ── Özet bölümleri ──

        private static string? BolumAdi(string s) => s switch
        {
            "MATRAH" or "INDIRIMLER" or "SONUC HESAPLARI" or "DIGER BILGILER" => s,
            _ when s.StartsWith("ISTISNALAR", StringComparison.Ordinal) => "ISTISNALAR",
            _ => null
        };

        /// <summary>İlk "… DETAYI" başlığına kadarki satırlar. Uzun etiketin devamı tutardan sonraki satırlardadır.</summary>
        private static List<Kalem> OzetKalemleri(List<string> sade)
        {
            var sonuc = new List<Kalem>();
            string? bolum = null;
            foreach (var s in sade.TakeWhile(s => !DetayBasligi.IsMatch(s)))
            {
                if (BolumAdi(s) is { } yeni) { bolum = yeni; sonuc.Add(new(yeni, string.Empty, 0m)); }
                else if (bolum is null) continue;
                else if (TutarAl(s, out var tutar, out var etiket)) sonuc.Add(new(bolum, etiket, tutar));
                else if (sonuc[^1].Etiket.Length > 0) sonuc[^1] = sonuc[^1] with { Etiket = $"{sonuc[^1].Etiket} {s}" };
            }
            return sonuc;
        }

        private static decimal? Bul(List<Kalem> ozet, string bolum, params string[] parcalar) =>
            ozet.FirstOrDefault(k => k.Bolum == bolum && k.Etiket.Length > 0 && parcalar.All(p => k.Etiket.Contains(p, StringComparison.Ordinal)))?.Tutar;

        private static void TutarlariOku(Kdv1Beyani b, List<string> sade, List<Kalem> ozet, List<string> hatalar)
        {
            // MATRAH bölümü yoksa hesaplanan KDV 0'dır; bölüm varken tutar bulunamıyorsa okuma hatasıdır.
            var matrahVar = sade.Any(s => s is "MATRAH" or "MATRAH DETAYI");
            if (Bul(ozet, "MATRAH", "TOPLAM KDV") is { } toplam) b.Toplam = toplam;
            else if (matrahVar) hatalar.Add("Toplam KDV okunamadı.");

            const string Sonuc = "SONUC HESAPLARI";
            if (Bul(ozet, Sonuc, "SONRAKI DONEM", "DEVREDEN") is { } devreden) b.SonrakiDevreden = devreden;
            else hatalar.Add("Sonraki döneme devreden KDV okunamadı.");
            if (Bul(ozet, Sonuc, "ODENMESI GEREKEN") is { } odenecek) b.Odenecek = odenecek;
            else hatalar.Add("Ödenmesi gereken KDV okunamadı.");
            b.Tecil = Bul(ozet, Sonuc, "TECIL EDILECEK") ?? 0m;
            b.Iade = Bul(ozet, Sonuc, "IADE EDILMESI GEREKEN") ?? 0m;

            b.IstisnaTeslim = Bul(ozet, "ISTISNALAR", "ISTISNA KAPSAMINA GIREN");
            b.TeslimBedeli = Bul(ozet, "DIGER BILGILER", "TESLIM VE HIZMETLERIN KARSILIGINI", "AYLIK");
        }

        // ── İndirimler detayı ──

        private enum DetayYeri { Yok, Devreden, Diger }

        private static void IndirimleriOku(Kdv1Beyani b, List<string> sade, List<Kalem> ozet, List<string> hatalar)
        {
            decimal devredenSatir = 0m;
            decimal? devredenToplam = null, digerToplam = null;
            var kodlar = new List<(string Kod, decimal Tutar)>();
            string? bekleyenKod = null;   // tutarı alt satıra kaymış indirim
            var yer = DetayYeri.Yok;

            foreach (var s in sade.SkipWhile(s => s != "INDIRIMLER DETAYI").Skip(1))
            {
                if (DetayBasligi.IsMatch(s)) break;
                var tutarVar = TutarAl(s, out var tutar, out var etiket);
                if (!tutarVar)
                {
                    if (s.StartsWith("ONCEKI DONEMDEN DEVREDEN", StringComparison.Ordinal) && yer == DetayYeri.Yok) yer = DetayYeri.Devreden;
                    else if (s.StartsWith("DIGER INDIRIMLER", StringComparison.Ordinal)) yer = DetayYeri.Diger;
                    else if (s.StartsWith("BU DONEME AIT INDIRILECEK", StringComparison.Ordinal)) yer = DetayYeri.Yok;
                    else if (yer == DetayYeri.Diger && IndirimKodu.Match(s) is { Success: true } k) bekleyenKod = k.Groups[1].Value;
                    if (yer == DetayYeri.Yok && s.StartsWith("BU DONEME AIT INDIRILECEK", StringComparison.Ordinal)) break;   // oran dağılımı aynı tutarları tekrarlar
                    continue;
                }

                var toplamMi = etiket == "TOPLAM";
                if (yer == DetayYeri.Devreden)
                {
                    if (toplamMi) devredenToplam = tutar;
                    else devredenSatir += tutar;
                }
                else if (yer == DetayYeri.Diger)
                {
                    if (toplamMi) digerToplam = tutar;
                    else if (IndirimKodu.Match(s) is { Success: true } k) kodlar.Add((k.Groups[1].Value, tutar));
                    else if (bekleyenKod is not null) kodlar.Add((bekleyenKod, tutar));
                    bekleyenKod = null;
                }
            }

            b.OncekiDevreden = devredenToplam ?? devredenSatir;
            var kodToplami = kodlar.Sum(k => k.Tutar);
            b.Indirilecek = digerToplam ?? kodToplami;
            if (kodlar.Any(k => k.Kod == SorumluKodu)) b.SorumluIndirim = kodlar.Where(k => k.Kod == SorumluKodu).Sum(k => k.Tutar);

            if (kodToplami != b.Indirilecek)
                hatalar.Add($"İndirim satırlarının toplamı ({Para(kodToplami)}) bu döneme ait indirilecek KDV'yi ({Para(b.Indirilecek)}) tutmuyor.");
            if (Bul(ozet, "INDIRIMLER", "INDIRIMLER TOPLAMI") is { } hepsi && hepsi != b.OncekiDevreden + b.Indirilecek)
                hatalar.Add($"İndirimler toplamı ({Para(hepsi)}), önceki devreden {Para(b.OncekiDevreden)} + indirilecek {Para(b.Indirilecek)} toplamını tutmuyor.");
        }

        /// <summary>Önceki devreden + indirilecek − toplam = sonraki devreden + iade − ödenecek − tecil. Resmî belgede kuruşu kuruşuna tutar.</summary>
        private static string? SaglamaHatasi(Kdv1Beyani b)
        {
            var sol = b.OncekiDevreden + b.Indirilecek - b.Toplam;
            var sag = b.SonrakiDevreden + b.Iade - b.Odenecek - b.Tecil;
            if (sol == sag) return null;
            var ek = (b.Iade != 0m ? $" + iade {Para(b.Iade)}" : string.Empty) + $" − ödenecek {Para(b.Odenecek)}" + (b.Tecil != 0m ? $" − tecil {Para(b.Tecil)}" : string.Empty);
            return $"Sağlama tutmuyor: önceki devreden {Para(b.OncekiDevreden)} + indirilecek {Para(b.Indirilecek)} − toplam KDV {Para(b.Toplam)} = {Para(sol)}; "
                + $"sonraki devreden {Para(b.SonrakiDevreden)}{ek} = {Para(sag)}. Fark {Para(sol - sag)}.";
        }
    }
}
