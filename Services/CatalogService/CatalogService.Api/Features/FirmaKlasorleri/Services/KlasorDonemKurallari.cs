using System.Globalization;
using CatalogService.Api.Features.FirmaKlasorleri.Domain;
using CatalogService.Api.Features.FirmaKlasorleri.Dtos;

namespace CatalogService.Api.Features.FirmaKlasorleri.Services
{
    /// <summary>Dönem Klasörleri'nin saf kuralları: varsayılan yıl, dönem listesi, yol ve klasör adı denetimi.</summary>
    public static class KlasorDonemKurallari
    {
        public const string GeciciVergiKodu = "0033";

        /// <summary>Kurumlar Nisan sonunda verildiği için Nisan'a kadar önceki yılın klasörlerinde çalışılır.</summary>
        public static int VarsayilanYil(DateTime bugun) => bugun.Month <= 4 ? bugun.Year - 1 : bugun.Year;

        public static bool DonemGecerli(KlasorTuru tur, int? donem) => tur switch
        {
            KlasorTuru.Gecici => donem is >= 1 and <= 4,
            KlasorTuru.Kurumlar => donem is null,
            _ => false
        };

        /// <param name="geciciSonGun">Çeyrek no → son gün (Vergi Takvimi 0033).</param>
        /// <param name="kurumlarSonGun">Vergi Takvimi 0010.</param>
        public static List<KlasorDonemiDto> Donemler(IReadOnlyDictionary<int, DateTime> geciciSonGun,
                                                     DateTime? kurumlarSonGun, DateTime bugun)
        {
            var liste = new List<KlasorDonemiDto>();
            for (var q = 1; q <= 3; q++)
                liste.Add(Takvimli(KlasorTuru.Gecici, q, $"Q{q}", geciciSonGun.TryGetValue(q, out var g) ? g : null, bugun));

            // 4. dönemin beyannamesi yok; klasörler Şubat'taki yıl sonu çalışması için. Takvime bakılmaz.
            liste.Add(new KlasorDonemiDto
            {
                Tur = KlasorTuru.Gecici,
                Donem = 4,
                Etiket = "Q4 · yıl sonu (beyan yok)",
                SonGunMetni = "Şubat"
            });

            liste.Add(Takvimli(KlasorTuru.Kurumlar, null, "Kurumlar", kurumlarSonGun, bugun));
            return liste;
        }

        private static KlasorDonemiDto Takvimli(KlasorTuru tur, int? donem, string etiket, DateTime? sonGun, DateTime bugun) => new()
        {
            Tur = tur,
            Donem = donem,
            Etiket = etiket,
            SonGun = sonGun?.Date,
            KalanGun = sonGun is null ? null : (sonGun.Value.Date - bugun.Date).Days,
            SonGunMetni = sonGun?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "Takvimde yok"
        };

        /// <summary>Klasör adı EN SON yerleştirilir: adın içinde "{Yil}" geçse bile doldurulmaz.</summary>
        public static string GoreliYol(FirmaKlasorleriAyarlari ayar, string klasorAdi, int yil, KlasorTuru tur, int? donem)
            => (tur == KlasorTuru.Gecici ? ayar.GeciciYolu : ayar.KurumlarYolu)
                .Replace("{Yil}", yil.ToString(CultureInfo.InvariantCulture))
                .Replace("{Donem}", donem?.ToString(CultureInfo.InvariantCulture) ?? string.Empty)
                .Replace("{KlasorAdi}", klasorAdi)
                .Trim('\\');

        /// <summary>
        /// Windows'ta geçerli, TEK düzeyli bir klasör adı mı? Ad yola girdiği için "\", "/" ve ".." kabul edilmez.
        /// </summary>
        /// <returns>Sorun varsa kullanıcıya gösterilecek mesaj, yoksa <c>null</c>.</returns>
        public static string? KlasorAdiSorunu(string ad)
        {
            if (ad.Length > 100) return "Klasör adı en fazla 100 karakter olabilir.";
            if (ad.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0 || ad.Any(char.IsControl))
                return "Klasör adında \\ / : * ? \" < > | karakterleri kullanılamaz.";
            if (ad.EndsWith('.')) return "Klasör adı nokta ile bitemez.";
            return null;
        }
    }
}
