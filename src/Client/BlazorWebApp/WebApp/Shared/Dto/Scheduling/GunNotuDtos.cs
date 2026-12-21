namespace WebApp.Shared.Dto.Scheduling
{
    /// <summary>Takvim › gün notu (CatalogService <c>/catalog/gun-notlari</c>).</summary>
    public class GunNotuDto
    {
        public DateOnly Tarih { get; set; }
        public string Metin { get; set; } = string.Empty;
        public string Renk { get; set; } = string.Empty;
        public TimeOnly? Saat { get; set; }
        public bool Igneli { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>PUT gövdesi; tarih rotada, tenant/kullanıcı sunucuda token'dan. Metin boşsa sunucu notu siler.</summary>
    public class GunNotuKaydetDto
    {
        public string? Metin { get; set; }
        public string? Renk { get; set; }
        public TimeOnly? Saat { get; set; }
        public bool Igneli { get; set; } = true;
    }
}
