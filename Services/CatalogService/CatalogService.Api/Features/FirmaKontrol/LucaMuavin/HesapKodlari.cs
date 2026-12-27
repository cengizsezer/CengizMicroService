using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;

namespace CatalogService.Api.Features.FirmaKontrol.LucaMuavin
{
    /// <summary>Hesap kodu karşılaştırması: nokta ve boşluk aynı, üst hesap altındakileri seviye bazında kapsar.</summary>
    public static class HesapKodlari
    {
        public static string Normalize(string? kod) => MizanBakiyeOkuyucu.Normalize(kod);

        /// <summary>"770 01 12" → "770.01.12" (Luca'daki yazım).</summary>
        public static string Goster(string normalKod) => normalKod.Replace(' ', '.');

        /// <summary>
        /// <paramref name="ust"/> hesabın kendisi ya da altındaysa true. "770.01.1", "770.01.12"yi kapsamaz.
        /// İkisi de normalize olmalı.
        /// </summary>
        public static bool Kapsar(string ust, string kod) =>
            ust.Length > 0 && (kod == ust || kod.StartsWith(ust + " ", StringComparison.Ordinal));

        public static bool Kapsar(IEnumerable<string> ustler, string kod) => ustler.Any(u => Kapsar(u, kod));

        public static List<string> Temizle(IEnumerable<string?>? kodlar) =>
            (kodlar ?? []).Select(Normalize).Where(k => k.Length > 0).Distinct(StringComparer.Ordinal).ToList();
    }
}
