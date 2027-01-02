namespace CatalogService.Api.Features.Payroll.Parametreler
{
    public class BordroYilDto
    {
        public int Yil { get; set; }
        /// <summary>Bordro hesabına açık.</summary>
        public bool Hesap { get; set; }

        // Hesap ekranının yazıları: setten, istemcide ayrı liste yok.
        /// <summary>null: yıl kâr dağıtımı karşılaştırmasında yok.</summary>
        public decimal? BeyanSiniri { get; set; }
        /// <summary>Yüzde; sonuncusu varsayılan.</summary>
        public List<decimal> StopajSecenekleri { get; set; } = new();
        /// <summary>5746 yüzdeleri: diğer, yüksek lisans, doktora (<c>PayrollArGeEgitimDurumu</c> sırası).</summary>
        public List<decimal> EgitimOranlari { get; set; } = new();
        public bool YolYemek { get; set; }
        public bool Taslak { get; set; }
        /// <summary>Hesaba kapalı yılın ekrandaki uyarısı.</summary>
        public string? Uyari { get; set; }
    }

    public class BordroParametreDto
    {
        public int Yil { get; set; }
        public int GecerliAy { get; set; } = 1;
        public bool Taslak { get; set; }
        public int? OncekiYil { get; set; }
        public int Toplam { get; set; }
        public int Girilen { get; set; }
        public int Dogrulanan { get; set; }
        /// <summary>Kilidi açan kişi; kilitliyken null.</summary>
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
        /// <summary>Kuralın süresi bu yıldan önce bitti: toplu taşınmaz, dayanaksız kaydedilmez. Dolu: nerede bittiği.</summary>
        public string? SuresiBitti { get; set; }
        /// <summary>Tutar her yıl yeniden belirlenir; önceki yılla sürdürülürken uyarılır.</summary>
        public bool HerYilBelirlenir { get; set; }

        // Kilitliyken boş gider.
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
        public BordroParametreIslemi Islem { get; set; }
        public decimal? Eski { get; set; }
        public decimal? Yeni { get; set; }
        public BordroDegerDurumu Durum { get; set; }
        public string? Dayanak { get; set; }
        public string Kisi { get; set; } = "";
        public DateTime Zaman { get; set; }
    }

    public class BordroKilitAcDto { public string? Kisi { get; set; } public string? Sifre { get; set; } }

    public class BordroKaydetDto
    {
        public List<BordroKaydetSatirDto> Satirlar { get; set; } = new();
    }

    public class BordroKaydetSatirDto
    {
        public string Anahtar { get; set; } = "";
        /// <summary>null: değeri boşalt.</summary>
        public decimal? Deger { get; set; }
        /// <summary>null: değer aynıysa durum korunur, değiştiyse Yeni.</summary>
        public BordroDegerDurumu? Durum { get; set; }
        public string? Dayanak { get; set; }
        /// <summary>Ekranın gördüğü sürüm; değişmişse 409.</summary>
        public int Surum { get; set; }
    }

    public class BordroDogrulaDto { public string Anahtar { get; set; } = ""; public int Surum { get; set; } public bool Dogrulandi { get; set; } }

    public class BordroParametreHatasi(int durum, string mesaj, string? anahtar = null) : Exception(mesaj)
    {
        public int Durum { get; } = durum;
        public string? Anahtar { get; } = anahtar;
    }
}
