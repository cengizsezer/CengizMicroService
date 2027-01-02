using System.Net;
using System.Net.Http.Json;
using WebApp.Pages.Hesaplamalar.Bordro.Model;

namespace WebApp.Pages.Hesaplamalar.Bordro.Services
{
    /// <summary>Sunucunun reddi: mesajı ve varsa hangi değere ait olduğu.</summary>
    public class BordroParametreApiHatasi(HttpStatusCode kod, string mesaj, string? anahtar) : Exception(mesaj)
    {
        public HttpStatusCode Kod { get; } = kod;
        public string? Anahtar { get; } = anahtar;
    }

    /// <summary>
    /// Parametre ekranının kapısı. Uygulama içinde de açık sayfada da <c>GatewayBare</c> ile gider: ekranın yetkisi
    /// uygulama girişinden değil kendi kilidinden gelir; buradaki 401 kullanıcının oturumunu düşürmemeli.
    /// Kilit anahtarı parametre olarak alınır, burada saklanmaz.
    /// </summary>
    public class BordroParametreApi(HttpClient http)
    {
        private const string Base = "/catalog/payroll/acik/parametreler";

        public async Task<List<BordroYilDto>> YillarAsync() => await Iste<List<BordroYilDto>>(HttpMethod.Get, "") ?? new();
        public Task<BordroParametreDto?> GetirAsync(int yil, string? kilit) => Iste<BordroParametreDto>(HttpMethod.Get, $"/{yil}", kilit);
        public async Task<List<BordroGecmisDto>> GecmisAsync(int yil, string kilit) => await Iste<List<BordroGecmisDto>>(HttpMethod.Get, $"/{yil}/gecmis", kilit) ?? new();

        public Task<BordroParametreDto?> KaydetAsync(int yil, List<BordroKaydetSatiri> satirlar, string kilit) =>
            Iste<BordroParametreDto>(HttpMethod.Post, $"/{yil}", kilit, new { satirlar });
        public Task<BordroParametreDto?> DogrulaAsync(int yil, string anahtar, int surum, bool dogrulandi, string kilit) =>
            Iste<BordroParametreDto>(HttpMethod.Post, $"/{yil}/dogrula", kilit, new { anahtar, surum, dogrulandi });

        public Task<BordroOturumu?> AcAsync(string kisi, string sifre) => Iste<BordroOturumu>(HttpMethod.Post, "/kilit/ac", null, new { kisi, sifre });
        public Task UzatAsync(string kilit) => Iste<object>(HttpMethod.Post, "/kilit/uzat", kilit);
        public Task KapatAsync(string kilit) => Iste<object>(HttpMethod.Post, "/kilit/kapat", kilit);

        private async Task<T?> Iste<T>(HttpMethod yontem, string yol, string? kilit = null, object? govde = null) where T : class
        {
            using var istek = new HttpRequestMessage(yontem, Base + yol) { Content = govde is null ? null : JsonContent.Create(govde) };
            if (kilit is not null) istek.Headers.Add("X-Bordro-Kilit", kilit);
            using var yanit = await http.SendAsync(istek);
            if (yanit.IsSuccessStatusCode)
                return yanit.StatusCode == HttpStatusCode.NoContent ? null : await yanit.Content.ReadFromJsonAsync<T>();

            HataDto? hata = null;
            try { hata = await yanit.Content.ReadFromJsonAsync<HataDto>(); } catch (Exception) { /* gövde JSON değil */ }
            throw new BordroParametreApiHatasi(yanit.StatusCode, hata?.Mesaj
                ?? (yanit.StatusCode == HttpStatusCode.TooManyRequests ? "Çok fazla istek gönderildi. Bir dakika bekleyip yeniden deneyin."
                    : "Sunucu yanıt vermedi. Biraz sonra yeniden deneyin."), hata?.Anahtar);
        }

        private sealed record HataDto(string? Mesaj, string? Anahtar);
    }
}
