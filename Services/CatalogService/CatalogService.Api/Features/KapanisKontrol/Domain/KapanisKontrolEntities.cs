using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.KapanisKontrol.Domain
{
    // ─────────────────────────────────────────────────────────────────────────────
    // Aylık Kapanış Kontrolü (Firma Panosu → Kapanış Kontrolü).
    //
    // Yapılacaklar / İş Takip'ten AYRI bir modül, bilinçli olarak: oradaki "iş" son günü
    // olan, kuyruğa giren, gecikebilen bir görev; buradaki "kalem" ise ay kapanışında
    // bakılan bir kontroldür (4 durumlu, tarih kuralı yok). Ortak tablo kullanılmaz.
    // ─────────────────────────────────────────────────────────────────────────────

    /// <summary>Kalemin grubu. Sayısal değerler istemciyle ortak.</summary>
    public enum KontrolGrubu : byte
    {
        HesapKontrolu = 1,
        KayitIslemi = 2,
        Beyan = 3
    }

    /// <summary>Bir kalemin bir firma + aydaki durumu. Kayıt yoksa <see cref="Bakilmadi"/> sayılır.</summary>
    public enum KontrolDurumu : byte
    {
        Bakilmadi = 0,
        Tamam = 1,
        Sorunlu = 2,

        /// <summary>Bu ay bu firmada söz konusu değil — yüzde hesabının paydasına girmez.</summary>
        BuAyYok = 3
    }

    /// <summary>
    /// Kontrol kalemi tanımı. <see cref="FirmaId"/> boşsa GENEL kalem (atamayla firmalara
    /// açılır), doluysa o firmaya ÖZEL kalem. Silinmez; yalnız <see cref="Aktif"/> = false.
    /// </summary>
    public class KontrolKalemi
    {
        public int Id { get; set; }

        public string Ad { get; set; } = string.Empty;

        /// <summary>Serbest metin: "102", "191-391", "320.01.005", "257 / 770". Mizanla eşleştirilmez.</summary>
        public string? HesapKodu { get; set; }

        /// <summary>Matris sütun başlığı (en çok 4 karakter).</summary>
        public string KisaAd { get; set; } = string.Empty;

        public KontrolGrubu Grup { get; set; }

        /// <summary>12 bit: bit 0 = Ocak … bit 11 = Aralık. Kural tek yerde: <see cref="KapanisAyMaskesi"/>.</summary>
        public int AyMaskesi { get; set; } = KapanisAyMaskesi.Aylik;

        /// <summary>Doluysa firmaya özel kalem.</summary>
        public int? FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Sira { get; set; }

        public bool Aktif { get; set; } = true;

        /// <summary>UTC.</summary>
        public DateTime OlusturmaZamani { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Kalemin firmaya atanması. (FirmaId, KontrolKalemiId) tekil. Atama kaldırılınca
    /// satır silinir ama o firmanın geçmiş <see cref="AylikKapanisKontrol"/> kayıtları KALIR.
    /// </summary>
    public class FirmaKontrolKalemi
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int KontrolKalemiId { get; set; }
        public KontrolKalemi? KontrolKalemi { get; set; }

        /// <summary>UTC.</summary>
        public DateTime AtanmaZamani { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// Firma + yıl + ay + kalem durumu. (FirmaId, Yil, Ay, KontrolKalemiId) tekil.
    /// Kayıt yoksa durum "Bakılmadı" sayılır; durum Bakılmadı'ya dönüp not da boşsa kayıt silinir.
    /// </summary>
    public class AylikKapanisKontrol
    {
        public long Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>1–12.</summary>
        public int Ay { get; set; }

        public int KontrolKalemiId { get; set; }
        public KontrolKalemi? KontrolKalemi { get; set; }

        public KontrolDurumu Durum { get; set; }

        public string? Not { get; set; }

        public string? GuncelleyenKullanici { get; set; }

        /// <summary>UTC.</summary>
        public DateTime GuncellemeTarihi { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Ay maskesi kuralı — "bu ay bu kalemin dönemi mi?" sorusunun TEK cevap yeri.</summary>
    public static class KapanisAyMaskesi
    {
        public const int Aylik = 4095;          // 12 ayın hepsi
        public const int UcAltiDokuz = 292;     // Mart (bit 2) + Haziran (bit 5) + Eylül (bit 8)
        public const int SadeceAralik = 2048;   // bit 11

        public static bool Gecerli(int maske) => maske is > 0 and <= Aylik;

        public static bool DonemdeMi(int maske, int ay) => ay is >= 1 and <= 12 && (maske & (1 << (ay - 1))) != 0;

        private static readonly string[] AyKisa =
            { "Oca", "Şub", "Mar", "Nis", "May", "Haz", "Tem", "Ağu", "Eyl", "Eki", "Kas", "Ara" };

        /// <summary>İnsan okur metin: "Aylık", "3-6-9", "Sadece Aralık" ya da "Oca, Nis, Tem".</summary>
        public static string Aciklama(int maske) => maske switch
        {
            Aylik => "Aylık",
            UcAltiDokuz => "3-6-9",
            SadeceAralik => "Sadece Aralık",
            _ => string.Join(", ", Enumerable.Range(1, 12).Where(a => DonemdeMi(maske, a)).Select(a => AyKisa[a - 1]))
        };
    }
}
