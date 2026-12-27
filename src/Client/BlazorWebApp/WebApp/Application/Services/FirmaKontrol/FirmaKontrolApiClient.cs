using System.Net.Http.Json;
using WebApp.Application.Services.Yonetim; // ApiErrorParser
using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.Application.Services.FirmaKontrol
{
    public class FirmaKontrolApiClient : IFirmaKontrolApiClient
    {
        private const string Base = "/catalog/firma-kontrol";

        private readonly HttpClient _httpClient;

        public FirmaKontrolApiClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<FirmaKontrolMaddeDto>> GetMaddelerAsync(int firmaId, CancellationToken ct = default)
        {
            var response = await _httpClient.GetAsync($"{Base}/{firmaId}/maddeler", ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<List<FirmaKontrolMaddeDto>>(cancellationToken: ct)
                   ?? new List<FirmaKontrolMaddeDto>();
        }

        public async Task UpsertMaddeAsync(int firmaId, FirmaKontrolMaddeUpsertDto dto, CancellationToken ct = default)
        {
            var response = await _httpClient.PutAsJsonAsync($"{Base}/{firmaId}/maddeler", dto, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);
        }

        public async Task<FirmaKontrolMaddeDto> AddOzelAsync(int firmaId, OzelMaddeCreateDto dto, CancellationToken ct = default)
        {
            var response = await _httpClient.PostAsJsonAsync($"{Base}/{firmaId}/maddeler/ozel", dto, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return (await response.Content.ReadFromJsonAsync<FirmaKontrolMaddeDto>(cancellationToken: ct))!;
        }

        public async Task<FirmaKontrolMaddeDto> UpdateOzelAsync(int firmaId, long id, OzelMaddeUpdateDto dto, CancellationToken ct = default)
        {
            var response = await _httpClient.PutAsJsonAsync($"{Base}/{firmaId}/maddeler/ozel/{id}", dto, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return (await response.Content.ReadFromJsonAsync<FirmaKontrolMaddeDto>(cancellationToken: ct))!;
        }

        public async Task DeleteOzelAsync(int firmaId, long id, CancellationToken ct = default)
        {
            var response = await _httpClient.DeleteAsync($"{Base}/{firmaId}/maddeler/ozel/{id}", ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);
        }

        // ── Ham mizan ───────────────────────────────────────────────────────

        public async Task<List<FirmaKontrolMizanSatirDto>> GetMizanAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var response = await _httpClient.GetAsync($"{Base}/{firmaId}/mizan?yil={yil}", ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<List<FirmaKontrolMizanSatirDto>>(cancellationToken: ct)
                   ?? new List<FirmaKontrolMizanSatirDto>();
        }

        public async Task<List<FirmaKontrolMizanAgacDto>> GetMizanAgacAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var response = await _httpClient.GetAsync($"{Base}/{firmaId}/mizan/agac?yil={yil}", ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<List<FirmaKontrolMizanAgacDto>>(cancellationToken: ct)
                   ?? new List<FirmaKontrolMizanAgacDto>();
        }

        public async Task SaveMizanAsync(int firmaId, MizanKaydetRequest req, CancellationToken ct = default)
        {
            var response = await _httpClient.PostAsJsonAsync($"{Base}/{firmaId}/mizan", req, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);
        }

        public async Task DeleteMizanAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var response = await _httpClient.DeleteAsync($"{Base}/{firmaId}/mizan?yil={yil}", ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);
        }

        // ── Mizan hesap notları ─────────────────────────────────────────────

        public async Task<List<MizanNotuDto>> GetMizanNotlariAsync(int firmaId, int? yil, CancellationToken ct = default)
        {
            var url = yil.HasValue
                ? $"{Base}/{firmaId}/mizan-notlari?yil={yil.Value}"
                : $"{Base}/{firmaId}/mizan-notlari";

            var response = await _httpClient.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<List<MizanNotuDto>>(cancellationToken: ct)
                   ?? new List<MizanNotuDto>();
        }

        public async Task<MizanNotuDto> UpsertMizanNotuAsync(int firmaId, MizanNotuUpsertDto dto, CancellationToken ct = default)
        {
            var response = await _httpClient.PutAsJsonAsync($"{Base}/{firmaId}/mizan-notlari", dto, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return (await response.Content.ReadFromJsonAsync<MizanNotuDto>(cancellationToken: ct))!;
        }

        public async Task<MizanNotuDto> GuncelleMizanNotuAsync(int firmaId, long id, MizanNotuGuncelleDto dto, CancellationToken ct = default)
        {
            var response = await _httpClient.PutAsJsonAsync($"{Base}/{firmaId}/mizan-notlari/{id}", dto, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return (await response.Content.ReadFromJsonAsync<MizanNotuDto>(cancellationToken: ct))!;
        }

        public async Task<MizanNotuDto> SnapshotYenileAsync(int firmaId, long id, CancellationToken ct = default)
        {
            var response = await _httpClient.PostAsync($"{Base}/{firmaId}/mizan-notlari/{id}/snapshot-yenile", null, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return (await response.Content.ReadFromJsonAsync<MizanNotuDto>(cancellationToken: ct))!;
        }

        public async Task DeleteMizanNotuAsync(int firmaId, long id, CancellationToken ct = default)
        {
            var response = await _httpClient.DeleteAsync($"{Base}/{firmaId}/mizan-notlari/{id}", ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);
        }

        public async Task<List<MizanNotuDto>> GetDevirAdaylariAsync(int firmaId, int kaynakYil, int hedefYil, CancellationToken ct = default)
        {
            var response = await _httpClient.GetAsync(
                $"{Base}/{firmaId}/mizan-notlari/devir-adaylari?kaynakYil={kaynakYil}&hedefYil={hedefYil}", ct);

            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<List<MizanNotuDto>>(cancellationToken: ct)
                   ?? new List<MizanNotuDto>();
        }

        public async Task<List<MizanNotuDto>> DevretMizanNotlariAsync(int firmaId, MizanNotuDevirRequest req, CancellationToken ct = default)
        {
            var response = await _httpClient.PostAsJsonAsync($"{Base}/{firmaId}/mizan-notlari/devir", req, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<List<MizanNotuDto>>(cancellationToken: ct)
                   ?? new List<MizanNotuDto>();
        }

        // ── Vergi paneli girdileri ──────────────────────────────────────────

        public async Task<FirmaKontrolVergiDto?> GetVergiAsync(int firmaId, int donem, int yil, CancellationToken ct = default)
        {
            var response = await _httpClient.GetAsync($"{Base}/{firmaId}/vergi?donem={donem}&yil={yil}", ct);

            // 204 = firma için kayıt yok → null döndür.
            if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
                return null;

            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<FirmaKontrolVergiDto>(cancellationToken: ct);
        }

        public async Task SaveVergiAsync(int firmaId, FirmaKontrolVergiDto dto, CancellationToken ct = default)
        {
            var response = await _httpClient.PostAsJsonAsync($"{Base}/{firmaId}/vergi", dto, ct);
            if (!response.IsSuccessStatusCode)
                await ApiErrorParser.ThrowAsync(response, ct);
        }

        // ── Bordro Mutabakatı ───────────────────────────────────────────────

        internal const string XlsxTuru = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        internal const string XlsTuru = "application/vnd.ms-excel";

        public async Task<BordroIcmalYuklemeSonucuDto> YukleBordroIcmalAsync(
            int firmaId, int yil, IReadOnlyList<BordroYuklenecekDosya> dosyalar, CancellationToken ct = default)
        {
            using var form = new MultipartFormDataContent();
            foreach (var d in dosyalar)
            {
                var dosya = new StreamContent(d.Icerik);
                var tur = d.Ad.EndsWith(".xls", StringComparison.OrdinalIgnoreCase) ? XlsTuru : XlsxTuru;
                dosya.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(tur);
                form.Add(dosya, "file", d.Ad); // aynı alan adı tekrarlanır; sunucu hepsini alır
            }

            var response = await _httpClient.PostAsync($"{Base}/{firmaId}/bordro-icmal?yil={yil}", form, ct);

            // Gövde iki kez okunabilir olsun (önce sonuç DTO'su, olmazsa {mesaj}).
            await response.Content.LoadIntoBufferAsync();

            // 400 ayrıştırma hatasında gövde aynı sonuç şeklidir; ekran hataları listeler.
            if (response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.BadRequest)
            {
                var sonuc = await OkuSessizAsync<BordroIcmalYuklemeSonucuDto>(response, ct);
                if (sonuc is not null && (response.IsSuccessStatusCode || sonuc.Hatalar.Count > 0))
                    return sonuc;
            }

            await MesajliHataAsync(response, ct);
            return null!; // ulaşılmaz
        }

        public async Task<BordroIcmalDto> GetBordroIcmalAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var response = await _httpClient.GetAsync($"{Base}/{firmaId}/bordro-icmal?yil={yil}", ct);
            if (!response.IsSuccessStatusCode)
                await MesajliHataAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<BordroIcmalDto>(cancellationToken: ct)
                   ?? new BordroIcmalDto { Yil = yil };
        }

        public async Task DeleteBordroIcmalAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var response = await _httpClient.DeleteAsync($"{Base}/{firmaId}/bordro-icmal?yil={yil}", ct);
            if (!response.IsSuccessStatusCode)
                await MesajliHataAsync(response, ct);
        }

        public async Task DeleteBordroIcmalAyiAsync(int firmaId, int yil, int ay, CancellationToken ct = default)
        {
            var response = await _httpClient.DeleteAsync($"{Base}/{firmaId}/bordro-icmal/{ay}?yil={yil}", ct);
            if (!response.IsSuccessStatusCode)
                await MesajliHataAsync(response, ct);
        }

        public async Task<BordroIcmalDto> BordroYokIsaretleAsync(int firmaId, int yil, int ay, CancellationToken ct = default)
        {
            var response = await _httpClient.PostAsync($"{Base}/{firmaId}/bordro-icmal/{ay}/bos?yil={yil}", null, ct);
            if (!response.IsSuccessStatusCode)
                await MesajliHataAsync(response, ct);

            return await response.Content.ReadFromJsonAsync<BordroIcmalDto>(cancellationToken: ct)
                   ?? new BordroIcmalDto { Yil = yil };
        }

        public async Task<BordroHesapEslemesiDto> GetBordroEslemesiAsync(int firmaId, CancellationToken ct = default)
        {
            var response = await _httpClient.GetAsync($"{Base}/{firmaId}/bordro-eslemesi", ct);
            if (!response.IsSuccessStatusCode)
                await MesajliHataAsync(response, ct);

            return (await response.Content.ReadFromJsonAsync<BordroHesapEslemesiDto>(cancellationToken: ct))!;
        }

        public async Task<BordroHesapEslemesiDto> SaveBordroEslemesiAsync(
            int firmaId, BordroHesapEslemesiDto dto, CancellationToken ct = default)
        {
            var response = await _httpClient.PutAsJsonAsync($"{Base}/{firmaId}/bordro-eslemesi", dto, ct);
            if (!response.IsSuccessStatusCode)
                await MesajliHataAsync(response, ct);

            return (await response.Content.ReadFromJsonAsync<BordroHesapEslemesiDto>(cancellationToken: ct))!;
        }

        public async Task<BordroMutabakatDto> GetBordroMutabakatAsync(
            int firmaId, int yil, int? ay, bool maasOdendi, CancellationToken ct = default)
        {
            var url = $"{Base}/{firmaId}/bordro-mutabakat?yil={yil}&maasOdendi={(maasOdendi ? "true" : "false")}";
            if (ay is { } a) url += $"&ay={a}";

            var response = await _httpClient.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                await MesajliHataAsync(response, ct);

            return (await response.Content.ReadFromJsonAsync<BordroMutabakatDto>(cancellationToken: ct))!;
        }

        internal static async Task<T?> OkuSessizAsync<T>(HttpResponseMessage response, CancellationToken ct) where T : class
        {
            try { return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct); }
            catch (System.Text.Json.JsonException) { return null; }
            catch (NotSupportedException) { return null; }
        }

        /// <summary>
        /// FirmaKontrol uçları hata metnini <c>mesaj</c> alanında döner; ortak ApiErrorParser
        /// yalnız <c>message</c>/<c>title</c> okuduğu için önce <c>mesaj</c> denenir.
        /// </summary>
        internal static async Task MesajliHataAsync(HttpResponseMessage response, CancellationToken ct)
        {
            string? mesaj = null;
            try
            {
                var govde = await response.Content.ReadAsStringAsync(ct);
                if (!string.IsNullOrWhiteSpace(govde))
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(govde);
                    if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object &&
                        doc.RootElement.TryGetProperty("mesaj", out var m) &&
                        m.ValueKind == System.Text.Json.JsonValueKind.String)
                        mesaj = m.GetString();
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // gövde JSON değil: ortak ayrıştırıcıya düş
            }

            if (!string.IsNullOrWhiteSpace(mesaj))
                throw new WebApp.Application.Services.Yonetim.ApiClientException(response.StatusCode, mesaj);

            await ApiErrorParser.ThrowAsync(response, ct);
        }
    }
}
