namespace CatalogService.Api.Features.GunNotu.Domain
{
    /// <summary>
    /// Takvim › gün notu: kullanıcının bir güne yazdığı kişisel not (tablo <c>GunNotlari</c>).
    /// Kişisel: (TenantNo, KullaniciId, Tarih) başına tek not; firmaya bağlı değil. TenantNo ve KullaniciId
    /// istemciden alınmaz, token/istek bağlamından gelir (Jobs ile aynı kaynak).
    ///
    /// Sınıf adı "GunNotu" değil: klasör/namespace adı GunNotu olduğundan aynı adlı tür derleyicide
    /// "namespace tür gibi kullanıldı" hatası verir.
    /// </summary>
    public class GunNotuKaydi
    {
        public long Id { get; set; }

        public string TenantNo { get; set; } = default!;
        public string KullaniciId { get; set; } = default!;

        /// <summary>Saatsiz gün (SQL <c>date</c>); ay sınırında saat dilimi kayması olmaz.</summary>
        public DateOnly Tarih { get; set; }

        public string Metin { get; set; } = string.Empty;

        /// <summary>#RRGGBB (char(7)).</summary>
        public string Renk { get; set; } = "#F6E27A";

        public TimeOnly? Saat { get; set; }

        public bool Igneli { get; set; } = true;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
