using CatalogService.Api.Features.Kur.Domain;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    public class KurBulteniEntityTypeConfiguration : IEntityTypeConfiguration<KurBulteni>
    {
        public void Configure(EntityTypeBuilder<KurBulteni> builder)
        {
            builder.ToTable("KurBultenleri", CatalogContext.DEFAULT_SCHEMA);

            builder.HasKey(x => x.Id);

            builder.Property(x => x.BultenTarihi)
                   .HasColumnType("date");

            builder.Property(x => x.BultenNo)
                   .IsRequired()
                   .HasMaxLength(20);

            builder.Property(x => x.CekilmeZamani)
                   .HasColumnType("datetime2");

            // Gün başına tek bülten; worker ile istek aynı anda yazarsa ikincisi buraya çarpar.
            builder.HasIndex(x => x.BultenTarihi).IsUnique();

            builder.HasMany(x => x.Satirlar)
                   .WithOne()
                   .HasForeignKey(s => s.KurBulteniId)
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class KurSatiriEntityTypeConfiguration : IEntityTypeConfiguration<KurSatiri>
    {
        public void Configure(EntityTypeBuilder<KurSatiri> builder)
        {
            builder.ToTable("KurSatirlari", CatalogContext.DEFAULT_SCHEMA);

            builder.HasKey(x => x.Id);

            builder.Property(x => x.DovizKodu)
                   .IsRequired()
                   .HasMaxLength(3);

            builder.Property(x => x.DovizCinsi)
                   .IsRequired()
                   .HasMaxLength(100);

            builder.Property(x => x.DovizAlis).HasPrecision(18, 5);
            builder.Property(x => x.DovizSatis).HasPrecision(18, 5);
            builder.Property(x => x.EfektifAlis).HasPrecision(18, 5);
            builder.Property(x => x.EfektifSatis).HasPrecision(18, 5);

            builder.HasIndex(x => new { x.KurBulteniId, x.DovizKodu }).IsUnique();
        }
    }
}
