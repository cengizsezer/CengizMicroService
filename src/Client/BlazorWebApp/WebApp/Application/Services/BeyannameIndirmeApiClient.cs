using System.Net.Http.Json;
using System.Text.Json;

namespace WebApp.Application.Services
{
    // Sunucu: CatalogService Features/BeyannameIndirme/Dtolar.cs.
    public enum IndirmeDurumu { Bekliyor = 0, Calisiyor = 1, Tamamlandi = 2, Basarisiz = 3, IptalEdildi = 4 }
    public enum IndirmeFirmaDurumu { Bekliyor = 0, Calisiyor = 1, Tamam = 2, Bulunamadi = 3, Hatali = 4 }
    public record IndirmeEkrani(bool ProgramBagli, string? Makine, bool Yetkili, List<IndirmeFirmaSatiri> Firmalar, List<IndirilenBelge> Belgeler, IndirmeIsi? Is, int Sirada);
    public record IndirmeFirmaSatiri(int Id, string KisaAd, string Unvan, bool VknVar);
    public record IndirilenBelge(Guid Id, int FirmaId, string Tur, string Donem, bool Tahakkuk, DateTime YuklemeZamani, string? Not);
    public record IndirmeIsi(Guid Id, DateOnly Baslangic, DateOnly Bitis, IndirmeDurumu Durum, string? Mesaj, string BaslatanAd, DateTime OlusturmaZamani, DateTime? BitisZamani, List<IndirmeIsFirmasi> Firmalar)
    {
        public bool Acik => Durum is IndirmeDurumu.Bekliyor or IndirmeDurumu.Calisiyor;
    }
    public record IndirmeIsFirmasi(int FirmaId, IndirmeFirmaDurumu Durum, string? Not, int Indi, int Atlandi, int Hatali);

    // Sunucu: TakipBaglayici.
    public record TakipIslemi(List<Guid> BelgeIdler, string Firma, string Donem, string Tur, DateTime Yukleme, string? Engel, List<TakipHedefi> Hedefler);
    public record TakipHedefi(string Sutun, string Yapilacak, decimal? Tutar, DateOnly? Vade, string? TutarBos, string? Aciklama, List<string> Uyarilar);
    public record TakipRaporu(List<TakipIslemi> Islemler, int Kalan);

    /// <summary>Beyanname → Toplu Beyanname İndir (<c>/catalog/beyanname-indirme</c>). Her çağrı (sonuç, hata) döner.</summary>
    public interface IBeyannameIndirmeApiClient
    {
        Task<(IndirmeEkrani? Ekran, string? Hata)> EkranAsync(DateOnly baslangic, DateOnly bitis);
        Task<string?> BaslatAsync(DateOnly baslangic, DateOnly bitis, IEnumerable<int> firmaIdler);
        Task<string?> IptalAsync(Guid isId);
        Task<(string? Ad, byte[]? Icerik, string? Hata)> BelgeAsync(Guid id);
        Task<(string? Ad, byte[]? Icerik, string? Hata)> ZipAsync(IEnumerable<Guid> belgeIdler);
        /// <summary>Takip'e bağlanmamış belgeler için ne yapılacağı; yazmaz.</summary>
        Task<(TakipRaporu? Rapor, string? Hata)> TakipOnizleAsync();
        Task<(TakipRaporu? Rapor, string? Hata)> TakibeIsleAsync(IEnumerable<Guid> belgeIdler);
    }

    public class BeyannameIndirmeApiClient : IBeyannameIndirmeApiClient
    {
        private const string Kok = "/catalog/beyanname-indirme";
        private const string SunucuYok = "Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.";
        private readonly HttpClient _http;
        public BeyannameIndirmeApiClient(HttpClient http) => _http = http;

        public async Task<(IndirmeEkrani? Ekran, string? Hata)> EkranAsync(DateOnly baslangic, DateOnly bitis)
        {
            var (y, hata) = await Gonder(() => _http.GetAsync($"{Kok}?baslangic={baslangic:yyyy-MM-dd}&bitis={bitis:yyyy-MM-dd}"));
            using (y) return y is null ? (null, hata) : (await y.Content.ReadFromJsonAsync<IndirmeEkrani>(), null);
        }

        public async Task<string?> BaslatAsync(DateOnly baslangic, DateOnly bitis, IEnumerable<int> firmaIdler)
        {
            var (y, hata) = await Gonder(() => _http.PostAsJsonAsync($"{Kok}/is", new { baslangic, bitis, firmaIdler }));
            y?.Dispose();
            return hata;
        }

        public async Task<string?> IptalAsync(Guid isId)
        {
            var (y, hata) = await Gonder(() => _http.PostAsync($"{Kok}/is/{isId}/iptal", null));
            y?.Dispose();
            return hata;
        }

        public Task<(string?, byte[]?, string?)> BelgeAsync(Guid id) => Dosya(() => _http.GetAsync($"{Kok}/belge/{id}"), "beyanname.pdf");

        public Task<(string?, byte[]?, string?)> ZipAsync(IEnumerable<Guid> belgeIdler) => Dosya(() => _http.PostAsJsonAsync($"{Kok}/zip", new { belgeIdler }), "Beyannameler.zip");

        public Task<(TakipRaporu?, string?)> TakipOnizleAsync() => Rapor(() => _http.GetAsync($"{Kok}/takip"));

        public Task<(TakipRaporu?, string?)> TakibeIsleAsync(IEnumerable<Guid> belgeIdler) => Rapor(() => _http.PostAsJsonAsync($"{Kok}/takip", new { belgeIdler }));

        private static async Task<(TakipRaporu?, string?)> Rapor(Func<Task<HttpResponseMessage>> istek)
        {
            var (y, hata) = await Gonder(istek);
            using (y) return y is null ? (null, hata) : (await y.Content.ReadFromJsonAsync<TakipRaporu>(), null);
        }

        private static async Task<(string?, byte[]?, string?)> Dosya(Func<Task<HttpResponseMessage>> istek, string yedekAd)
        {
            var (y, hata) = await Gonder(istek);
            if (y is null) return (null, null, hata);
            using (y)
            {
                var c = y.Content.Headers.ContentDisposition;
                return (c?.FileNameStar ?? c?.FileName?.Trim('"') ?? yedekAd, await y.Content.ReadAsByteArrayAsync(), null);
            }
        }

        private static async Task<(HttpResponseMessage?, string?)> Gonder(Func<Task<HttpResponseMessage>> istek)
        {
            try
            {
                var y = await istek();
                if (y.IsSuccessStatusCode) return (y, null);
                using (y)
                {
                    try
                    {
                        using var j = JsonDocument.Parse(await y.Content.ReadAsStringAsync());
                        if (j.RootElement.TryGetProperty("message", out var m)) return (null, m.GetString());
                    }
                    catch (Exception e) when (e is JsonException or InvalidOperationException) { }
                    return (null, $"İşlem yapılamadı ({(int)y.StatusCode}).");
                }
            }
            catch (Exception) { return (null, SunucuYok); }
        }
    }
}
