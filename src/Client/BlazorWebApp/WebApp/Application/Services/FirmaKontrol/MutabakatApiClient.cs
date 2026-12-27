using System.Net;
using System.Net.Http.Json;
using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>Mutabakat alanı: ortak Luca muavini ve muavinli hesaplar.</summary>
    public interface IMutabakatApiClient
    {
        /// <summary>
        /// 200/400/409 yanıtlarının üçü de sonuç DTO'su döner: kaydedildi, dosya reddedildi (Hatalar), unvan onayı gerekli.
        /// Diğer hatalar istisna fırlatır.
        /// </summary>
        Task<LucaMuavinYuklemeSonucuDto> MuavinYukleAsync(int firmaId, int yil, Stream dosya, string dosyaAdi, bool unvanOnay, CancellationToken ct = default);

        /// <summary>Muavin yoksa listeler boş.</summary>
        Task<MuavinHesaplariDto> MuavinHesaplariAsync(int firmaId, int yil, CancellationToken ct = default);

        Task<BordroAyAyDto> BordroAyAyAsync(int firmaId, int yil, CancellationToken ct = default);

        Task<AylikMutabakatDto> AylikAsync(int firmaId, int yil, CancellationToken ct = default);

        /// <summary>Elle girilen tek tutarı saklar; null girişi siler. HesapKodu doluysa ekstre bakiyesi, değilse beyan tutarıdır.</summary>
        Task TutarKaydetAsync(int firmaId, int yil, int ay, GirisAlaniDto giris, decimal? tutar, bool beyaniSil = false, CancellationToken ct = default);

        /// <summary>
        /// KDV1 ve MUHSGK PDF'lerini okutur; <paramref name="kaydet"/> ise seçilenler saklanır. Sonuç dosya sırasıyla döner.
        /// Dosya adları sunucuya kimlik numarası maskelenmiş gider.
        /// </summary>
        Task<List<BeyannameSatiriDto>> BeyannameAsync(IReadOnlyList<(string Ad, byte[] Icerik)> dosyalar, IReadOnlyList<BeyannameSecimiDto> secimler, bool kaydet, CancellationToken ct = default);
    }

    public class MutabakatApiClient : IMutabakatApiClient
    {
        private const string Base = "/catalog/firma-kontrol";

        private readonly HttpClient _http;

        public MutabakatApiClient(HttpClient http) => _http = http;

        public async Task<LucaMuavinYuklemeSonucuDto> MuavinYukleAsync(
            int firmaId, int yil, Stream dosya, string dosyaAdi, bool unvanOnay, CancellationToken ct = default)
        {
            using var form = new MultipartFormDataContent();
            var icerik = new StreamContent(dosya);
            var tur = dosyaAdi.EndsWith(".xls", StringComparison.OrdinalIgnoreCase) ? FirmaKontrolApiClient.XlsTuru : FirmaKontrolApiClient.XlsxTuru;
            icerik.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(tur);
            form.Add(icerik, "file", dosyaAdi);

            var yanit = await _http.PostAsync(
                $"{Base}/{firmaId}/luca-muavini?yil={yil}&unvanOnay={(unvanOnay ? "true" : "false")}", form, ct);
            await yanit.Content.LoadIntoBufferAsync();   // önce sonuç DTO'su, olmazsa {mesaj} okunur

            if (yanit.IsSuccessStatusCode || yanit.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
            {
                var sonuc = await FirmaKontrolApiClient.OkuSessizAsync<LucaMuavinYuklemeSonucuDto>(yanit, ct);
                if (sonuc is not null && (sonuc.Kaydedildi || sonuc.UnvanOnayiGerekli || sonuc.Hatalar.Count > 0)) return sonuc;
            }
            await FirmaKontrolApiClient.MesajliHataAsync(yanit, ct);
            throw new HttpRequestException("Sunucudan beklenmeyen yanıt geldi.");
        }

        public Task<MuavinHesaplariDto> MuavinHesaplariAsync(int firmaId, int yil, CancellationToken ct = default)
            => GetAsync<MuavinHesaplariDto>($"{Base}/{firmaId}/luca-muavini/hesaplar?yil={yil}", ct);

        public Task<BordroAyAyDto> BordroAyAyAsync(int firmaId, int yil, CancellationToken ct = default)
            => GetAsync<BordroAyAyDto>($"{Base}/{firmaId}/bordro-ay-ay?yil={yil}", ct);

        public Task<AylikMutabakatDto> AylikAsync(int firmaId, int yil, CancellationToken ct = default)
            => GetAsync<AylikMutabakatDto>($"{Base}/{firmaId}/aylik-mutabakat?yil={yil}", ct);

        public async Task TutarKaydetAsync(int firmaId, int yil, int ay, GirisAlaniDto giris, decimal? tutar, bool beyaniSil = false, CancellationToken ct = default)
        {
            var yol = $"{Base}/{firmaId}/aylik-mutabakat/{ay}";
            var yanit = giris.HesapKodu is { } kod
                ? await _http.PutAsJsonAsync($"{yol}/ekstre?yil={yil}", new EkstreBakiyesiKaydetDto { HesapKodu = kod, Tutar = tutar }, ct)
                : await _http.PutAsJsonAsync($"{yol}/beyan?yil={yil}", new BeyanTutariKaydetDto { Alan = giris.Alan ?? string.Empty, Tutar = tutar, BeyaniSil = beyaniSil }, ct);
            if (!yanit.IsSuccessStatusCode) await FirmaKontrolApiClient.MesajliHataAsync(yanit, ct);
        }

        public async Task<List<BeyannameSatiriDto>> BeyannameAsync(
            IReadOnlyList<(string Ad, byte[] Icerik)> dosyalar, IReadOnlyList<BeyannameSecimiDto> secimler, bool kaydet, CancellationToken ct = default)
        {
            using var form = new MultipartFormDataContent();
            foreach (var (ad, icerik) in dosyalar)
            {
                var parca = new ByteArrayContent(icerik);
                parca.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
                form.Add(parca, "file", BeyannameSunumu.KimlikMaskele(ad));
            }
            form.Add(new StringContent(System.Text.Json.JsonSerializer.Serialize(secimler)), "secimler");

            var yanit = await _http.PostAsync($"{Base}/beyanname/{(kaydet ? "kaydet" : "oku")}", form, ct);
            if (!yanit.IsSuccessStatusCode) await FirmaKontrolApiClient.MesajliHataAsync(yanit, ct);
            return (await yanit.Content.ReadFromJsonAsync<List<BeyannameSatiriDto>>(cancellationToken: ct))!;
        }

        private async Task<T> GetAsync<T>(string yol, CancellationToken ct)
        {
            var yanit = await _http.GetAsync(yol, ct);
            if (!yanit.IsSuccessStatusCode) await FirmaKontrolApiClient.MesajliHataAsync(yanit, ct);
            return (await yanit.Content.ReadFromJsonAsync<T>(cancellationToken: ct))!;
        }
    }
}
