using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    public class LucaMuaviniEntityTypeConfiguration : IEntityTypeConfiguration<LucaMuavini>
    {
        public void Configure(EntityTypeBuilder<LucaMuavini> builder)
        {
            builder.ToTable("LucaMuavinleri");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.DosyaAdi).IsRequired().HasMaxLength(LucaMuaviniService.DosyaAdiUzunlugu);
            builder.Property(x => x.Unvan).IsRequired().HasMaxLength(LucaMuaviniService.AdUzunlugu);
            builder.Property(x => x.SonFisTarihi).HasColumnType("date");
            builder.Property(x => x.ToplamTutar).HasPrecision(18, 2);

            builder.HasOne(x => x.Firma).WithMany().HasForeignKey(x => x.FirmaId).OnDelete(DeleteBehavior.Cascade);
            builder.HasMany(x => x.Satirlar).WithOne().HasForeignKey(s => s.MuavinId).OnDelete(DeleteBehavior.Cascade);

            // Firma ve yıl başına tek muavin.
            builder.HasIndex(x => new { x.FirmaId, x.Yil }).IsUnique().HasFilter(null);
        }
    }

    public class LucaMuavinSatiriEntityTypeConfiguration : IEntityTypeConfiguration<LucaMuavinSatiri>
    {
        public void Configure(EntityTypeBuilder<LucaMuavinSatiri> builder)
        {
            builder.ToTable("LucaMuavinSatirlari");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.HesapKodu).IsRequired().HasMaxLength(LucaMuaviniService.KodUzunlugu);
            builder.Property(x => x.HesapAdi).IsRequired().HasMaxLength(LucaMuaviniService.AdUzunlugu);
            builder.Property(x => x.Tarih).HasColumnType("date");
            builder.Property(x => x.FisNo).IsRequired().HasMaxLength(LucaMuaviniService.FisNoUzunlugu);
            builder.Property(x => x.Aciklama).IsRequired().HasMaxLength(LucaMuaviniService.AciklamaUzunlugu);
            builder.Property(x => x.Borc).HasPrecision(18, 2);
            builder.Property(x => x.Alacak).HasPrecision(18, 2);

            // Hesap koduna ve tarihe göre okuma.
            builder.HasIndex(x => new { x.MuavinId, x.HesapKodu, x.Tarih });
        }
    }
}
