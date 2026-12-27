namespace CatalogService.Api.Features.FirmaKontrol.Dtos
{
    // Aylık Mutabakat. Ekran hesap yapmaz: metin, renk ve ayrıntı tabloları sunucudan hazır gelir
    // (AylikMutabakatHesaplayici tek hesap yeri). İstemci kendi kopyasını tutar.

    public enum MutabakatTuru { Banka = 0, Kdv = 1, Muhtasar = 2, Sgk = 3, Bordro = 4 }

    /// <summary>Hücre rengi; anlamı her zaman metinle de yazılır.</summary>
    public enum HucreTonu
    {
        /// <summary>Yeşil: belge ve defter karşılaştırıldı, tutuyor.</summary>
        Tutuyor = 0,

        /// <summary>Yalnız defter kontrol edildi, beyan ya da ekstre girilmedi. Yeşil DEĞİLDİR.</summary>
        DefterTutuyor = 1,

        /// <summary>Kırmızı.</summary>
        Bakilacak = 2,

        /// <summary>Gri: belge ya da kayıt yok, vadesi gelmedi, kontrol edilemiyor.</summary>
        Belirsiz = 3,

        /// <summary>Turuncu: kullanıcı bakmalı ama hata denemez (sınıflama farkı, eksik eşleştirme, terkin …).</summary>
        Uyari = 4
    }

    public class AylikMutabakatDto
    {
        public int Yil { get; set; }
        public LucaMuavinOzetDto? Muavin { get; set; }

        /// <summary>Bordrosu yüklü ya da "bordro yok" işaretli ay sayısı.</summary>
        public int BordroAySayisi { get; set; }
        public int BeyanAySayisi { get; set; }
        public int EkstreAySayisi { get; set; }

        /// <summary>Her zaman 12 ay.</summary>
        public List<AylikMutabakatAyDto> Aylar { get; set; } = new();
        public List<MutabakatKonusuDto> Konular { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
    }

    public class AylikMutabakatAyDto
    {
        public int Ay { get; set; }

        /// <summary>MutabakatTuru sırasıyla 5 hücre.</summary>
        public List<MutabakatHucresiDto> Hucreler { get; set; } = new();
    }

    public class MutabakatHucresiDto
    {
        public MutabakatTuru Tur { get; set; }
        public HucreTonu Ton { get; set; }

        /// <summary>Hücrede yazan: "✓ Tutuyor", "Fiş yok", "Fark 209,38" …</summary>
        public string Metin { get; set; } = string.Empty;

        /// <summary>Ayrıntının altındaki tek cümle.</summary>
        public string Aciklama { get; set; } = string.Empty;

        /// <summary>KDV'de ve MUHSGK'lı muhtasarda beyanname ile defterin karşılaştırması; <see cref="Tablo"/>'nun üstünde durur.</summary>
        public DetayTablosuDto? BeyanTablosu { get; set; }

        /// <summary>MUHSGK ile bordronun karşılaştırması.</summary>
        public DetayTablosuDto? BordroTablosu { get; set; }
        public DetayTablosuDto? Tablo { get; set; }

        /// <summary>Tablonun altındaki açıklamalar ve uyarılar.</summary>
        public List<string> Notlar { get; set; } = new();

        /// <summary>Elle girilebilen beyan ya da ekstre tutarları.</summary>
        public List<GirisAlaniDto> Girisler { get; set; } = new();
    }

    public class DetayTablosuDto
    {
        public List<string> Kolonlar { get; set; } = new();
        public List<DetaySatiriDto> Satirlar { get; set; } = new();
    }

    public class DetaySatiriDto
    {
        public string Etiket { get; set; } = string.Empty;

        /// <summary>null: "—" (ya da beyan/ekstre sütununda "girilmedi", <see cref="Girilmedi"/>).</summary>
        public List<decimal?> Tutarlar { get; set; } = new();
        public bool Kalin { get; set; }

        /// <summary>Son sütundaki tutar sorunlu.</summary>
        public bool Sorunlu { get; set; }

        /// <summary>İlk tutar elle girilen bir belgeye ait ve girilmedi.</summary>
        public bool Girilmedi { get; set; }
    }

    /// <summary>Elle girilen tutar. <see cref="Alan"/>: BeyanAlani adı ya da banka hesabının kodu (<see cref="HesapKodu"/> dolu).</summary>
    public class GirisAlaniDto
    {
        public string? Alan { get; set; }
        public string? HesapKodu { get; set; }
        public string Etiket { get; set; } = string.Empty;
        public decimal? Tutar { get; set; }

        /// <summary>"PDF'ten" ya da "elle"; yalnız PDF okunabilen beyanlarda ve tutar varken.</summary>
        public string? Kaynak { get; set; }

        /// <summary>Elle girilen tutar PDF'tekinden farklı.</summary>
        public string? Uyari { get; set; }

        /// <summary>Bu kutuyu boşaltmak ayın PDF'ten okunan beyannamesini de siler; önce sorulur.</summary>
        public bool BosaltmakBeyaniSiler { get; set; }
    }

    public class MutabakatKonusuDto
    {
        public int Ay { get; set; }
        public MutabakatTuru Tur { get; set; }
        public string Baslik { get; set; } = string.Empty;
        public string Aciklama { get; set; } = string.Empty;
    }

    /// <summary>Tek tutar kaydı; <see cref="Tutar"/> null girişi siler.</summary>
    public class BeyanTutariKaydetDto
    {
        public string Alan { get; set; } = string.Empty;
        public decimal? Tutar { get; set; }

        /// <summary>PDF'ten okunan beyannamenin silinmesi onaylandı.</summary>
        public bool BeyaniSil { get; set; }
    }

    public class EkstreBakiyesiKaydetDto
    {
        public string HesapKodu { get; set; } = string.Empty;
        public decimal? Tutar { get; set; }
    }
}
