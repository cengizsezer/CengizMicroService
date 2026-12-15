namespace CatalogService.Api.Features.Kur.Services
{
    /// <summary>
    /// TCMB bülteni İstanbul saatine göre yayımlanır; "bugün" ve "15:35 geçti mi" sunucunun
    /// saat diliminden bağımsız olarak buradan hesaplanır.
    /// </summary>
    public static class KurSaati
    {
        public static readonly TimeZoneInfo Istanbul = IstanbulBul();

        public static DateTime Simdi(TimeProvider saat)
            => TimeZoneInfo.ConvertTime(saat.GetUtcNow(), Istanbul).DateTime;

        public static DateOnly Bugun(TimeProvider saat) => DateOnly.FromDateTime(Simdi(saat));

        /// <summary>
        /// DB'den gelen UTC anı (EF okurken Kind=Unspecified döner) Kind=Utc olarak işaretler.
        /// </summary>
        public static DateTime Utc(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc);

        /// <summary>UTC anın İstanbul karşılığı, ofsetiyle (+03:00).</summary>
        public static DateTimeOffset IstanbulSaati(DateTime utc)
            => TimeZoneInfo.ConvertTime(new DateTimeOffset(Utc(utc)), Istanbul);

        private static TimeZoneInfo IstanbulBul()
        {
            foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }

            // Türkiye 2016'dan beri yaz saati uygulamıyor; sabit UTC+3 güvenli son çare.
            return TimeZoneInfo.CreateCustomTimeZone("Istanbul+3", TimeSpan.FromHours(3), "Istanbul", "Istanbul");
        }
    }
}
