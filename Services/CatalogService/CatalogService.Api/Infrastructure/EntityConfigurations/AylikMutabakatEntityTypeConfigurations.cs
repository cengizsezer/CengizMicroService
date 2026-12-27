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
            builder.Ignore(x => x.PdfVar);
            builder.Ignore(x => x.KdvVar);

            builder.Property(x => x.KdvDevreden).HasPrecision(18, 2);
            builder.Property(x => x.KdvOdenecek).HasPrecision(18, 2);
            builder.Property(x => x.KdvOncekiDevreden).HasPrecision(18, 2);
            builder.Property(x => x.KdvIndirilecek).HasPrecision(18, 2);
            builder.Property(x => x.KdvSorumluIndirim).HasPrecision(18, 2);
            builder.Property(x => x.KdvToplam).HasPrecision(18, 2);
            builder.Property(x => x.KdvTecil).HasPrecision(18, 2);
            builder.Property(x => x.KdvIade).HasPrecision(18, 2);
            builder.Property(x => x.KdvIstisnaTeslim).HasPrecision(18, 2);
            builder.Property(x => x.KdvTeslimBedeli).HasPrecision(18, 2);
            builder.Property(x => x.KdvDonemTipi).HasMaxLength(20);
            builder.Property(x => x.KdvDevredenKaynak).HasConversion<byte?>();
            builder.Property(x => x.KdvOdenecekKaynak).HasConversion<byte?>();
            builder.Property(x => x.MuhtasarToplam).HasPrecision(18, 2);
            builder.Property(x => x.SgkToplam).HasPrecision(18, 2);

            builder.HasOne(x => x.Firma).WithMany().HasForeignKey(x => x.FirmaId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.FirmaId, x.Yil, x.Ay }).IsUnique().HasFilter(null);
        }
    }

    public class MuhtasarBeyaniEntityTypeConfiguration : IEntityTypeConfiguration<MuhtasarBeyani>
    {
        public void Configure(EntityTypeBuilder<MuhtasarBeyani> builder)
        {
            builder.ToTable("MuhtasarBeyanlari");
            builder.HasKey(x => x.Id);
            builder.Ignore(x => x.OdenecekToplam);
            builder.Ignore(x => x.UcAylik);
            builder.Ignore(x => x.Incelenmeli);
            builder.Ignore(x => x.PrimBolumuVar);

            builder.Property(x => x.DonemTipi).IsRequired().HasMaxLength(20);
            builder.Property(x => x.ToplamGayrisafi).HasPrecision(18, 2);
            builder.Property(x => x.ToplamKesinti).HasPrecision(18, 2);
            builder.Property(x => x.Terkin).HasPrecision(18, 2);
            builder.Property(x => x.Mahsup).HasPrecision(18, 2);
            builder.Property(x => x.Tecil).HasPrecision(18, 2);
            builder.Property(x => x.Iade).HasPrecision(18, 2);
            builder.Property(x => x.OdenecekVergi).HasPrecision(18, 2);
            builder.Property(x => x.OdenecekDamga).HasPrecision(18, 2);
            builder.Property(x => x.PrimeEsasKazanc).HasPrecision(18, 2);
            builder.Property(x => x.Ikramiye).HasPrecision(18, 2);

            builder.HasOne(x => x.Firma).WithMany().HasForeignKey(x => x.FirmaId).OnDelete(DeleteBehavior.Cascade);
            builder.HasMany(x => x.Satirlar).WithOne().HasForeignKey(x => x.BeyanId).IsRequired().OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.FirmaId, x.Yil, x.Ay }).IsUnique().HasFilter(null);
        }
    }

    public class MuhtasarBeyanSatiriEntityTypeConfiguration : IEntityTypeConfiguration<MuhtasarBeyanSatiri>
    {
        public void Configure(EntityTypeBuilder<MuhtasarBeyanSatiri> builder)
        {
            builder.ToTable("MuhtasarBeyanSatirlari");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.TurKodu).IsRequired().HasMaxLength(3);
            builder.Property(x => x.Gayrisafi).HasPrecision(18, 2);
            builder.Property(x => x.Kesinti).HasPrecision(18, 2);
            builder.HasIndex(x => new { x.BeyanId, x.TurKodu }).IsUnique().HasFilter(null);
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
