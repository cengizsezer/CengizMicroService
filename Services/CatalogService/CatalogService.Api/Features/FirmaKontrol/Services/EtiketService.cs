using CatalogService.Api.Features.FirmaKontrol.Domain;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.FirmaKontrol.Services
{
    /// <summary>
    /// Etiket tanımlarını OKUR (Gelir Tablosu'nun yönetsel görünümü ve etiket kırılımı için).
    /// Tanımları düzenleyen Etiketler sekmesi kaldırıldı (2026-12-22); yazma uçları da onunla gitti.
    /// </summary>
    public class EtiketService : IEtiketService
    {
        private readonly CatalogContext _db;

        public EtiketService(CatalogContext db) => _db = db;

        public async Task<List<EtiketBoyutuDto>> GetBoyutlarAsync(int firmaId, CancellationToken ct = default)
        {
            var boyutlar = await _db.EtiketBoyutlari
                .AsNoTracking()
                .Include(b => b.Degerler)
                .Include(b => b.Kurallar)
                .Where(b => b.Kapsam == EtiketKapsami.TumFirmalar || b.FirmaId == firmaId)
                .OrderBy(b => b.Sira).ThenBy(b => b.Id)
                .ToListAsync(ct);

            return boyutlar.Select(b => new EtiketBoyutuDto
            {
                Id = b.Id,
                Ad = b.Ad,
                Kapsam = b.Kapsam,
                FirmaId = b.FirmaId,
                Sira = b.Sira,
                KapsamHesaplari = b.KapsamHesaplari,

                Degerler = b.Degerler
                    .OrderBy(d => d.Sira).ThenBy(d => d.Id)
                    .Select(d => new EtiketDegeriDto
                    {
                        Id = d.Id,
                        BoyutId = d.BoyutId,
                        Ad = d.Ad,
                        Renk = d.Renk,
                        Sira = d.Sira,
                        FirmaId = d.FirmaId
                    }).ToList(),

                // Yalnızca bu firmada geçerli kurallar: tüm firmalar (null) + bu firma.
                Kurallar = b.Kurallar
                    .Where(k => k.FirmaId == null || k.FirmaId == firmaId)
                    .OrderBy(k => k.Sira).ThenBy(k => k.Id)
                    .Select(k => new EtiketKuraliDto
                    {
                        Id = k.Id,
                        BoyutId = k.BoyutId,
                        Sira = k.Sira,
                        EslesmeTipi = k.EslesmeTipi,
                        Desen = k.Desen,
                        DegerId = k.DegerId,
                        FirmaId = k.FirmaId
                    }).ToList()
            }).ToList();
        }
    }
}
