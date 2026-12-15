using System.Globalization;
using System.Net;

namespace CatalogService.Api.Features.Kur.Services
{
    public interface ITcmbKurClient
    {
        /// <summary>today.xml. Tatil günü bir önceki bülteni döndürür; tarihi çağıran doğrular.</summary>
        Task<TcmbBulten?> BugununBulteniAsync(CancellationToken ct = default);

        /// <summary>Arşiv: <c>YYYYAA/GGAAYYYY.xml</c>. 404 → null (o gün bülten yok).</summary>
        Task<TcmbBulten?> ArsivBulteniAsync(DateOnly tarih, CancellationToken ct = default);
    }

    /// <summary>
    /// TCMB'nin kurlar dizinine typed HttpClient. Yalnızca 404 "bülten yok" sayılır;
    /// diğer HTTP hataları ve geçersiz XML exception fırlatır (sessizce "yok" denmez).
    /// </summary>
    public sealed class TcmbKurClient : ITcmbKurClient
    {
        public const string VarsayilanAdres = "https://www.tcmb.gov.tr/kurlar/";

        private readonly HttpClient _http;

        public TcmbKurClient(HttpClient http) => _http = http;

        public Task<TcmbBulten?> BugununBulteniAsync(CancellationToken ct = default)
            => GetirAsync("today.xml", ct);

        public Task<TcmbBulten?> ArsivBulteniAsync(DateOnly tarih, CancellationToken ct = default)
            => GetirAsync(ArsivYolu(tarih), ct);

        public static string ArsivYolu(DateOnly tarih)
            => string.Create(CultureInfo.InvariantCulture, $"{tarih:yyyyMM}/{tarih:ddMMyyyy}.xml");

        private async Task<TcmbBulten?> GetirAsync(string yol, CancellationToken ct)
        {
            using var yanit = await _http.GetAsync(yol, ct);

            if (yanit.StatusCode == HttpStatusCode.NotFound) return null;
            yanit.EnsureSuccessStatusCode();

            var xml = await yanit.Content.ReadAsStringAsync(ct);
            return TcmbKurXmlParser.Parse(xml);
        }
    }
}
