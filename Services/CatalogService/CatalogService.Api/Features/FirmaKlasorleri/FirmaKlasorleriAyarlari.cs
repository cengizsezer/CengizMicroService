namespace CatalogService.Api.Features.FirmaKlasorleri
{
    /// <summary>
    /// Dönem Klasörleri ayarı — <c>Configurations/appsettings.json</c> → <c>FirmaKlasorleri</c>. Klasör adları ve yol
    /// şablonları kodda YOK; yol yanlış çıkarsa yalnız ayar değişir. Listelerin varsayılanı bilerek boş: ayar bağlayıcı
    /// listeye ekler, koddaki varsayılan ayardakiyle birleşirdi. Aynı sebeple ortam dosyalarına kopyalanmaz.
    /// </summary>
    public class FirmaKlasorleriAyarlari
    {
        public const string Bolum = "FirmaKlasorleri";

        /// <summary>Yalnız GÖSTERİM için ("Z:\ORNEK KOK"): tarayıcı seçilen kökün tam yolunu vermez.</summary>
        public string KokYolu { get; set; } = string.Empty;

        /// <summary>Köke göreli; yer tutucular <c>{KlasorAdi}</c>, <c>{Yil}</c>, <c>{Donem}</c>.</summary>
        public string GeciciYolu { get; set; } = string.Empty;

        /// <summary>Köke göreli; yer tutucular <c>{KlasorAdi}</c>, <c>{Yil}</c>.</summary>
        public string KurumlarYolu { get; set; } = string.Empty;

        /// <summary>Dönem klasörünün altındaki klasörler, birebir bu adlarla ve bu sırayla.</summary>
        public List<string> AltKlasorler { get; set; } = new();

        /// <summary>Dosya sayılmayan adlar (büyük/küçük harf ayırmadan).</summary>
        public List<string> SayilmayanDosyalar { get; set; } = new();

        /// <summary>Bu öneklerle başlayan dosyalar sayılmaz (Office geçici dosyası "~$").</summary>
        public List<string> SayilmayanOnEkler { get; set; } = new();
    }
}
