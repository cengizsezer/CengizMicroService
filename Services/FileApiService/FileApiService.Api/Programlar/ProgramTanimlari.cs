namespace FileApiService.Api.Programlar
{
    /// <param name="Kod">Adreste ve depolama yolunda kullanılır; sonradan değişmez.</param>
    /// <param name="ExeAdi">ZIP'in kökünde bulunması gereken program; dosya adı da bununla başlar.</param>
    public sealed record ProgramTanimi(string Kod, string Ad, string Aciklama, string ExeAdi, IReadOnlyList<string> Adimlar);

    /// <summary>Gerekli Programlar sayfasının listesi. Yeni program eklemek için buraya bir satır yeterli.</summary>
    public static class ProgramTanimlari
    {
        public static readonly IReadOnlyList<ProgramTanimi> Hepsi = new[]
        {
            new ProgramTanimi("beyanname-indirici", "Beyanname İndirici",
                "Toplu Beyanname İndir sayfasından verilen işleri ofis bilgisayarında çalıştırır: beyanname, tahakkuk ve SGK fişlerini indirip siteye yükler.",
                "BeyannameIndirici.exe",
                new[]
                {
                    "ZIP dosyasını indirin, sağ tıklayıp \"Tümünü ayıkla\" deyin. ZIP'in içinden çalıştırmayın.",
                    "BeyannameIndirici.exe dosyasına çift tıklayın. Windows uyarırsa \"Ek bilgi\" ve \"Yine de çalıştır\" deyin.",
                    "İlk açılışta sorulan BKS bilgilerini ve site anahtarını girin. Anahtarı yönetici Ayarlar > Ajanlar sayfasında üretir (tür: Beyanname).",
                    "Pencereyi açık bırakın ve Toplu Beyanname İndir sayfasından işi başlatın."
                })
        };

        public static ProgramTanimi? Bul(string kod) => Hepsi.FirstOrDefault(p => p.Kod == kod);
    }
}
