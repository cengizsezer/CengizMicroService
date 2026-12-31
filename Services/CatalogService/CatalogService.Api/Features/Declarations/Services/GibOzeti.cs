using System.Globalization;
using CatalogService.Api.Features.BeyannameIndirme;
using CatalogService.Api.Features.Declarations.Dtos;
using CatalogService.Api.Features.Declarations.Entities;

namespace CatalogService.Api.Features.Declarations.Services
{
    /// <param name="Tutar">Geçerli tahakkukların toplamı; biri bile eksikse null.</param>
    /// <param name="BosNedeni">Tutar null ise ekranda onun yerinde duran yazı.</param>
    /// <param name="Aciklama">Fişin kod dökümü ya da okunamama nedeni.</param>
    public sealed record GibDurumu(decimal? Tutar, DateOnly? Vade, string? BosNedeni, string? Aciklama, IReadOnlyCollection<TakipBelgesi> Gecerli);

    /// <summary>
    /// Bir Takip kaydına bağlı GİB belgelerinden geçerli olanlar, tutar, vade ve uyarılar. Tek yer: Takip, Özet,
    /// belge penceresi ve yazma (<c>TakipBaglayici</c>) buradan beslenir.
    ///
    /// Aynı tür ve şubede en son yüklenen beyanname geçerlidir, öncekiler geçmiştir. Ayrı şubelerin beyannameleri
    /// birbirinin düzeltmesi değildir; tutarları toplanır.
    /// </summary>
    public static class GibOzeti
    {
        public const string Okunamadi = "tutar okunamadı";
        public const string Tutmuyor = "tutar tutmuyor";
        public const string Gelmedi = "tahakkuk gelmedi";
        private static readonly CultureInfo Tr = new("tr-TR");

        /// <summary>Program anahtarı <c>Tur|Donem|Sube|Yukleme|B/T</c>: ilk dördü beyannameyi, sonuncusu belgeyi ayırır.</summary>
        public static (string Beyan, string Sube) Parcala(IndirilenBelge b)
        {
            var p = b.Anahtar.Split('|');
            return p.Length == 5
                ? (string.Join('|', p[..4]), p[2])
                : ($"{b.Tur}|{b.Donem}|{b.YuklemeZamani:yyyyMMddHHmmss}", "");
        }

        /// <summary>Belgeleri (Belge) yüklenmiş bağlar beklenir. Bağ yoksa null: kayıt tamamen elle.</summary>
        public static GibDurumu? Hesapla(IReadOnlyCollection<TakipBelgesi>? baglar)
        {
            if (baglar is null || baglar.Count == 0) return null;
            var sonlar = baglar
                .GroupBy(x => (x.Belge!.Tur, Parcala(x.Belge).Sube))
                .Select(g => g.GroupBy(x => Parcala(x.Belge!).Beyan).OrderByDescending(b => b.Max(x => x.Belge!.YuklemeZamani)).First().ToList())
                .ToList();
            var fisler = sonlar.Select(b => b.FirstOrDefault(x => x.Belge!.Tahakkuk)).ToList();
            var tam = fisler.All(f => f?.Tutar is not null);
            var aciklama = string.Join(" ", fisler.Select(f => f?.Aciklama).Where(a => !string.IsNullOrWhiteSpace(a)).Distinct());
            return new(
                tam ? fisler.Sum(f => f!.Tutar!.Value) : null,
                fisler.All(f => f?.Vade is not null) ? fisler.Min(f => f!.Vade!.Value) : null,
                tam ? null : fisler.Any(f => f?.Aciklama?.Contains(TahakkukOkuyucu.ToplamTutmuyor) == true) ? Tutmuyor : fisler.Any(f => f is not null && f.Tutar is null) ? Okunamadi : Gelmedi,
                aciklama.Length == 0 ? null : aciklama,
                sonlar.SelectMany(x => x).ToList());
        }

        /// <summary>Kayıttaki değer GİB'dekinden farklıysa. Kayıt değiştirilmez, yalnız söylenir.</summary>
        public static List<string> Uyarilar(Declaration d, GibDurumu? g)
        {
            var u = new List<string>();
            if (g?.Tutar is { } t && d.TutarKaynagi != AlanKaynagi.Bos && t != d.Amount) u.Add($"Tahakkukta tutar {Para(t)}, kayıtta {Para(d.Amount)}.");
            if (g?.Vade is { } v && d.VadeKaynagi != AlanKaynagi.Bos && v != DateOnly.FromDateTime(d.DueDate)) u.Add($"Tahakkukta vade {v:dd.MM.yyyy}, kayıtta {d.DueDate:dd.MM.yyyy}.");
            return u;
        }

        public static string Para(decimal t) => t.ToString("N2", Tr) + " ₺";

        /// <summary>Takip ve Özet'in ortak kayıt dönüşümü.</summary>
        public static DeclarationDto Dto(Declaration d, IReadOnlyCollection<TakipBelgesi>? baglar)
        {
            var g = Hesapla(baglar);
            return new()
            {
                Id = d.Id,
                CustomerCompanyId = d.CustomerCompanyId,
                FirmaId = d.FirmaId,
                TenantNo = d.TenantNo,
                CompanyName = d.CompanyName,
                DeclarationType = d.DeclarationType,
                Year = d.Year,
                Month = d.Month,
                Amount = d.Amount,
                DueDate = d.DueDate,
                DeclarationStatus = d.DeclarationStatus,
                PaymentStatus = d.PaymentStatus,
                PaymentDate = d.PaymentDate,
                Note = d.Note,
                GibBagli = g is not null,
                TutarBos = d.TutarKaynagi == AlanKaynagi.Bos ? g?.BosNedeni ?? Okunamadi : null,
                VadeBos = d.VadeKaynagi == AlanKaynagi.Bos,
                GibAciklama = g?.Aciklama,
                GibUyarilari = Uyarilar(d, g)
            };
        }
    }
}
