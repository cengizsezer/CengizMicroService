using WebApp.Shared.Dto.KapanisKontrol;

namespace WebApp.Pages.KapanisKontrol
{
    /// <summary>Kapanış Kontrolü ekranlarının ortak etiket/ikon/sınıf eşlemeleri (yalnız gösterim; hesap sunucuda).</summary>
    public static class KkGorunum
    {
        public static readonly string[] AyAdlari =
            { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };

        public static readonly KontrolDurumu[] Durumlar =
            { KontrolDurumu.Tamam, KontrolDurumu.Sorunlu, KontrolDurumu.BuAyYok, KontrolDurumu.Bakilmadi };

        public static readonly KontrolGrubu[] Gruplar =
            { KontrolGrubu.HesapKontrolu, KontrolGrubu.KayitIslemi, KontrolGrubu.Beyan };

        public static string DurumAdi(KontrolDurumu d) => d switch
        {
            KontrolDurumu.Tamam => "Tamam",
            KontrolDurumu.Sorunlu => "Sorunlu",
            KontrolDurumu.BuAyYok => "Bu ay yok",
            _ => "Bakılmadı"
        };

        public static string DurumIkon(KontrolDurumu d) => d switch
        {
            KontrolDurumu.Tamam => "✓",
            KontrolDurumu.Sorunlu => "!",
            KontrolDurumu.BuAyYok => "–",
            _ => "○"
        };

        public static string DurumSinifi(KontrolDurumu d) => d switch
        {
            KontrolDurumu.Tamam => "kk-d-tamam",
            KontrolDurumu.Sorunlu => "kk-d-sorunlu",
            KontrolDurumu.BuAyYok => "kk-d-yok",
            _ => "kk-d-bakilmadi"
        };

        public static string GrupAdi(KontrolGrubu g) => g switch
        {
            KontrolGrubu.HesapKontrolu => "Hesap kontrolü",
            KontrolGrubu.KayitIslemi => "Kayıt işlemi",
            KontrolGrubu.Beyan => "Beyan",
            _ => g.ToString()
        };

        public static string GrupKisa(KontrolGrubu g) => g switch
        {
            KontrolGrubu.HesapKontrolu => "Hesap",
            KontrolGrubu.KayitIslemi => "Kayıt",
            KontrolGrubu.Beyan => "Beyan",
            _ => g.ToString()
        };

        public static string Donem(int yil, int ay) => $"{AyAdlari[ay - 1]} {yil}";

        /// <summary>Varsayılan dönem: içinde bulunulan aydan bir önceki ay (kapanışı yapılan ay).</summary>
        public static (int Yil, int Ay) OncekiAy(DateTime bugun)
        {
            var d = new DateTime(bugun.Year, bugun.Month, 1).AddMonths(-1);
            return (d.Year, d.Month);
        }

        public static string KolonIpucu(MatrisKolonDto k)
            => string.Join(" · ", new[] { k.Ad, k.HesapKodu, k.Periyot }.Where(x => !string.IsNullOrWhiteSpace(x)));

        public static string Zaman(DateTime? utc)
            => utc is null ? "" : DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm");
    }
}
