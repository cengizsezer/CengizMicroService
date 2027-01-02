using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FileApiService.Api.Programlar
{
    /// <summary>Yüklenmiş bir kurulum paketi. Dosya MinIO'da, burada yalnız künyesi durur.</summary>
    public class ProgramPaketi
    {
        public int Id { get; set; }
        public string Kod { get; set; } = default!;
        public string Surum { get; set; } = default!;
        public string DosyaAdi { get; set; } = default!;
        public string Key { get; set; } = default!;
        public long Boyut { get; set; }
        public string Sha256 { get; set; } = default!;
        public DateTime YuklemeUtc { get; set; }
        public string? Yukleyen { get; set; }
    }

    public class ProgramPaketiEntityTypeConfiguration : IEntityTypeConfiguration<ProgramPaketi>
    {
        public void Configure(EntityTypeBuilder<ProgramPaketi> e)
        {
            e.ToTable("ProgramPaketleri");
            e.HasKey(x => x.Id);
            e.Property(x => x.Kod).IsRequired().HasMaxLength(50);
            e.Property(x => x.Surum).IsRequired().HasMaxLength(32);
            e.Property(x => x.DosyaAdi).IsRequired().HasMaxLength(200);
            e.Property(x => x.Key).IsRequired().HasMaxLength(400);
            e.Property(x => x.Sha256).IsRequired().HasMaxLength(64).IsUnicode(false);
            e.Property(x => x.Yukleyen).HasMaxLength(100);
            e.HasIndex(x => new { x.Kod, x.Surum }).IsUnique();
        }
    }
}
