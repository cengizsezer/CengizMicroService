namespace CatalogService.Api.Features.Musavir
{
    /// <summary>Global tablolar (kiracı/firma kapsamı yok): hadler herkes için aynıdır.</summary>
    public class MusavirYil
    {
        public int Yil { get; set; }

        /// <summary>O yılın tutarlarına uygulanan yeniden değerleme oranı (%); kalem kartında "önceki yıl × oran" satırı.</summary>
        public decimal? YenidenDegerleme { get; set; }
    }

    public class MusavirBolum
    {
        public int Id { get; set; }
        /// <summary>Adreste kullanılır (<c>/musavir/gv</c>) ve sol menüdeki satırla eşleşir.</summary>
        public string Kod { get; set; } = default!;
        public string Ad { get; set; } = default!;
        public int Sira { get; set; }
        /// <summary>Tutarları yeniden değerleme oranıyla artıyor mu; karşılaştırma satırı yalnız o zaman gösterilir.</summary>
        public bool YenidenDegerleme { get; set; }
    }

    /// <summary>Tebliğ, karar ya da tarife. PDF'in kendisi dosya servisinde; burada yalnız dosya numarası durur.</summary>
    public class MusavirBelge
    {
        public int Id { get; set; }
        public string Kod { get; set; } = default!;
        public int BolumId { get; set; }
        public MusavirBolum? Bolum { get; set; }
        public int Yil { get; set; }
        public int Sira { get; set; }
        public string Ad { get; set; } = default!;
        public string? ResmiGazete { get; set; }
        public string? Yururluk { get; set; }
        public string Adres { get; set; } = default!;
        public string? OncekiKarsilik { get; set; }

        public int? DosyaId { get; set; }
        public DateTime? DosyaUtc { get; set; }
        public string? DosyaEkleyen { get; set; }
    }

    public enum MusavirKartTuru { Kalem = 1, Liste = 2, Tablo = 3 }

    public class MusavirKart
    {
        public int Id { get; set; }
        public string Kod { get; set; } = default!;
        /// <summary>Boşsa kart Genel bakış'ta durur.</summary>
        public int? BolumId { get; set; }
        public MusavirBolum? Bolum { get; set; }
        public string Baslik { get; set; } = default!;
        public int Sira { get; set; }
        public bool Genis { get; set; }
        /// <summary>Doluysa kart bu yıldan önceki yıllarda gösterilmez.</summary>
        public int? IlkYil { get; set; }
        public MusavirKartTuru Tur { get; set; }
    }

    /// <summary>Liste ve Tablo kartlarının yıllık içeriği: satırlar alt alta, hücreler <c>|</c> ile ayrılır; tablonun ilk satırı başlıktır.</summary>
    public class MusavirIcerik
    {
        public int Id { get; set; }
        public int KartId { get; set; }
        public MusavirKart? Kart { get; set; }
        public int Yil { get; set; }
        public string Metin { get; set; } = default!;
    }

    public class MusavirKalem
    {
        public int Id { get; set; }
        public string Kod { get; set; } = default!;
        public int KartId { get; set; }
        public MusavirKart? Kart { get; set; }
        public string Ad { get; set; } = default!;
        public string Madde { get; set; } = default!;
        public int Sira { get; set; }
        /// <summary>Doluysa Genel bakış'ın üstündeki büyük kartlarda bu adla gösterilir.</summary>
        public string? AnaAd { get; set; }
        public int? AnaSira { get; set; }
    }

    public enum MusavirDurum { Kesin = 1, TeyitEt = 2, Bekleniyor = 3 }

    public class MusavirDeger
    {
        public int Id { get; set; }
        public int KalemId { get; set; }
        public MusavirKalem? Kalem { get; set; }
        public int Yil { get; set; }
        /// <summary>Sayı ya da metin; ikisi birden dolu olmaz, ikisi de boşsa tutar girilmemiştir.</summary>
        public decimal? Sayi { get; set; }
        public string? Metin { get; set; }
        /// <summary>Boş: geçmiş yıl tutarı, tebliğle karşılaştırılmadı.</summary>
        public MusavirDurum? Durum { get; set; }
        public int? BelgeId { get; set; }
        public MusavirBelge? Belge { get; set; }
    }

    /// <summary>Kim, ne zaman, neyi neden neye çevirdi. Yalnız eklenir.</summary>
    public class MusavirGecmis
    {
        public int Id { get; set; }
        /// <summary>Kalem düzeltmesiyse dolu.</summary>
        public int? KalemId { get; set; }
        /// <summary>Liste/tablo düzeltmesiyse dolu.</summary>
        public int? KartId { get; set; }
        public int Yil { get; set; }
        public string? Eski { get; set; }
        public string? Yeni { get; set; }
        public MusavirDurum? EskiDurum { get; set; }
        public MusavirDurum? YeniDurum { get; set; }
        public string? Kullanici { get; set; }
        public DateTime ZamanUtc { get; set; }
    }
}
