using Microsoft.JSInterop;
using WebApp.Shared.Dto.FirmaKlasorleri;

namespace WebApp.Pages.FirmaKlasorleri
{
    /// <summary><c>wwwroot/js/firmaKlasorleri.js</c>'in C# yüzü. Beklenen hatalar istisna değil <see cref="KlasorSonucu.Hata"/> ile gelir.</summary>
    public sealed class KlasorErisimi
    {
        private const string Js = "firmaKlasorleri";
        private readonly IJSRuntime _js;

        public KlasorErisimi(IJSRuntime js) => _js = js;

        public ValueTask<KokDurumu> DurumAsync() => _js.InvokeAsync<KokDurumu>($"{Js}.durum");
        public ValueTask<KlasorSonucu> KokSecAsync() => _js.InvokeAsync<KlasorSonucu>($"{Js}.kokSec");
        public ValueTask<KlasorSonucu> YenidenBaglanAsync() => _js.InvokeAsync<KlasorSonucu>($"{Js}.yenidenBaglan");

        public ValueTask<TaramaSonucu> TaraAsync(string goreliYol, KlasorAyarlariDto ayar)
            => _js.InvokeAsync<TaramaSonucu>($"{Js}.tara", goreliYol, ayar.AltKlasorler, ayar.SayilmayanDosyalar, ayar.SayilmayanOnEkler);

        public ValueTask<KlasorPlani> PlanlaAsync(string goreliYol, KlasorAyarlariDto ayar)
            => _js.InvokeAsync<KlasorPlani>($"{Js}.planla", goreliYol, ayar.AltKlasorler);

        public ValueTask<OlusturmaSonucu> OlusturAsync(List<string> yollar)
            => _js.InvokeAsync<OlusturmaSonucu>($"{Js}.olustur", yollar);
    }

    public class KlasorSonucu
    {
        /// <summary>JS'teki hata kodu; boş = sorun yok.</summary>
        public string? Hata { get; set; }
        public string? Mesaj { get; set; }

        /// <summary>Sorun firmada değil köktedir: sıradaki firmaları denemek boşuna.</summary>
        public bool KokSorunu => Hata is "kokYok" or "izin";
    }

    public sealed class KokDurumu : KlasorSonucu
    {
        public bool Destek { get; set; }
        public string? KokAdi { get; set; }
        public bool Izin { get; set; }
    }

    public sealed class TaramaSonucu : KlasorSonucu
    {
        public List<KlasorDurumuDto> Klasorler { get; set; } = new();
    }

    public sealed class KlasorPlani : KlasorSonucu
    {
        /// <summary>Köke göreli yollar, oluşturma sırasıyla.</summary>
        public List<string> Olusacak { get; set; } = new();
        public List<BenzerKlasor> Benzerler { get; set; } = new();
    }

    /// <summary>Aranan klasör yok ama yanında yalnız yazımı farklı bir klasör var.</summary>
    public sealed class BenzerKlasor
    {
        public string Yol { get; set; } = string.Empty;
        public string Mevcut { get; set; } = string.Empty;
    }

    public sealed class OlusturmaSonucu : KlasorSonucu
    {
        public List<string> Olusan { get; set; } = new();
    }
}
