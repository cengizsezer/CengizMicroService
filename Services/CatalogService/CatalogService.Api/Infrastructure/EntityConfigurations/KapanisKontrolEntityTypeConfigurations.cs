using CatalogService.Api.Features.KapanisKontrol.Domain;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    // Aylık Kapanış Kontrolü. Silme kuralları: Firma silinirse atama ve durum kayıtları
    // gider (Cascade); kalem tarafı Restrict — kalem zaten silinmez (pasife alınır) ve
    // SQL Server Firma → Kalem → Kayıt zincirinde ikinci cascade yolunu kabul etmez.

    public class KontrolKalemiEntityTypeConfiguration : IEntityTypeConfiguration<KontrolKalemi>
    {
        public void Configure(EntityTypeBuilder<KontrolKalemi> builder)
        {
            builder.ToTable("KontrolKalemleri", CatalogContext.DEFAULT_SCHEMA);
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Ad).IsRequired().HasMaxLength(200);
            builder.Property(x => x.HesapKodu).HasMaxLength(50);
            builder.Property(x => x.KisaAd).IsRequired().HasMaxLength(4);

            builder.HasOne(x => x.Firma)
                .WithMany()
                .HasForeignKey(x => x.FirmaId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => x.FirmaId);
        }
    }

    public class FirmaKontrolKalemiEntityTypeConfiguration : IEntityTypeConfiguration<FirmaKontrolKalemi>
    {
        public void Configure(EntityTypeBuilder<FirmaKontrolKalemi> builder)
        {
            builder.ToTable("FirmaKontrolKalemleri", CatalogContext.DEFAULT_SCHEMA);
            builder.HasKey(x => x.Id);

            builder.HasOne(x => x.Firma)
                .WithMany()
                .HasForeignKey(x => x.FirmaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.KontrolKalemi)
                .WithMany()
                .HasForeignKey(x => x.KontrolKalemiId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.FirmaId, x.KontrolKalemiId }).IsUnique();
            builder.HasIndex(x => x.KontrolKalemiId);
        }
    }

    public class AylikKapanisKontrolEntityTypeConfiguration : IEntityTypeConfiguration<AylikKapanisKontrol>
    {
        public void Configure(EntityTypeBuilder<AylikKapanisKontrol> builder)
        {
            builder.ToTable("AylikKapanisKontrolleri", CatalogContext.DEFAULT_SCHEMA);
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Not).HasMaxLength(1000);
            builder.Property(x => x.GuncelleyenKullanici).HasMaxLength(100);

            builder.HasOne(x => x.Firma)
                .WithMany()
                .HasForeignKey(x => x.FirmaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.KontrolKalemi)
                .WithMany()
                .HasForeignKey(x => x.KontrolKalemiId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => new { x.FirmaId, x.Yil, x.Ay, x.KontrolKalemiId }).IsUnique();

            // Matris bir ayın bütün firmalarını tek sorguda çeker.
            builder.HasIndex(x => new { x.Yil, x.Ay });
            builder.HasIndex(x => x.KontrolKalemiId);
        }
    }
}
