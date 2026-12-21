using CatalogService.Api.Features.GunNotu.Domain;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    public class GunNotuEntityTypeConfiguration : IEntityTypeConfiguration<GunNotuKaydi>
    {
        public void Configure(EntityTypeBuilder<GunNotuKaydi> builder)
        {
            builder.ToTable("GunNotlari", CatalogContext.DEFAULT_SCHEMA);

            builder.HasKey(x => x.Id);

            // Uzunluklar Muhasebe (TenantNo 50) ve Jobs (kullanıcı id 64) ile aynı; unique index için max olamaz.
            builder.Property(x => x.TenantNo).IsRequired().HasMaxLength(50);
            builder.Property(x => x.KullaniciId).IsRequired().HasMaxLength(64);

            builder.Property(x => x.Tarih).HasColumnType("date");

            builder.Property(x => x.Metin).IsRequired().HasMaxLength(1000);

            builder.Property(x => x.Renk)
                   .IsRequired()
                   .HasMaxLength(7)
                   .IsFixedLength()
                   .IsUnicode(false);

            builder.Property(x => x.Saat).HasColumnType("time(0)");

            builder.Property(x => x.UpdatedAt).HasColumnType("datetime2");

            // Kişi başına günde tek not; ay sorgusu da bu index'i kullanır (önek TenantNo+KullaniciId, aralık Tarih).
            builder.HasIndex(x => new { x.TenantNo, x.KullaniciId, x.Tarih }).IsUnique();
        }
    }
}
