using System.Text.RegularExpressions;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler
{
    /// <summary>TCKN hiçbir yanıta, kayda ya da loga açık yazılmaz; yalnız son iki hanesi kalır.</summary>
    public static class KimlikMaskesi
    {
        private static readonly Regex OnBirHane = new(@"(?<!\d)\d{9}(\d{2})(?!\d)", RegexOptions.Compiled);

        /// <summary>Metindeki (ör. dosya adındaki) 11 haneli sayıları maskeler.</summary>
        public static string Uygula(string? metin) => OnBirHane.Replace(metin ?? string.Empty, "*********$1");
    }
}
