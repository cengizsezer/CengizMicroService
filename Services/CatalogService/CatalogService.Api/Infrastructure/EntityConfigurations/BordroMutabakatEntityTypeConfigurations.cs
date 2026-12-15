using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    public class BordroIcmalAyEntityTypeConfiguration : IEntityTypeConfiguration<BordroIcmalAy>
    {
        public void Configure(EntityTypeBuilder<BordroIcmalAy> builder)
        {
            builder.ToTable("BordroIcmalAylari");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Brut).HasPrecision(18, 2);
            builder.Property(x => x.SgkIsci).HasPrecision(18, 2);
            builder.Property(x => x.IssizlikIsci).HasPrecision(18, 2);
            builder.Property(x => x.SgkIsveren).HasPrecision(18, 2);
            builder.Property(x => x.IssizlikIsveren).HasPrecision(18, 2);
            builder.Property(x => x.TesvikIndirimi).HasPrecision(18, 2);
            builder.Property(x => x.OdenecekGv).HasPrecision(18, 2);
            builder.Property(x => x.OdenecekDv).HasPrecision(18, 2);
            builder.Property(x => x.Net).HasPrecision(18, 2);

            builder.Property(x => x.DosyaAdi)
                .IsRequired()
                .HasMaxLength(260);

            builder.HasOne(x => x.Firma)
                .WithMany()
                .HasForeignKey(x => x.FirmaId)
                .OnDelete(DeleteBehavior.Cascade);

            // (Firma, Yıl, Ay) tekil — idempotent yükleme bu birleşim üzerinden çalışır.
            // HasFilter(null): proje kuralı; kolonlar nullable değil, filtre zaten oluşmaz,
            // açıkça yazıldı ki ileride nullable kolon eklenirse sessizce filtre düşmesin.
            builder.HasIndex(x => new { x.FirmaId, x.Yil, x.Ay })
                .IsUnique()
                .HasFilter(null);
        }
    }

    public class BordroHesapEslemesiKaydiEntityTypeConfiguration : IEntityTypeConfiguration<BordroHesapEslemesiKaydi>
    {
        public void Configure(EntityTypeBuilder<BordroHesapEslemesiKaydi> builder)
        {
            builder.ToTable("BordroHesapEslemeleri");

            builder.HasKey(x => x.Id);

            // Birkaç kod listesi; uzunluk sınırı konmaz (FirmaKontrolMizanAgac.DugumlerJson gibi).
            builder.Property(x => x.EslemeJson)
                .IsRequired();

            builder.HasOne(x => x.Firma)
                .WithMany()
                .HasForeignKey(x => x.FirmaId)
                .OnDelete(DeleteBehavior.Cascade);

            // Firma başına tek eşleme.
            builder.HasIndex(x => x.FirmaId)
                .IsUnique()
                .HasFilter(null);
        }
    }
}
