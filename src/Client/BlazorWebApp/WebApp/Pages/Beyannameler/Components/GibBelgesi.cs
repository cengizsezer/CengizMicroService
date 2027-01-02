using Microsoft.JSInterop;
using Radzen;
using WebApp.Application.Services;
using WebApp.Shared.Components;

namespace WebApp.Pages.Beyannameler.Components
{
    /// <summary>
    /// GİB'den indirilen PDF'i pencerede açar. Belge yalnız yetki denetimli uçtan okunur ve tarayıcıda geçici adrese
    /// konur; paylaşılabilir bir bağlantı üretilmez.
    /// </summary>
    public static class GibBelgesi
    {
        /// <summary>SGK'nın beyannamesi yoktur, yalnız tahakkuk fişleri vardır: o sütunda beyanname simgesi gösterilmez.</summary>
        public static bool SgkMi(string? beyannameTuru) => beyannameTuru?.Trim() is { } t && (t.StartsWith("SGK", StringComparison.OrdinalIgnoreCase) || t.StartsWith("4101", StringComparison.Ordinal));

        public static async Task AcAsync(Guid belgeId, IBeyannameIndirmeApiClient api, IJSRuntime js, DialogService pencere, NotificationService bildirim)
        {
            var (ad, icerik, hata) = await api.BelgeAsync(belgeId);
            if (icerik is null)
            {
                bildirim.Notify(NotificationSeverity.Error, "Belge açılamadı", hata, 6000);
                return;
            }

            var adres = await js.InvokeAsync<string>("pdfAdresi", icerik);
            try
            {
                await pencere.OpenAsync<PdfGoruntuleyiciDialog>(ad ?? "Belge", new Dictionary<string, object>
                {
                    { nameof(PdfGoruntuleyiciDialog.PresignedUrl), adres },
                    { nameof(PdfGoruntuleyiciDialog.Baslik), ad ?? "Belge" }
                }, PdfGoruntuleyiciDialog.PencereSecenekleri());
            }
            finally { await js.InvokeVoidAsync("pdfAdresiBirak", adres); }
        }
    }
}
