namespace CatalogService.Api.Features.GunNotu.Dtos
{
    public class GunNotuDto
    {
        public DateOnly Tarih { get; set; }
        public string Metin { get; set; } = string.Empty;
        public string Renk { get; set; } = string.Empty;
        public TimeOnly? Saat { get; set; }
        public bool Igneli { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>PUT gövdesi. Tarih rotadan, TenantNo/KullaniciId bağlamdan gelir. Metin boşsa o günün notu silinir.</summary>
    public class GunNotuKaydetDto
    {
        public string? Metin { get; set; }
        public string? Renk { get; set; }
        public TimeOnly? Saat { get; set; }
        public bool Igneli { get; set; } = true;
    }
}
