using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    // Beyan Çizelgesi. Global (TenantNo yok, firma kimliğiyle — Kapanış Kontrolü gibi).
    // Firma silinirse çizelge kayıtları da gider (Cascade); firma normalde silinmez, pasife alınır.

    public class BeyanDurumKaydiEntityTypeConfiguration : IEntityTypeConfiguration<BeyanDurumKaydi>
    {
        public void Configure(EntityTypeBuilder<BeyanDurumKaydi> builder)
        {
            builder.ToTable("BeyanDurumlari", CatalogContext.DEFAULT_SCHEMA);
            builder.HasKey(x => x.Id);
            builder.Property(x => x.BeyanKodu).HasMaxLength(20).IsRequired();
            builder.Property(x => x.GuncelleyenKullanici).HasMaxLength(100);
            builder.HasOne(x => x.Firma)
                .WithMany()
                .HasForeignKey(x => x.FirmaId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.FirmaId, x.Yil, x.Ay, x.BeyanKodu }).IsUnique();
            // Çizelge bir ayın bütün firmalarını tek sorguda çeker.
            builder.HasIndex(x => new { x.Yil, x.Ay });
        }
    }

    public class BeyanFirmaAyariEntityTypeConfiguration : IEntityTypeConfiguration<BeyanFirmaAyari>
    {
        public void Configure(EntityTypeBuilder<BeyanFirmaAyari> builder)
        {
            builder.ToTable("BeyanFirmaAyarlari", CatalogContext.DEFAULT_SCHEMA);
            builder.HasKey(x => x.Id);
            builder.Property(x => x.BeyanKodu).HasMaxLength(20).IsRequired();
            builder.Property(x => x.GuncelleyenKullanici).HasMaxLength(100);
            builder.HasOne(x => x.Firma)
                .WithMany()
                .HasForeignKey(x => x.FirmaId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.FirmaId, x.BeyanKodu }).IsUnique();
        }
    }

    public class BeyanFirmaNotuEntityTypeConfiguration : IEntityTypeConfiguration<BeyanFirmaNotu>
    {
        public void Configure(EntityTypeBuilder<BeyanFirmaNotu> builder)
        {
            builder.ToTable("BeyanFirmaNotlari", CatalogContext.DEFAULT_SCHEMA);
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Metin).HasMaxLength(1000).IsRequired();
            builder.Property(x => x.GuncelleyenKullanici).HasMaxLength(100);
            builder.HasOne(x => x.Firma)
                .WithMany()
                .HasForeignKey(x => x.FirmaId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.FirmaId, x.Yil, x.Ay }).IsUnique();
            builder.HasIndex(x => new { x.Yil, x.Ay });
        }
    }
}
