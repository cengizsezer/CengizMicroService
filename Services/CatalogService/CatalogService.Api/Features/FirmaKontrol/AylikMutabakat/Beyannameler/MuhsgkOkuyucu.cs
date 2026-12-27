using System.Globalization;
using System.Text.RegularExpressions;
using static CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler.BeyannameMetni;
using static CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.MutabakatMetni;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler
{
    /// <param name="Kod">3 haneli ödeme türü ("012").</param>
    public sealed record TurKoduSatiri(string Kod, decimal Gayrisafi, decimal Kesinti);

    /// <summary>MUHSGK'dan okunanlar. Çalışan ve ödeme yapılan kişi bilgisi hiç alınmaz.</summary>
    public sealed class MuhsgkBeyani : BeyannameKunyesi
    {
        public List<TurKoduSatiri> Satirlar { get; } = new();

        /// <summary>"Toplam" satırı; 302'yi içermez.</summary>
        public decimal ToplamGayrisafi { get; set; }
        public decimal ToplamKesinti { get; set; }
        public decimal Terkin { get; set; }
        public decimal Mahsup { get; set; }
        public decimal Tecil { get; set; }
        public decimal Iade { get; set; }
        public decimal OdenecekVergi { get; set; }
        public decimal OdenecekDamga { get; set; }

        /// <summary>İkramiye dahil. Belgede prim bölümü yoksa null.</summary>
        public decimal? PrimeEsasKazanc { get; set; }
        public decimal? Ikramiye { get; set; }
        public int? CalisanSayisi { get; set; }
    }

    /// <summary><see cref="Beyan"/> null: MUHSGK değil. <see cref="Hatalar"/> doluysa kaydedilemez.</summary>
    public sealed record MuhsgkOkumaSonucu(MuhsgkBeyani? Beyan, IReadOnlyList<string> Hatalar);

    /// <summary>Muhtasar ve Prim Hizmet Beyannamesi metnini çözer. Saf; PDF, DB ve ekran bilmez. Hata metinlerine belge satırı yazılmaz.</summary>
    public static class MuhsgkOkuyucu
    {
        /// <summary>Ücretin damga vergisi; "Toplam" satırına girmez.</summary>
        public const string DamgaKodu = "302";
        public const string UcretKodu = "012";
        public const string AylikDonem = "AYLIK";
        public const string UcAylikDonem = "3 AYLIK";

        private const string Bildirim = "MATRAH VE VERGI BILDIRIMI", Icmal = "TAHAKKUKA ESAS ICMAL CETVELI", Isyeri = "ISYERI BAZINDA";

        private static readonly Regex YilDeseni = new(@"(?<![A-Z])YIL ?:? ?(\d{4})(?!\d)", RegexOptions.Compiled);
        private static readonly Regex DonemDeseni = new(@"(?<![A-Z0-9])((?:\d+ ?|UC )?AYLIK|\d+ GUNLUK) AY ?:? ?(.+?)(?= ONAY ZAMANI|$)", RegexOptions.Compiled);
        private static readonly Regex KodSatiri = new(@"^(\d{3}) (\S+) (\S+)$", RegexOptions.Compiled);
        private static readonly Regex IkiTutar = new(@"^TOPLAM (\S+) (\S+)$", RegexOptions.Compiled);
        private static readonly Regex IsyeriSatiri = new(@" (\d+) (\d+\.\d{2}) (\d+\.\d{2})$", RegexOptions.Compiled);

        public static MuhsgkOkumaSonucu Coz(IReadOnlyList<string> metin)
        {
            var satirlar = Satirlar(metin);
            var bas = string.Join(' ', satirlar.Take(3).Select(s => s.Sade));
            if (!bas.Contains("MUHTASAR VE PRIM HIZMET BEYANNAMESI", StringComparison.Ordinal) && !bas.Contains("MUHTASAR BEYANNAME", StringComparison.Ordinal))
                return new(null, []);

            var b = new MuhsgkBeyani();
            var hatalar = new List<string>();
            var sade = satirlar.Select(s => s.Sade).ToList();
            KunyeOku(b, satirlar, hatalar);
            var damga = BildirimOku(b, sade, hatalar);
            IcmalOku(b, sade, hatalar);
            PrimOku(b, sade, hatalar);
            if (hatalar.Count == 0) Sagla(b, damga, hatalar);
            return new(b, hatalar);
        }

        private static void KunyeOku(MuhsgkBeyani b, List<(string Ham, string Sade)> satirlar, List<string> hatalar)
        {
            // Belgenin başı: vergi sorumlusunun bölümünden sonrasında ödeme yapılanların, çalışanların ve düzenleyenin numaraları var.
            var bas = satirlar.TakeWhile(s => s.Sade != Bildirim).ToList();
            var sorumlu = bas.FindIndex(s => s.Sade.StartsWith("VERGI SORUMLUSUNUN", StringComparison.Ordinal));
            var ust = string.Join(' ', bas.Take(sorumlu < 0 ? bas.Count : sorumlu).Select(s => s.Sade));

            b.OnayZamani = OnayZamani(ust);
            if (b.OnayZamani is null) hatalar.Add(OnayYok);
            if (YilDeseni.Match(ust) is { Success: true } y) b.Yil = int.Parse(y.Groups[1].Value, CultureInfo.InvariantCulture);
            DonemOku(b, ust, hatalar);
            if (b.Yil is not (>= 2000 and <= 2100)) hatalar.Add("Yıl okunamadı.");

            string soyadi = string.Empty, adi = string.Empty;
            foreach (var (ham, s) in sorumlu < 0 ? [] : bas.Skip(sorumlu + 1))
            {
                if (KimlikOku(b, s)) continue;
                if (s.StartsWith("SOYADI (UNVANI)", StringComparison.Ordinal)) soyadi = ham["Soyadı (Unvanı)".Length..].Trim();
                else if (s.StartsWith("ADI (UNVANIN DEVAMI)", StringComparison.Ordinal)) adi = ham["Adı (Unvanın Devamı)".Length..].Trim();
            }
            // Unvan 30 harfte bölünür ("… ANONI" + "M SIRKETI"); şahısta ad önce yazılır.
            var unvan = b.Vkn is null ? $"{adi} {soyadi}" : soyadi.Length >= 30 ? soyadi + adi : $"{soyadi} {adi}";
            b.Unvan = KimlikMaskesi.Uygula(unvan.Trim());
            if (b.Vkn is null && b.MaskeliTckn is null) hatalar.Add(KimlikYok);
        }

        private static void DonemOku(MuhsgkBeyani b, string ust, List<string> hatalar)
        {
            var m = DonemDeseni.Match(ust);
            if (!m.Success)
            {
                hatalar.Add("Dönem tipi ve ay okunamadı.");
                return;
            }
            var tip = m.Groups[1].Value.Replace("UC ", "3 ").Replace("3AYLIK", UcAylikDonem);
            b.DonemTipi = tip;
            var aylar = Regex.Matches(m.Groups[2].Value, "[A-Z]+").Select(a => AyNo(a.Value)).OfType<int>().ToList();
            if (tip == AylikDonem)
            {
                if (aylar.Count == 1) b.Ay = aylar[0];
                else hatalar.Add("Ay okunamadı.");
            }
            else if (tip == UcAylikDonem)
            {
                // Çeyreğin son ayı görülmeden belge hangi çeyreğin, tahmin edilmez.
                if (aylar.Count > 0 && aylar[^1] % 3 == 0 && aylar.All(a => a > aylar[^1] - 3 && a <= aylar[^1])) b.Ay = aylar[^1];
                else hatalar.Add("3 aylık dönemin ayları tanınmadı.");
            }
            else hatalar.Add($"Dönem tipi {tip}; yalnız aylık ve 3 aylık beyanname kaydedilir.");
        }

        /// <summary>Tür kodu satırları ile terkin. Dönen: "Tevkifata İlişkin Damga Vergisi".</summary>
        private static decimal BildirimOku(MuhsgkBeyani b, List<string> sade, List<string> hatalar)
        {
            var bolum = sade.SkipWhile(s => s != Bildirim).Skip(1).TakeWhile(s => s != Icmal).ToList();
            var toplamYeri = bolum.FindIndex(IkiTutar.IsMatch);
            if (toplamYeri < 0 || !Tutarlar(IkiTutar.Match(bolum[toplamYeri]), 1, out var gayrisafi, out var kesinti))
            {
                hatalar.Add("Matrah ve vergi bildiriminin toplamı okunamadı.");
                return 0m;
            }
            (b.ToplamGayrisafi, b.ToplamKesinti) = (gayrisafi, kesinti);

            foreach (var s in bolum.Take(toplamYeri))
            {
                if (KodSatiri.Match(s) is { Success: true } k && Tutarlar(k, 2, out var g, out var v))
                {
                    var kod = k.Groups[1].Value;
                    var yer = b.Satirlar.FindIndex(x => x.Kod == kod);
                    if (yer < 0) b.Satirlar.Add(new(kod, g, v));
                    else b.Satirlar[yer] = new(kod, b.Satirlar[yer].Gayrisafi + g, b.Satirlar[yer].Kesinti + v);
                }
                else if (TutarAl(s, out _, out _)) hatalar.Add("Bir tür kodu satırı okunamadı.");
            }
            if (b.Satirlar.Count == 0) hatalar.Add("Tür kodu satırı bulunamadı.");

            // Terkin türleri birden çok satıra yayılır; toplamı "Terkin Sonrası Kalan" satırından bulunur.
            var alt = bolum.Skip(toplamYeri + 1).ToList();
            if (Bul(alt, "TERKIN SONRASI KALAN") is { } kalan) b.Terkin = b.ToplamKesinti - kalan;
            else hatalar.Add("Terkin sonrası kalan vergi okunamadı.");
            if (Bul(alt, "TEVKIFATA ILISKIN DAMGA") is { } damga) return damga;
            hatalar.Add("Tevkifata ilişkin damga vergisi okunamadı.");
            return 0m;
        }

        private static void IcmalOku(MuhsgkBeyani b, List<string> sade, List<string> hatalar)
        {
            var bolum = sade.SkipWhile(s => s != Icmal).Skip(1).ToList();
            var damgaYeri = bolum.IndexOf("DAMGA VERGISI");
            var vergi = bolum.Take(Math.Max(0, damgaYeri)).ToList();
            if (Bul(vergi, "MAHSUP") is { } mahsup && Bul(vergi, "TECIL EDILECEK") is { } tecil && Bul(vergi, "ODENECEK") is { } odenecek
                && Bul(vergi, "IADE EDILECEK") is { } iade && Bul(bolum.Skip(damgaYeri + 1).Take(3), "ODENECEK") is { } damga)
                (b.Mahsup, b.Tecil, b.OdenecekVergi, b.Iade, b.OdenecekDamga) = (mahsup, tecil, odenecek, iade, damga);
            else hatalar.Add("Tahakkuka esas icmal cetveli okunamadı.");
        }

        /// <summary>Yalnız işyeri toplamları okunur; çalışan satırlarına bakılmaz.</summary>
        private static void PrimOku(MuhsgkBeyani b, List<string> sade, List<string> hatalar)
        {
            var yer = sade.LastIndexOf(Isyeri);
            if (yer < 0)
            {
                if (sade.Any(s => s.StartsWith("SIGORTALI CALISAN BILGILERI", StringComparison.Ordinal) || s == "TAHAKKUK BAZINDA")) hatalar.Add("Prim bölümünün toplamları bulunamadı.");
                return;
            }
            var bolum = sade.Skip(yer + 1).ToList();
            var son = bolum.FindIndex(IkiTutar.IsMatch);
            decimal kazanc = 0m, ikramiye = 0m, satirToplami = 0m;
            var calisan = 0;
            foreach (var m in bolum.Take(Math.Max(0, son)).Select(s => IsyeriSatiri.Match(s)).Where(m => m.Success))
            {
                calisan += int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                satirToplami += decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            }
            if (son < 0 || !Tutarlar(IkiTutar.Match(bolum[son]), 1, out kazanc, out ikramiye) || satirToplami != kazanc)
                hatalar.Add("Prim bölümünün işyeri toplamları okunamadı.");
            else (b.PrimeEsasKazanc, b.Ikramiye, b.CalisanSayisi) = (kazanc, ikramiye, calisan);
        }

        private static bool Tutarlar(Match m, int ilk, out decimal bir, out decimal iki)
        {
            iki = 0m;
            return TutarAl(m.Groups[ilk].Value, out bir, out _) && TutarAl(m.Groups[ilk + 1].Value, out iki, out _);
        }

        private static decimal? Bul(IEnumerable<string> satirlar, string etiketBasi)
        {
            foreach (var s in satirlar)
                if (s.StartsWith(etiketBasi, StringComparison.Ordinal) && TutarAl(s, out var t, out _)) return t;
            return null;
        }

        private static void Sagla(MuhsgkBeyani b, decimal tevkifatDamgasi, List<string> hatalar)
        {
            var vergi = b.Satirlar.Where(s => s.Kod != DamgaKodu).Sum(s => s.Kesinti);
            if (vergi != b.ToplamKesinti) hatalar.Add($"Tür kodlarının kesintisi ({Para(vergi)}) toplam kesintiyi ({Para(b.ToplamKesinti)}) tutmuyor. Fark {Para(vergi - b.ToplamKesinti)}.");

            var damga = b.Satirlar.Where(s => s.Kod == DamgaKodu).Sum(s => s.Kesinti);
            if (damga != tevkifatDamgasi) hatalar.Add($"302 kesintisi ({Para(damga)}) tevkifata ilişkin damga vergisini ({Para(tevkifatDamgasi)}) tutmuyor. Fark {Para(damga - tevkifatDamgasi)}.");
            if (damga != b.OdenecekDamga) hatalar.Add($"302 kesintisi ({Para(damga)}) ödenecek damga vergisini ({Para(b.OdenecekDamga)}) tutmuyor. Fark {Para(damga - b.OdenecekDamga)}.");

            decimal sol = b.ToplamKesinti - b.Terkin - b.Mahsup - b.Tecil, sag = b.OdenecekVergi - b.Iade;
            if (sol != sag)
                hatalar.Add($"Sağlama tutmuyor: toplam kesinti {Para(b.ToplamKesinti)} − terkin {Para(b.Terkin)} − mahsup {Para(b.Mahsup)} − tecil {Para(b.Tecil)} = {Para(sol)}; "
                    + $"ödenecek {Para(b.OdenecekVergi)} − iade {Para(b.Iade)} = {Para(sag)}. Fark {Para(sol - sag)}.");
        }
    }
}
