using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Features.FirmaKlasorleri.Domain;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    /// <summary>Dönem Klasörleri taramaları — global; firma silinirse taramaları da gider.</summary>
    public class FirmaKlasorTaramaEntityTypeConfiguration : IEntityTypeConfiguration<FirmaKlasorTarama>
    {
        public void Configure(EntityTypeBuilder<FirmaKlasorTarama> entity)
        {
            entity.ToTable("FirmaKlasorTaramalari", CatalogContext.DEFAULT_SCHEMA, t =>
                t.HasCheckConstraint("CK_FirmaKlasorTaramalari_Donem",
                    "([Tur] = 1 AND [Donem] IS NOT NULL AND [Donem] BETWEEN 1 AND 4) OR ([Tur] = 2 AND [Donem] IS NULL)"));

            entity.HasKey(x => x.Id);
            entity.Property(x => x.Tur).HasConversion<byte>();
            entity.Property(x => x.KlasorAdi).IsRequired().HasMaxLength(100);

            // Unique DEĞİL: her tarama yeni kayıt.
            entity.HasIndex(x => new { x.Yil, x.Tur, x.Donem, x.FirmaId });

            entity.HasOne<Firma>().WithMany().HasForeignKey(x => x.FirmaId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.KlasorDurumlari).WithOne().HasForeignKey(k => k.FirmaKlasorTaramaId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class FirmaKlasorDurumuEntityTypeConfiguration : IEntityTypeConfiguration<FirmaKlasorDurumu>
    {
        public void Configure(EntityTypeBuilder<FirmaKlasorDurumu> entity)
        {
            entity.ToTable("FirmaKlasorDurumlari", CatalogContext.DEFAULT_SCHEMA);

            entity.HasKey(x => x.Id);
            entity.Property(x => x.Ad).IsRequired().HasMaxLength(200);
            entity.HasIndex(x => new { x.FirmaKlasorTaramaId, x.Sira }).IsUnique();
        }
    }
}
