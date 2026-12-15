namespace CatalogService.Api.Features.Kur.Services
{
    /// <summary>
    /// Kur modülünün takvim kuralları; saf fonksiyonlar, tek hesap yeri.
    /// Resmî tatiller burada bilinmez: tatil günü TCMB'nin o gün bülten yayımlamamasından
    /// (arşivde 404) anlaşılır.
    /// </summary>
    public static class KurTakvimi
    {
        public static bool HaftaSonuMu(DateOnly gun)
            => gun.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        /// <summary>Bültenden sonraki ilk hafta içi gün (tatiller dikkate alınmaz). Cuma → Pazartesi.</summary>
        public static DateOnly FaturaTarihi(DateOnly bultenTarihi)
        {
            var gun = bultenTarihi.AddDays(1);
            while (HaftaSonuMu(gun)) gun = gun.AddDays(1);
            return gun;
        }

        public static DateOnly AySonGunu(int yil, int ay)
            => new(yil, ay, DateTime.DaysInMonth(yil, ay));

        /// <summary>
        /// Ay sonundan önceki son hafta içi gün; ay sonu kuru en geç bu günün bültenidir
        /// (kural: BultenTarihi &lt; ayın son günü). Ocak 2026 → 30.01, Aralık 2026 → 30.12.
        /// </summary>
        public static DateOnly AySonuOncesiSonHaftaIci(int yil, int ay)
        {
            var gun = AySonGunu(yil, ay).AddDays(-1);
            while (HaftaSonuMu(gun)) gun = gun.AddDays(-1);
            return gun;
        }
    }
}
