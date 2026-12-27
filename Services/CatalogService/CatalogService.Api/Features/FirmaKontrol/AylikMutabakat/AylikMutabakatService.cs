using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat
{
    public interface IAylikMutabakatService
    {
        /// <summary>Saklanmaz; her çağrıda muavin, bordro, eşleştirme ve elle girilen tutarlardan hesaplanır.</summary>
        Task<AylikMutabakatDto> HesaplaAsync(int firmaId, int yil, CancellationToken ct = default);

        /// <summary>Tek beyan tutarı; null girişi siler. Alan ya da tutar geçersizse <see cref="ArgumentException"/>.</summary>
        Task BeyanKaydetAsync(int firmaId, int yil, int ay, BeyanTutariKaydetDto istek, CancellationToken ct = default);

        /// <summary>Tek banka hesabının ay sonu ekstre bakiyesi; null girişi siler.</summary>
        Task EkstreKaydetAsync(int firmaId, int yil, int ay, EkstreBakiyesiKaydetDto istek, CancellationToken ct = default);
    }

    public class AylikMutabakatService : IAylikMutabakatService
    {
        /// <summary>decimal(18,2) sütununa sığan üst sınır.</summary>
        private const decimal EnBuyukTutar = 1_000_000_000_000_000m;

        private readonly CatalogContext _db;
        private readonly ILucaMuaviniService _muavin;
        private readonly IBordroMutabakatService _bordro;

        public AylikMutabakatService(CatalogContext db, ILucaMuaviniService muavin, IBordroMutabakatService bordro)
        {
            _db = db;
            _muavin = muavin;
            _bordro = bordro;
        }

        public async Task<AylikMutabakatDto> HesaplaAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var firma = await _db.Firmalar.AsNoTracking().FirstOrDefaultAsync(f => f.Id == firmaId, ct) ?? throw FirmaYok(firmaId);

            var sonuc = AylikMutabakatHesaplayici.Hesapla(new AylikMutabakatGirdisi(
                yil,
                await _muavin.DefterAsync(firmaId, yil, ct),
                (await _bordro.IcmalGetirAsync(firmaId, yil, ct)).Aylar,
                await _bordro.EslemeGetirAsync(firmaId, ct),
                firma.MuhtasarDonemi,
                await _db.AylikBeyanTutarlari.AsNoTracking().Where(b => b.FirmaId == firmaId && b.Yil == yil).ToListAsync(ct),
                await _db.AylikEkstreBakiyeleri.AsNoTracking().Where(e => e.FirmaId == firmaId && e.Yil == yil).ToListAsync(ct)));
            sonuc.Muavin = await _muavin.OzetAsync(firmaId, yil, ct);
            return sonuc;
        }

        public async Task BeyanKaydetAsync(int firmaId, int yil, int ay, BeyanTutariKaydetDto istek, CancellationToken ct = default)
        {
            var tutar = TutarDogrula(istek.Tutar);
            await FirmaVarMiAsync(firmaId, ct);

            var kayit = await _db.AylikBeyanTutarlari.FirstOrDefaultAsync(b => b.FirmaId == firmaId && b.Yil == yil && b.Ay == ay, ct);
            var yeni = kayit is null;
            kayit ??= new AylikBeyanTutari { FirmaId = firmaId, Yil = yil, Ay = ay };

            switch (istek.Alan)
            {
                case nameof(AylikBeyanTutari.KdvDevreden): kayit.KdvDevreden = tutar; break;
                case nameof(AylikBeyanTutari.KdvOdenecek): kayit.KdvOdenecek = tutar; break;
                case nameof(AylikBeyanTutari.MuhtasarToplam): kayit.MuhtasarToplam = tutar; break;
                case nameof(AylikBeyanTutari.SgkToplam): kayit.SgkToplam = tutar; break;
                default: throw new ArgumentException($"Bilinmeyen alan: {istek.Alan}.");
            }
            kayit.GuncellenmeTarihi = DateTime.UtcNow;

            if (yeni && !kayit.Bos) _db.AylikBeyanTutarlari.Add(kayit);
            else if (!yeni && kayit.Bos) _db.AylikBeyanTutarlari.Remove(kayit);
            await _db.SaveChangesAsync(ct);
        }

        public async Task EkstreKaydetAsync(int firmaId, int yil, int ay, EkstreBakiyesiKaydetDto istek, CancellationToken ct = default)
        {
            var tutar = TutarDogrula(istek.Tutar);
            var kod = HesapKodlari.Normalize(istek.HesapKodu);
            if (!HesapKodlari.Kapsar("102", kod) || kod.Length > LucaMuaviniService.KodUzunlugu)
                throw new ArgumentException("Banka hesabı 102 ile başlamalı.");
            await FirmaVarMiAsync(firmaId, ct);

            var kayit = await _db.AylikEkstreBakiyeleri
                .FirstOrDefaultAsync(e => e.FirmaId == firmaId && e.Yil == yil && e.Ay == ay && e.HesapKodu == kod, ct);
            if (tutar is null)
            {
                if (kayit is not null) _db.AylikEkstreBakiyeleri.Remove(kayit);
            }
            else
            {
                if (kayit is null)
                {
                    kayit = new AylikEkstreBakiyesi { FirmaId = firmaId, Yil = yil, Ay = ay, HesapKodu = kod };
                    _db.AylikEkstreBakiyeleri.Add(kayit);
                }
                kayit.Bakiye = tutar.Value;
                kayit.GuncellenmeTarihi = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(ct);
        }

        private static decimal? TutarDogrula(decimal? tutar)
        {
            if (tutar is not { } t) return null;
            if (Math.Abs(t) >= EnBuyukTutar) throw new ArgumentException("Tutar çok büyük.");
            return Math.Round(t, 2, MidpointRounding.AwayFromZero);
        }

        private async Task FirmaVarMiAsync(int firmaId, CancellationToken ct)
        {
            if (!await _db.Firmalar.AnyAsync(f => f.Id == firmaId, ct)) throw FirmaYok(firmaId);
        }

        private static KeyNotFoundException FirmaYok(int firmaId) => new($"Firma bulunamadı: Id={firmaId}");
    }
}
