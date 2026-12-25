namespace WebApp.Application.Services.FirmaKontrol
{
    /// <summary>Hesap Dönemi seçicilerinin ortak listesi (Firma Kontrol detayı ve Bordro Mutabakatı).</summary>
    public static class HesapDonemleri
    {
        /// <summary>Beş geçmiş yıl, içinde bulunulan yıl ve gelecek yıl (erken kapanış / devir için); yeniden eskiye.</summary>
        public static readonly IReadOnlyList<int> Yillar =
            Enumerable.Range(DateTime.Now.Year - 5, 7).Reverse().ToList();
    }
}
