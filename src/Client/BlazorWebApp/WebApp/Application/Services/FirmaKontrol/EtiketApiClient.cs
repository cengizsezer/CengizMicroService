using System.Net.Http.Json;
using WebApp.Application.Services.Yonetim; // ApiErrorParser
using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>
    /// Etiket TANIMLARINI (boyut / değer / kural) okur; düzenleme ekranı kaldırıldı. Hangi hesaba hangi etiketin
    /// düştüğü sunucuda tutulmaz; onu <see cref="WebApp.Application.Services.EtiketMotoru"/>
    /// çalışma zamanında hesaplar.
    /// </summary>
    public interface IEtiketApiClient
    {
        Task<List<EtiketBoyutuDto>> GetBoyutlarAsync(int firmaId, CancellationToken ct = default);



    }

    public class EtiketApiClient : IEtiketApiClient
    {
        // Gateway yolu — FirmaKontrolApiClient ile AYNI desen. Ocelot "/catalog/{everything}"
        // isteğini "/api/catalog/{everything}" adresine taşıdığı için istemci "api/" öneki
        // YAZMAZ; yazarsa adres "/api/catalog/api/catalog/..." olup 404 döner.
        private const string Base = "/catalog/firma-kontrol";

        private readonly HttpClient _http;

        public EtiketApiClient(HttpClient http) => _http = http;

        public async Task<List<EtiketBoyutuDto>> GetBoyutlarAsync(int firmaId, CancellationToken ct = default)
        {
            var response = await _http.GetAsync($"{Base}/{firmaId}/etiket/boyutlar", ct);
            await HataKontrol(response, ct);

            return await response.Content.ReadFromJsonAsync<List<EtiketBoyutuDto>>(cancellationToken: ct)
                   ?? new List<EtiketBoyutuDto>();
        }

        // ── Ortak ──

        private static async Task HataKontrol(HttpResponseMessage response, CancellationToken ct)
        {
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);
        }
    }
}
