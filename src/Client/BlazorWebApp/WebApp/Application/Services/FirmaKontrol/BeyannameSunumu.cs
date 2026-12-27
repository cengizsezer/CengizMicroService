using System.Text.RegularExpressions;
using WebApp.Shared.Dto.FirmaKontrol;

namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>Beyanname penceresinin metin ve seçim kuralları.</summary>
    public static class BeyannameSunumu
    {
        private static readonly Regex OnBirHane = new(@"(?<!\d)\d{9}(\d{2})(?!\d)");

        /// <summary>Dosya adındaki TCKN (11 hane) sunucuya ve ekrana yalnız son iki hanesiyle gider.</summary>
        public static string KimlikMaskele(string ad) => OnBirHane.Replace(ad, "*********$1");

        public static string DurumMetni(BeyannameDurumu d) => d switch
        {
            BeyannameDurumu.Hazir => "Kaydedilebilir",
            BeyannameDurumu.KayitVar => "Bu ay için kayıt var",
            BeyannameDurumu.FirmaSec => "Firma bulunamadı",
            BeyannameDurumu.OnayGerekli => "Firma onayı gerekli",
            BeyannameDurumu.ZatenKayitli => "Zaten kayıtlı",
            BeyannameDurumu.AyniDosya => "Aynı dosya",
            BeyannameDurumu.Desteklenmiyor => "KDV1 ya da MUHSGK değil",
            BeyannameDurumu.EkBeyan => "Ek beyan desteklenmiyor",
            BeyannameDurumu.Kaydedildi => "✓ Kaydedildi",
            _ => "Kaydedilemez"
        };

        public static string DurumSinifi(BeyannameDurumu d) => d switch
        {
            BeyannameDurumu.Hazir or BeyannameDurumu.Kaydedildi => "mt-kdv-iyi",
            BeyannameDurumu.KayitVar or BeyannameDurumu.FirmaSec or BeyannameDurumu.OnayGerekli => "mt-kdv-uyari",
            BeyannameDurumu.ZatenKayitli or BeyannameDurumu.AyniDosya => "mt-soluk",
            _ => "mt-kdv-kotu"
        };

        /// <summary>Listede tür başına ayrı tablo: sütunları farklıdır.</summary>
        public static string TurAdi(BeyannameTuru t) => t switch
        {
            BeyannameTuru.Kdv1 => "KDV1",
            BeyannameTuru.Muhsgk => "MUHSGK",
            _ => "Okunamayan ya da desteklenmeyen"
        };

        /// <summary>Seçim kutusunun yazısı. MUHSGK'da ikinci belge düzeltme mi ek beyan mı bilinemez; kullanıcı açıkça söyler.</summary>
        public static string? SecimMetni(BeyannameSatiriDto s) =>
            s.YerineGecerGerekli ? "Bu belge öncekinin yerine geçer" : s.Durum == BeyannameDurumu.KayitVar ? "Üzerine yaz" : null;

        public static bool EkBeyanSorulur(BeyannameSatiriDto s) => s.Durum == BeyannameDurumu.EkBeyan || (s.YerineGecerGerekli && Secilebilir(s));

        public static bool Secilebilir(BeyannameSatiriDto s) => s.Durum is BeyannameDurumu.Hazir or BeyannameDurumu.KayitVar;

        /// <summary>
        /// Yeni okuma sonucuna göre seçimler. Kayıt bulunan ay hiçbir zaman kendiliğinden seçilmez. Durumu, firması ve
        /// karşısındaki kayıt değişmeyen satırda kullanıcının kararı korunur.
        /// </summary>
        public static void SecimleriYenile(IReadOnlyList<BeyannameSatiriDto> onceki, IReadOnlyList<BeyannameSatiriDto> yeni, IReadOnlyList<BeyannameSecimiDto> secimler)
        {
            foreach (var s in yeni)
            {
                var secim = secimler[s.Sira];
                var eski = onceki.FirstOrDefault(o => o.Sira == s.Sira);
                if (eski is not null && (eski.Durum, eski.FirmaId, eski.Onerilen, eski.Mevcut?.Damga) == (s.Durum, s.FirmaId, s.Onerilen, s.Mevcut?.Damga)
                    && eski.YerineGecerGerekli == s.YerineGecerGerekli) continue;
                secim.Kaydet = s.Durum == BeyannameDurumu.Hazir && s.Onerilen && !s.YerineGecerGerekli;
                (secim.UzerineYazDamgasi, secim.YerineGecer) = (null, false);
            }
        }

        /// <summary>Aynı firma, tür ve ay için yalnız bir belge seçili kalır.</summary>
        public static void Sec(BeyannameSatiriDto satir, bool secili, IReadOnlyList<BeyannameSatiriDto> satirlar, IReadOnlyList<BeyannameSecimiDto> secimler)
        {
            if (secili)
                foreach (var o in satirlar.Where(o => (o.Tur, o.FirmaId, o.Yil, o.Ay) == (satir.Tur, satir.FirmaId, satir.Yil, satir.Ay)))
                    (secimler[o.Sira].Kaydet, secimler[o.Sira].UzerineYazDamgasi, secimler[o.Sira].YerineGecer) = (false, null, false);
            secimler[satir.Sira].Kaydet = secili;
            secimler[satir.Sira].UzerineYazDamgasi = secili ? satir.Mevcut?.Damga : null;
            secimler[satir.Sira].YerineGecer = secili && satir.YerineGecerGerekli;
        }
    }
}
