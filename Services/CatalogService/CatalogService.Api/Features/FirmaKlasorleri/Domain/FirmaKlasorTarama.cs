namespace CatalogService.Api.Features.FirmaKlasorleri.Domain
{
    /// <summary>Sayısal değerler istemciyle ortak.</summary>
    public enum KlasorTuru : byte
    {
        Gecici = 1,
        Kurumlar = 2
    }

    /// <summary>
    /// Bir firmanın bir dönem klasörünün tarama sonucu. Her tarama YENİ kayıttır (geçmiş silinmez), ekran sonuncuyu
    /// gösterir. Taramayı tarayıcı yapar; sunucu yalnız klasör adı, sayı ve tarih görür — dosya içeriği hiç okunmaz.
    /// </summary>
    public class FirmaKlasorTarama
    {
        public int Id { get; set; }
        public int FirmaId { get; set; }

        /// <summary>Dönem yılı (beyannamenin verildiği yıl değil).</summary>
        public int Yil { get; set; }

        public KlasorTuru Tur { get; set; }

        /// <summary>Geçicide 1–4, Kurumlar'da boş.</summary>
        public int? Donem { get; set; }

        /// <summary>
        /// Taranan firma klasörü — tarama anındaki <c>Firma.KlasorAdi</c>. Ad sonradan değişirse eski klasörün sonucu
        /// yeni klasörünmüş gibi gösterilmez.
        /// </summary>
        public string KlasorAdi { get; set; } = string.Empty;

        /// <summary>UTC, sunucu saati.</summary>
        public DateTime TaramaZamani { get; set; }

        public List<FirmaKlasorDurumu> KlasorDurumlari { get; set; } = new();
    }

    /// <summary>Taramadaki bir alt klasör ("5-)Mizan").</summary>
    public class FirmaKlasorDurumu
    {
        public int Id { get; set; }
        public int FirmaKlasorTaramaId { get; set; }

        /// <summary>Ayardaki sıra, 1'den.</summary>
        public int Sira { get; set; }

        public string Ad { get; set; } = string.Empty;

        /// <summary>Klasör diskte var mı; yoksa "boş" değil "açılmamış"tır.</summary>
        public bool Var { get; set; }

        /// <summary>Alt klasörler dahil, sayılmayan dosyalar hariç.</summary>
        public int DosyaSayisi { get; set; }

        /// <summary>UTC; en yeni dosyanın değişiklik zamanı. Dosya yoksa boş.</summary>
        public DateTime? EnYeniDosyaTarihi { get; set; }
    }
}
