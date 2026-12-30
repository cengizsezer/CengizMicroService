using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.BeyannameIndirme
{
    /// <summary>
    /// Bir "İndir" isteği. ORKA'nın <c>AjanIsleri</c> kuyruğundan bilerek ayrı: orada iş tek firmaya bağlı ve
    /// ajan başına tek açık iş kuralı var, burada bir iş çok firmayı gezer ve sıraya girer.
    /// </summary>
    public class IndirmeIsi
    {
        public Guid Id { get; set; }
        /// <summary>GİB'e yükleme tarihi aralığı; vergilendirme dönemi değil.</summary>
        public DateOnly Baslangic { get; set; }
        public DateOnly Bitis { get; set; }
        /// <summary>Eşzamanlılık belirteci: aynı işi iki program alamaz.</summary>
        public IndirmeDurumu Durum { get; set; }
        public string? Mesaj { get; set; }
        public string? AjanId { get; set; }
        /// <summary>İşin programa kaç kez verildiği. Kopan iş sınırlı sayıda yeniden verilir.</summary>
        public int Deneme { get; set; }
        public string OlusturanId { get; set; } = "";
        public string OlusturanAd { get; set; } = "";
        public string? IptalEdenAd { get; set; }
        public DateTime OlusturmaZamani { get; set; }
        public DateTime? BaslamaZamani { get; set; }
        public DateTime? BitisZamani { get; set; }
        public DateTime? SonSesZamani { get; set; }
        public List<IndirmeFirmasi> Firmalar { get; set; } = new();
        public bool Acik => Durum is IndirmeDurumu.Bekliyor or IndirmeDurumu.Calisiyor;
    }

    public enum IndirmeDurumu { Bekliyor = 0, Calisiyor = 1, Tamamlandi = 2, Basarisiz = 3, IptalEdildi = 4 }

    public class IndirmeFirmasi
    {
        public int Id { get; set; }
        public Guid IsId { get; set; }
        public int FirmaId { get; set; }
        public int Sira { get; set; }
        public IndirmeFirmaDurumu Durum { get; set; }
        public string? Not { get; set; }
        public int Indi { get; set; }
        public int Atlandi { get; set; }
        public int Hatali { get; set; }
    }

    public enum IndirmeFirmaDurumu { Bekliyor = 0, Calisiyor = 1, Tamam = 2, Bulunamadi = 3, Hatali = 4 }

    public class IndirilenBelge
    {
        public Guid Id { get; set; }
        public int FirmaId { get; set; }
        /// <summary>Programın belge anahtarı: tür, dönem, şube, yükleme zamanı, B/T. Aynı belge ikinci kez kaydedilmez.</summary>
        public string Anahtar { get; set; } = "";
        public string Tur { get; set; } = "";
        /// <summary>Vergilendirme dönemi, yyyy-MM.</summary>
        public string Donem { get; set; } = "";
        public bool Tahakkuk { get; set; }
        public DateTime YuklemeZamani { get; set; }
        public string? Not { get; set; }
        public int Boyut { get; set; }
        public string Sha256 { get; set; } = "";
        public Guid IsId { get; set; }
        public string AjanId { get; set; } = "";
        public DateTime EklenmeZamani { get; set; }
        /// <summary>Ayrı tabloda: listeler PDF baytlarını çekmesin.</summary>
        public BelgeIcerigi? Icerik { get; set; }
    }

    public class BelgeIcerigi
    {
        public Guid BelgeId { get; set; }
        public byte[] Pdf { get; set; } = Array.Empty<byte>();
    }

    /// <summary>Kim hangi belgeyi indirdi.</summary>
    public class BelgeErisimi
    {
        public long Id { get; set; }
        public Guid BelgeId { get; set; }
        public int FirmaId { get; set; }
        public string KullaniciId { get; set; } = "";
        public string KullaniciAd { get; set; } = "";
        public bool Toplu { get; set; }
        public DateTime Zaman { get; set; }
    }

    public static class IndirmeTablolari
    {
        public static void Kur(ModelBuilder m)
        {
            m.Entity<IndirmeIsi>(b =>
            {
                b.ToTable("BeyannameIndirmeIsleri", CatalogContext.DEFAULT_SCHEMA);
                b.Property(x => x.Id).ValueGeneratedNever();
                b.Property(x => x.Durum).IsConcurrencyToken();
                b.Property(x => x.Mesaj).HasMaxLength(500);
                b.Property(x => x.AjanId).HasMaxLength(64);
                b.Property(x => x.OlusturanId).HasMaxLength(64);
                b.Property(x => x.OlusturanAd).HasMaxLength(150);
                b.Property(x => x.IptalEdenAd).HasMaxLength(150);
                b.Ignore(x => x.Acik);
                b.HasMany(x => x.Firmalar).WithOne().HasForeignKey(x => x.IsId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(x => new { x.Durum, x.OlusturmaZamani });
            });
            m.Entity<IndirmeFirmasi>(b =>
            {
                b.ToTable("BeyannameIndirmeFirmalari", CatalogContext.DEFAULT_SCHEMA);
                b.Property(x => x.Not).HasMaxLength(500);
                b.HasIndex(x => new { x.IsId, x.FirmaId }).IsUnique();
            });
            m.Entity<IndirilenBelge>(b =>
            {
                b.ToTable("BeyannameBelgeleri", CatalogContext.DEFAULT_SCHEMA);
                b.Property(x => x.Id).ValueGeneratedNever();
                b.Property(x => x.Anahtar).HasMaxLength(150);
                b.Property(x => x.Tur).HasMaxLength(30);
                b.Property(x => x.Donem).HasMaxLength(7);
                b.Property(x => x.Not).HasMaxLength(200);
                b.Property(x => x.Sha256).HasMaxLength(64);
                b.Property(x => x.AjanId).HasMaxLength(64);
                b.HasOne(x => x.Icerik).WithOne().HasForeignKey<BelgeIcerigi>(x => x.BelgeId).OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(x => new { x.FirmaId, x.Anahtar }).IsUnique();
                b.HasIndex(x => x.YuklemeZamani);
            });
            m.Entity<BelgeIcerigi>(b =>
            {
                b.ToTable("BeyannameBelgeIcerikleri", CatalogContext.DEFAULT_SCHEMA);
                b.HasKey(x => x.BelgeId);
                b.Property(x => x.BelgeId).ValueGeneratedNever();
            });
            m.Entity<BelgeErisimi>(b =>
            {
                b.ToTable("BeyannameBelgeErisimleri", CatalogContext.DEFAULT_SCHEMA);
                b.Property(x => x.KullaniciId).HasMaxLength(64);
                b.Property(x => x.KullaniciAd).HasMaxLength(150);
                b.HasIndex(x => x.BelgeId);
            });
        }
    }
}
