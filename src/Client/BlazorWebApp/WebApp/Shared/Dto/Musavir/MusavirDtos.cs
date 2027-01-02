using System.Globalization;

namespace WebApp.Shared.Dto.Musavir
{
    // CatalogService Features/Musavir/MusavirDtos.cs ile aynı alanlar.
    public enum MusavirKartTuru { Kalem = 1, Liste = 2, Tablo = 3 }
    public enum MusavirDurum { Kesin = 1, TeyitEt = 2, Bekleniyor = 3 }

    public sealed record MusavirDto(List<MusavirYilDto> Yillar, List<MusavirBolumDto> Bolumler, List<MusavirBelgeDto> Belgeler, List<MusavirKartDto> GenelKartlar);
    public sealed record MusavirYilDto(int Yil, decimal? YenidenDegerleme);
    public sealed record MusavirBolumDto(int Id, string Kod, string Ad, bool YenidenDegerleme, List<MusavirKartDto> Kartlar)
    {
        public IEnumerable<MusavirKalemDto> Kalemler => Kartlar.SelectMany(k => k.Kalemler);
    }
    public sealed record MusavirKartDto(int Id, string Baslik, bool Genis, int? IlkYil, MusavirKartTuru Tur, List<MusavirIcerikDto> Icerikler, List<MusavirKalemDto> Kalemler);
    public sealed record MusavirIcerikDto(int Yil, string Metin);
    public sealed record MusavirKalemDto(int Id, string Ad, string Madde, string? AnaAd, int? AnaSira, List<MusavirDegerDto> Degerler)
    {
        public MusavirDegerDto? Deger(int yil) => Degerler.FirstOrDefault(d => d.Yil == yil);
    }
    public sealed record MusavirDegerDto(int Yil, decimal? Sayi, string? Metin, MusavirDurum? Durum, int? BelgeId);
    public sealed record MusavirBelgeDto(int Id, string Kod, int BolumId, int Yil, string Ad, string? ResmiGazete, string? Yururluk, string Adres,
        string? OncekiKarsilik, int? DosyaId, DateTime? DosyaUtc);
    public sealed record MusavirGecmisDto(int Yil, string? Eski, string? Yeni, MusavirDurum? EskiDurum, MusavirDurum? YeniDurum, string? Kullanici, DateTime ZamanUtc);

    public sealed record MusavirDegerKaydetDto(string? Deger, MusavirDurum Durum, int? BelgeId);
    public sealed record MusavirBelgeKaydetDto(string? Kod, int BolumId, int Yil, string? Ad, string? ResmiGazete, string? Yururluk, string? Adres);

    /// <summary>Aramada bulunan kalem, yeriyle birlikte.</summary>
    public sealed record MusavirBulunan(MusavirBolumDto Bolum, MusavirKartDto Kart, MusavirKalemDto Kalem);

    /// <summary>Sayfanın biçim ve arama kuralları.</summary>
    public static class MusavirMetin
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public static string Bicim(decimal? sayi, string? metin) => sayi is { } s ? s.ToString(s % 1 == 0 ? "N0" : "N2", Tr) : metin ?? "—";
        public static string Bicim(MusavirDegerDto? d) => Bicim(d?.Sayi, d?.Metin);

        /// <summary>İki tutar da sayıysa önceki yıla göre değişim; değilse boş.</summary>
        public static string Artis(MusavirDegerDto? onceki, MusavirDegerDto? bu)
            => onceki?.Sayi is not { } o || bu?.Sayi is not { } b || o == 0 ? ""
             : o == b ? "değişmedi"
             : (b > o ? "+%" : "−%") + Math.Abs((b / o - 1) * 100).ToString("0.#", Tr);

        public static string Durum(MusavirDurum? d) => d switch
        {
            MusavirDurum.Kesin => "Kesin", MusavirDurum.TeyitEt => "Teyit et", MusavirDurum.Bekleniyor => "Bekleniyor", _ => "Kontrol edilmedi"
        };

        public static bool Gorunur(MusavirKartDto k, int yil) => k.IlkYil is null || yil >= k.IlkYil;

        /// <summary>Kesinleşmemiş kalem sayısı; durumu hiç tutulmayan geçmiş yıl sayılmaz.</summary>
        public static int Bekleyen(MusavirBolumDto b, int yil)
            => b.Kalemler.Count(k => k.Deger(yil)?.Durum is MusavirDurum.TeyitEt or MusavirDurum.Bekleniyor);

        /// <summary>Kalem adı, madde, bölüm ve kart başlığında arar; yazılan bütün kelimeler geçmeli.</summary>
        public static List<MusavirBulunan> Ara(MusavirDto d, string soru)
        {
            var kelimeler = Kucuk(soru).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return d.Bolumler.SelectMany(b => b.Kartlar.SelectMany(k => k.Kalemler.Select(s => new MusavirBulunan(b, k, s))))
                .Where(x => Kucuk($"{x.Kalem.Ad} {x.Kalem.Madde} {x.Bolum.Ad} {x.Kart.Baslik}") is var metin && kelimeler.All(metin.Contains))
                .ToList();
        }

        /// <summary>Liste/tablo metni: satırlar alt alta, hücreler <c>|</c> ile ayrılır.</summary>
        public static List<string[]> Satirlar(string metin)
            => metin.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split('|').Select(h => h.Trim()).ToArray()).ToList();

        private static string Kucuk(string s) => s.Replace('İ', 'i').Replace('I', 'ı').ToLowerInvariant();
    }
}
