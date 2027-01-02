using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogService.Api.Features.Payroll.Parametreler
{
    /// <summary>Değerin nereden geldiği. Boş değerin durumu yoktur, <see cref="Yeni"/> saklanır.</summary>
    public enum BordroDegerDurumu
    {
        /// <summary>Elle girildi.</summary>
        Yeni = 0,
        /// <summary>Önceki yılın değeri kesin olarak sürüyor.</summary>
        Devam = 1,
        /// <summary>Önceki yılın değeri, mevzuat çıkana kadar geçici.</summary>
        Gecici = 2
    }

    /// <summary>
    /// Ekrandan girilen TASLAK bordro değeri. Hesap bu tabloyu okumaz (kaynak: <see cref="KodBordroParametreKaynagi"/>).
    /// Silinen değerin satırı kalır (<see cref="Deger"/> null) ki sürüm sayacı geri sarmasın.
    /// </summary>
    public class BordroParametreDegeri
    {
        public int Id { get; set; }
        public int Yil { get; set; }
        /// <summary>Değerin geçerli olduğu ilk ay. Şimdilik hep 1; yıl içi değişiklik için ayrıldı.</summary>
        public int GecerliAy { get; set; } = 1;
        public string Anahtar { get; set; } = "";
        public decimal? Deger { get; set; }
        public BordroDegerDurumu Durum { get; set; }
        public string? Dayanak { get; set; }
        /// <summary>Bugünkü değeri giren kişi; yalnız değer ya da durum değişince değişir. Doğrulama yasağı buna bakar.</summary>
        public string Giren { get; set; } = "";
        public DateTime GirisZamani { get; set; }
        public string? Dogrulayan { get; set; }
        public DateTime? DogrulamaZamani { get; set; }
        /// <summary>Eşzamanlı kayıt denetimi: her yazmada bir artar.</summary>
        public int Surum { get; set; }
    }

    public enum BordroParametreIslemi { Girildi = 1, Degisti = 2, Silindi = 3, DayanakDegisti = 4, Dogrulandi = 5, DogrulamaKalkti = 6, DurumDegisti = 7 }

    /// <summary>Yalnız eklenir; güncelleme ve silme <c>CatalogContext.SaveChangesAsync</c>'te reddedilir.</summary>
    public class BordroParametreGecmisi
    {
        public long Id { get; set; }
        public int Yil { get; set; }
        public int GecerliAy { get; set; }
        public string Anahtar { get; set; } = "";
        public BordroParametreIslemi Islem { get; set; }
        public decimal? Eski { get; set; }
        public decimal? Yeni { get; set; }
        /// <summary>İşlemden sonraki durum.</summary>
        public BordroDegerDurumu Durum { get; set; }
        public string? Dayanak { get; set; }
        public string Kisi { get; set; } = "";
        public DateTime Zaman { get; set; }
    }

    public class BordroParametreConfigurations :
        IEntityTypeConfiguration<BordroParametreDegeri>, IEntityTypeConfiguration<BordroParametreGecmisi>
    {
        private const string Sema = Infrastructure.Context.CatalogContext.DEFAULT_SCHEMA;

        public void Configure(EntityTypeBuilder<BordroParametreDegeri> e)
        {
            e.ToTable("BordroParametreDegerleri", Sema);
            e.Property(x => x.Anahtar).IsRequired().HasMaxLength(20);
            e.Property(x => x.Deger).HasPrecision(18, 4);
            e.Property(x => x.Dayanak).HasMaxLength(200);
            e.Property(x => x.Giren).IsRequired().HasMaxLength(50);
            e.Property(x => x.Dogrulayan).HasMaxLength(50);
            e.Property(x => x.Surum).IsConcurrencyToken();
            e.HasIndex(x => new { x.Yil, x.GecerliAy, x.Anahtar }).IsUnique();
        }

        public void Configure(EntityTypeBuilder<BordroParametreGecmisi> e)
        {
            e.ToTable("BordroParametreGecmisi", Sema);
            e.Property(x => x.Anahtar).IsRequired().HasMaxLength(20);
            e.Property(x => x.Eski).HasPrecision(18, 4);
            e.Property(x => x.Yeni).HasPrecision(18, 4);
            e.Property(x => x.Dayanak).HasMaxLength(200);
            e.Property(x => x.Kisi).IsRequired().HasMaxLength(50);
            e.HasIndex(x => new { x.Yil, x.Id });
        }
    }
}
