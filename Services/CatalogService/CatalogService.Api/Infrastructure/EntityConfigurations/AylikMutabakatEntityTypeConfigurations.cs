using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    public class AylikBeyanTutariEntityTypeConfiguration : IEntityTypeConfiguration<AylikBeyanTutari>
    {
        public void Configure(EntityTypeBuilder<AylikBeyanTutari> builder)
        {
            builder.ToTable("AylikBeyanTutarlari");
            builder.HasKey(x => x.Id);
            builder.Ignore(x => x.Bos);

            builder.Property(x => x.KdvDevreden).HasPrecision(18, 2);
            builder.Property(x => x.KdvOdenecek).HasPrecision(18, 2);
            builder.Property(x => x.MuhtasarToplam).HasPrecision(18, 2);
            builder.Property(x => x.SgkToplam).HasPrecision(18, 2);

            builder.HasOne(x => x.Firma).WithMany().HasForeignKey(x => x.FirmaId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.FirmaId, x.Yil, x.Ay }).IsUnique().HasFilter(null);
        }
    }

    public class AylikEkstreBakiyesiEntityTypeConfiguration : IEntityTypeConfiguration<AylikEkstreBakiyesi>
    {
        public void Configure(EntityTypeBuilder<AylikEkstreBakiyesi> builder)
        {
            builder.ToTable("AylikEkstreBakiyeleri");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.HesapKodu).IsRequired().HasMaxLength(LucaMuaviniService.KodUzunlugu);
            builder.Property(x => x.Bakiye).HasPrecision(18, 2);

            builder.HasOne(x => x.Firma).WithMany().HasForeignKey(x => x.FirmaId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.FirmaId, x.Yil, x.Ay, x.HesapKodu }).IsUnique().HasFilter(null);
        }
    }
}
