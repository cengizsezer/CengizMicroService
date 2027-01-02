namespace WebApp.Pages.Hesaplamalar.Bordro.Model
{
    // Sunucudaki Features/Payroll/Parametreler/BordroParametreDtos.cs karşılığı.

    public enum BordroParametreBirimi { Tutar = 0, Oran = 1, Puan = 2, Kat = 3, VarYok = 4, Ay = 5 }

    /// <summary>Yeni: elle girildi. Devam: önceki yılın değeri kesin. Gecici: önceki yılın değeri, mevzuat bekleniyor.</summary>
    public enum BordroDegerDurumu { Yeni = 0, Devam = 1, Gecici = 2 }

    public class BordroYilDto
    {
        public int Yil { get; set; }
        public bool Hesap { get; set; }
        public decimal? BeyanSiniri { get; set; }
        public List<decimal> StopajSecenekleri { get; set; } = new();
        public List<decimal> EgitimOranlari { get; set; } = new();
        public bool YolYemek { get; set; }
        public bool Taslak { get; set; }
        public string? Uyari { get; set; }
    }

    public class BordroParametreDto
    {
        public int Yil { get; set; }
        public bool Taslak { get; set; }
        public int? OncekiYil { get; set; }
        public int Toplam { get; set; }
        public int Girilen { get; set; }
        public int Dogrulanan { get; set; }
        public string? Kisi { get; set; }
        public List<BordroParametreSatirDto> Satirlar { get; set; } = new();
    }

    public class BordroParametreSatirDto
    {
        public string Anahtar { get; set; } = "";
        public string Grup { get; set; } = "";
        public string Ad { get; set; } = "";
        public BordroParametreBirimi Birim { get; set; }
        public string? Not { get; set; }
        public decimal? Deger { get; set; }
        public decimal? Onceki { get; set; }
        public int Surum { get; set; }
        public bool Dogrulandi { get; set; }
        public BordroDegerDurumu Durum { get; set; }
        public string? SuresiBitti { get; set; }
        public bool HerYilBelirlenir { get; set; }
        public string? Dayanak { get; set; }
        public string? Giren { get; set; }
        public DateTime? GirisZamani { get; set; }
        public string? Dogrulayan { get; set; }
        public DateTime? DogrulamaZamani { get; set; }
    }

    public class BordroGecmisDto
    {
        public string Ad { get; set; } = "";
        public BordroParametreBirimi Birim { get; set; }
        /// <summary>1 girildi, 2 değişti, 3 silindi, 4 dayanak, 5 doğrulandı, 6 doğrulama kalktı, 7 durum.</summary>
        public int Islem { get; set; }
        public decimal? Eski { get; set; }
        public decimal? Yeni { get; set; }
        public BordroDegerDurumu Durum { get; set; }
        public string? Dayanak { get; set; }
        public string Kisi { get; set; } = "";
        public DateTime Zaman { get; set; }
    }

    public record BordroOturumu(string Kisi, string Anahtar, int SureSaniye);
    public record BordroKaydetSatiri(string Anahtar, decimal? Deger, BordroDegerDurumu? Durum, string? Dayanak, int Surum);
}
