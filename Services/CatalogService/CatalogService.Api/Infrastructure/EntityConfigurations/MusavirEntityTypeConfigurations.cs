using CatalogService.Api.Features.Musavir;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Infrastructure.EntityConfigurations
{
    public class MusavirEntityTypeConfigurations :
        IEntityTypeConfiguration<MusavirYil>, IEntityTypeConfiguration<MusavirBolum>, IEntityTypeConfiguration<MusavirBelge>,
        IEntityTypeConfiguration<MusavirKart>, IEntityTypeConfiguration<MusavirIcerik>, IEntityTypeConfiguration<MusavirKalem>,
        IEntityTypeConfiguration<MusavirDeger>, IEntityTypeConfiguration<MusavirGecmis>
    {
        private const string Sema = CatalogContext.DEFAULT_SCHEMA;

        public void Configure(EntityTypeBuilder<MusavirYil> e)
        {
            e.ToTable("MusavirYillari", Sema);
            e.HasKey(x => x.Yil);
            e.Property(x => x.Yil).ValueGeneratedNever();
            e.Property(x => x.YenidenDegerleme).HasPrecision(9, 4);
        }

        public void Configure(EntityTypeBuilder<MusavirBolum> e)
        {
            e.ToTable("MusavirBolumleri", Sema);
            e.Property(x => x.Kod).IsRequired().HasMaxLength(20);
            e.Property(x => x.Ad).IsRequired().HasMaxLength(100);
            e.HasIndex(x => x.Kod).IsUnique();
        }

        public void Configure(EntityTypeBuilder<MusavirBelge> e)
        {
            e.ToTable("MusavirBelgeleri", Sema);
            e.Property(x => x.Kod).IsRequired().HasMaxLength(60);
            e.Property(x => x.Ad).IsRequired().HasMaxLength(250);
            e.Property(x => x.ResmiGazete).HasMaxLength(100);
            e.Property(x => x.Yururluk).HasMaxLength(50);
            e.Property(x => x.Adres).IsRequired().HasMaxLength(300);
            e.Property(x => x.OncekiKarsilik).HasMaxLength(100);
            e.Property(x => x.DosyaEkleyen).HasMaxLength(100);
            e.HasIndex(x => x.Kod).IsUnique();
            e.HasOne(x => x.Bolum).WithMany().HasForeignKey(x => x.BolumId).OnDelete(DeleteBehavior.Restrict);
        }

        public void Configure(EntityTypeBuilder<MusavirKart> e)
        {
            e.ToTable("MusavirKartlari", Sema);
            e.Property(x => x.Kod).IsRequired().HasMaxLength(30);
            e.Property(x => x.Baslik).IsRequired().HasMaxLength(150);
            e.HasIndex(x => x.Kod).IsUnique();
            e.HasOne(x => x.Bolum).WithMany().HasForeignKey(x => x.BolumId).OnDelete(DeleteBehavior.Restrict);
        }

        public void Configure(EntityTypeBuilder<MusavirIcerik> e)
        {
            e.ToTable("MusavirIcerikleri", Sema);
            e.Property(x => x.Metin).IsRequired().HasMaxLength(MusavirService.IcerikUzunlugu);
            e.HasIndex(x => new { x.KartId, x.Yil }).IsUnique();
            e.HasOne(x => x.Kart).WithMany().HasForeignKey(x => x.KartId).OnDelete(DeleteBehavior.Restrict);
        }

        public void Configure(EntityTypeBuilder<MusavirKalem> e)
        {
            e.ToTable("MusavirKalemleri", Sema);
            e.Property(x => x.Kod).IsRequired().HasMaxLength(100);
            e.Property(x => x.Ad).IsRequired().HasMaxLength(150);
            e.Property(x => x.Madde).IsRequired().HasMaxLength(100);
            e.Property(x => x.AnaAd).HasMaxLength(60);
            e.HasIndex(x => x.Kod).IsUnique();
            e.HasOne(x => x.Kart).WithMany().HasForeignKey(x => x.KartId).OnDelete(DeleteBehavior.Restrict);
        }

        public void Configure(EntityTypeBuilder<MusavirDeger> e)
        {
            e.ToTable("MusavirDegerleri", Sema);
            e.Property(x => x.Sayi).HasPrecision(18, 2);
            e.Property(x => x.Metin).HasMaxLength(MusavirService.DegerUzunlugu);
            e.HasIndex(x => new { x.KalemId, x.Yil }).IsUnique();
            e.HasOne(x => x.Kalem).WithMany().HasForeignKey(x => x.KalemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Belge).WithMany().HasForeignKey(x => x.BelgeId).OnDelete(DeleteBehavior.Restrict);
        }

        public void Configure(EntityTypeBuilder<MusavirGecmis> e)
        {
            e.ToTable("MusavirGecmisi", Sema);
            e.Property(x => x.Kullanici).HasMaxLength(100);
            e.HasIndex(x => x.KalemId);
            e.HasIndex(x => x.KartId);
            e.HasOne<MusavirKalem>().WithMany().HasForeignKey(x => x.KalemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MusavirKart>().WithMany().HasForeignKey(x => x.KartId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
