using WebApp.Domain.Models.FirmaKontrol;

namespace WebApp.Application.Services.Analiz
{
    /// <summary>
    /// Ana hesabın bakiyesi doğal yönünün tersinde mi (ör. 120 alacak, 320 borç bakiyeli).
    /// Düzenleyici hesaplar (257, 501, 580 …) zaten ters yönde çalışır; hiç işaretlenmez.
    /// </summary>
    public static class TersBakiye
    {
        /// <summary>Hesap planında adında "(-)" taşımayan düzenleyici hesap: Geçmiş Yıllar Zararları.</summary>
        private const string GecmisYilZararlari = "580";

        /// <summary>Bilançoda düzenleyici hesap mı. Gelir tablosunda "(-)" gider demektir, orada kullanılmaz.</summary>
        public static bool DuzenleyiciMi(string? kod, string? ad) =>
            kod == GecmisYilZararlari || GiderGrubuMu(ad);

        /// <summary>Gelir tablosu grubu gider/indirim grubu mu ("D-SATIŞLARIN MALİYETİ (-)").</summary>
        public static bool GiderGrubuMu(string? grupAdi) => grupAdi?.Contains("(-)") == true;

        /// <param name="ham">Borç-pozitif ham bakiye (borç − alacak).</param>
        public static bool Bilanco(string? kod, string? ad, MaliTabloBolumu bolum, decimal ham) =>
            !DuzenleyiciMi(kod, ad) && (bolum == MaliTabloBolumu.Aktif ? ham < 0m : ham > 0m);

        /// <param name="ham">Borç-pozitif ham bakiye (borç − alacak).</param>
        public static bool GelirTablosu(string? grupAdi, decimal ham) =>
            GiderGrubuMu(grupAdi) ? ham < 0m : ham > 0m;
    }
}
