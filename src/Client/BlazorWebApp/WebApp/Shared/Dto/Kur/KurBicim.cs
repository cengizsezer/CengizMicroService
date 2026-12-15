using System.Globalization;

namespace WebApp.Shared.Dto.Kur
{
    /// <summary>
    /// Kur Masası'nın tüm metin/sayı biçimleri tek yerde (testli). TCMB tablosu görünümü:
    /// Türkçe virgül, en az 4 ondalık; 5. ondalığı dolu kur 5 haneyle gösterilir.
    /// </summary>
    public static class KurBicim
    {
        public static readonly CultureInfo Tr = new("tr-TR");

        public const string Yok = "—";

        /// <summary>Varsayılan görünümde açık gelen dövizler, bu sırayla.</summary>
        public static readonly IReadOnlyList<string> Varsayilanlar = new[] { "USD", "EUR", "GBP", "CHF" };

        /// <summary>Geçici vergi dönem sonları (Mart, Haziran, Eylül); Aralık yıl sonudur.</summary>
        public static bool GeciciDonemSonu(int ay) => ay is 3 or 6 or 9;

        /// <summary>42.6512 → "42,6512"; 1.23456 → "1,23456"; null → "—". Binlik ayracı nokta.</summary>
        public static string Sayi(decimal? deger)
        {
            if (deger is not decimal d) return Yok;

            var besinciHaneDolu = decimal.Round(d, 4) != d;
            return d.ToString(besinciHaneDolu ? "N5" : "N4", Tr);
        }

        /// <summary>Birim 1 ise kod; değilse "JPY (100)".</summary>
        public static string Kod(string kod, int birim) => birim > 1 ? $"{kod} ({birim})" : kod;

        public static decimal? Deger(KurSatiriDto s, KurTuru tur) => tur switch
        {
            KurTuru.DovizSatis => s.DovizSatis,
            KurTuru.EfektifAlis => s.EfektifAlis,
            _ => s.DovizAlis
        };

        /// <summary>
        /// İstanbul'daki bugün. Türkiye 2016'dan beri sabit UTC+3; WASM'da saat dilimi
        /// verisine güvenmemek için ofset doğrudan uygulanır.
        /// </summary>
        public static DateOnly IstanbulBugun(DateTime utcSimdi) => DateOnly.FromDateTime(utcSimdi.AddHours(3));

        /// <summary>"11 Aralık 2026 Cuma"</summary>
        public static string UzunTarih(DateOnly gun) => gun.ToString("d MMMM yyyy dddd", Tr);

        /// <summary>"11.12.2026"</summary>
        public static string KisaTarih(DateOnly gun) => gun.ToString("dd.MM.yyyy", Tr);

        public static string AyAdi(int ay) => Tr.DateTimeFormat.GetMonthName(ay);

        /// <summary>
        /// Çekilme saati İstanbul saatiyle. Bülten günü çekildiyse yalnız saat ("15:35");
        /// sonradan (geriye dönük doldurma) çekildiyse tarihiyle ("13.12.2026 09:10").
        /// </summary>
        public static string Cekilme(DateOnly bultenTarihi, DateTimeOffset istanbul)
        {
            var yerel = istanbul.DateTime; // ofset +03:00 olarak geliyor; tarayıcı saatine çevrilmez
            return DateOnly.FromDateTime(yerel) == bultenTarihi
                ? yerel.ToString("HH:mm", Tr)
                : yerel.ToString("dd.MM.yyyy HH:mm", Tr);
        }

        /// <summary>
        /// İstenen gün ile bulunan bülten farklıysa nedeni. Aynıysa null.
        /// Bugün için "henüz yayımlanmadı" (15:30'dan önce), hafta sonu için "hafta sonu", aksi halde "tatil".
        /// </summary>
        public static string? GeriyeNotu(DateOnly istenen, DateOnly bulunan, DateOnly bugun)
        {
            if (istenen == bulunan) return null;

            var neden = istenen == bugun
                ? "bugünün bülteni henüz yayımlanmadı"
                : istenen.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "hafta sonu" : "tatil";

            return $"{KisaTarih(istenen)} {neden} → {KisaTarih(bulunan)} bülteni";
        }

        /// <summary>Varsayılan dört döviz bu sırayla; "Tüm dövizler" açıkken TCMB sırası.</summary>
        public static List<KurSatiriDto> Gorunen(IEnumerable<KurSatiriDto> satirlar, bool hepsi)
        {
            var liste = satirlar.ToList();
            if (hepsi) return liste;

            return Varsayilanlar
                .Select(kod => liste.FirstOrDefault(s => s.DovizKodu == kod))
                .Where(s => s is not null)
                .Select(s => s!)
                .ToList();
        }
    }
}
