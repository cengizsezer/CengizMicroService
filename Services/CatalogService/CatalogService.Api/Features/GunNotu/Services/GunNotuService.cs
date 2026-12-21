using System.Text.RegularExpressions;
using CatalogService.Api.Features.GunNotu.Domain;
using CatalogService.Api.Features.GunNotu.Dtos;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.GunNotu.Services
{
    /// <summary>Kural ihlali (400). Alan adı istemcideki hata gösterimi için.</summary>
    public sealed class GunNotuKuralException : Exception
    {
        public string Alan { get; }
        public GunNotuKuralException(string alan, string mesaj) : base(mesaj) => Alan = alan;
    }

    public interface IGunNotuService
    {
        Task<List<GunNotuDto>> ListeAsync(string tenantNo, string kullaniciId, DateOnly baslangic, DateOnly bitis, CancellationToken ct);

        /// <summary>Varsa güncelle, yoksa ekle. Metin boşsa notu siler ve <c>null</c> döner.</summary>
        Task<GunNotuDto?> KaydetAsync(string tenantNo, string kullaniciId, DateOnly tarih, GunNotuKaydetDto dto, CancellationToken ct);

        /// <summary>Not yoksa da hata vermez (idempotent).</summary>
        Task SilAsync(string tenantNo, string kullaniciId, DateOnly tarih, CancellationToken ct);
    }

    public sealed class GunNotuService : IGunNotuService
    {
        public const int MetinAzami = 1000;
        /// <summary>Yıl görünümü ~1 yıl ister; üstü reddedilir.</summary>
        public const int AralikAzamiGun = 400;

        private static readonly Regex RenkDeseni = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

        private readonly CatalogContext _db;

        public GunNotuService(CatalogContext db) => _db = db;

        public async Task<List<GunNotuDto>> ListeAsync(string tenantNo, string kullaniciId, DateOnly baslangic, DateOnly bitis, CancellationToken ct)
        {
            if (bitis < baslangic)
                throw new GunNotuKuralException("bitis", "Bitiş başlangıçtan önce olamaz.");
            if (bitis.DayNumber - baslangic.DayNumber > AralikAzamiGun)
                throw new GunNotuKuralException("bitis", $"Aralık en fazla {AralikAzamiGun} gün olabilir.");

            return await _db.GunNotlari
                .AsNoTracking()
                .Where(x => x.TenantNo == tenantNo && x.KullaniciId == kullaniciId
                            && x.Tarih >= baslangic && x.Tarih <= bitis)
                .OrderBy(x => x.Tarih)
                .Select(x => new GunNotuDto
                {
                    Tarih = x.Tarih,
                    Metin = x.Metin,
                    Renk = x.Renk,
                    Saat = x.Saat,
                    Igneli = x.Igneli,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(ct);
        }

        public async Task<GunNotuDto?> KaydetAsync(string tenantNo, string kullaniciId, DateOnly tarih, GunNotuKaydetDto dto, CancellationToken ct)
        {
            var metin = dto.Metin?.Trim() ?? string.Empty;
            if (metin.Length == 0)
            {
                await SilAsync(tenantNo, kullaniciId, tarih, ct);
                return null;
            }

            if (metin.Length > MetinAzami)
                throw new GunNotuKuralException("metin", $"Not en fazla {MetinAzami} karakter olabilir.");

            var renk = (dto.Renk ?? string.Empty).Trim();
            if (!RenkDeseni.IsMatch(renk))
                throw new GunNotuKuralException("renk", "Renk #RRGGBB biçiminde olmalı.");
            renk = renk.ToUpperInvariant();

            var kayit = await Bul(tenantNo, kullaniciId, tarih, ct);
            if (kayit is null)
            {
                kayit = new GunNotuKaydi { TenantNo = tenantNo, KullaniciId = kullaniciId, Tarih = tarih };
                _db.GunNotlari.Add(kayit);
            }
            Uygula(kayit, metin, renk, dto);

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException) when (_db.Entry(kayit).State == EntityState.Added)
            {
                // Aynı gün için eşzamanlı iki ekleme: unique index ikinciyi reddeder → mevcut kaydı güncelle.
                _db.Entry(kayit).State = EntityState.Detached;
                kayit = await Bul(tenantNo, kullaniciId, tarih, ct)
                        ?? throw new InvalidOperationException("Gün notu kaydedilemedi.");
                Uygula(kayit, metin, renk, dto);
                await _db.SaveChangesAsync(ct);
            }

            return new GunNotuDto
            {
                Tarih = kayit.Tarih,
                Metin = kayit.Metin,
                Renk = kayit.Renk,
                Saat = kayit.Saat,
                Igneli = kayit.Igneli,
                UpdatedAt = kayit.UpdatedAt
            };
        }

        public async Task SilAsync(string tenantNo, string kullaniciId, DateOnly tarih, CancellationToken ct)
        {
            await _db.GunNotlari
                .Where(x => x.TenantNo == tenantNo && x.KullaniciId == kullaniciId && x.Tarih == tarih)
                .ExecuteDeleteAsync(ct);
        }

        private Task<GunNotuKaydi?> Bul(string tenantNo, string kullaniciId, DateOnly tarih, CancellationToken ct)
            => _db.GunNotlari.FirstOrDefaultAsync(
                x => x.TenantNo == tenantNo && x.KullaniciId == kullaniciId && x.Tarih == tarih, ct);

        private static void Uygula(GunNotuKaydi kayit, string metin, string renk, GunNotuKaydetDto dto)
        {
            kayit.Metin = metin;
            kayit.Renk = renk;
            // Saniye/kesir taşımasın: saat seçici dakika hassasiyetinde.
            kayit.Saat = dto.Saat is TimeOnly s ? new TimeOnly(s.Hour, s.Minute) : null;
            kayit.Igneli = dto.Igneli;
            kayit.UpdatedAt = DateTime.UtcNow;
        }
    }
}
