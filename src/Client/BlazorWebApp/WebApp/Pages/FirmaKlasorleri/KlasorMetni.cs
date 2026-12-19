using System.Globalization;
using WebApp.Shared.Dto.FirmaKlasorleri;

namespace WebApp.Pages.FirmaKlasorleri
{
    /// <summary>Dönem Klasörleri'nde birden çok yerde görünen metinler.</summary>
    public static class KlasorMetni
    {
        public static string Durum(KlasorDurumuDto k)
            => k.DosyaSayisi > 0 ? $"{k.DosyaSayisi} dosya" : k.Var ? "boş" : "klasör yok";

        public static string Zaman(DateTime utc)
            => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm");

        /// <summary>"Kurumlar 2026 · son gün 30 Nisan 2027"; Q4'te beyan olmadığı için "yıl sonu, Şubat".</summary>
        public static string Baslik(int yil, KlasorDonemiDto d)
        {
            var donem = d.Tur == KlasorTuru.Kurumlar ? $"Kurumlar {yil}" : $"Geçici {yil} Q{d.Donem}";
            return d switch
            {
                { SonGun: { } g } => $"{donem} · son gün {g.ToString("d MMMM yyyy", Tr)}",
                { Tur: KlasorTuru.Gecici, Donem: 4 } => $"{donem} · yıl sonu, {d.SonGunMetni}",
                _ => $"{donem} · son gün takvimde yok"
            };
        }

        public static string Kalan(KlasorDonemiDto d) => d switch
        {
            { KalanGun: > 0 } => $"Son güne {d.KalanGun} gün",
            { KalanGun: 0 } => "Son gün bugün",
            { KalanGun: < 0 } => $"Son günün üzerinden {-d.KalanGun} gün geçti",
            { Tur: KlasorTuru.Gecici, Donem: 4 } => $"Yıl sonu çalışması, {d.SonGunMetni}",
            _ => "Son gün takvimde yok"
        };

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    }
}
