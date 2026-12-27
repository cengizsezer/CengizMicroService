using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Domain;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Models;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.FirmaKontrol.LucaMuavin
{
    public class LucaMuaviniService : ILucaMuaviniService
    {
        public const int KodUzunlugu = 50;
        public const int AdUzunlugu = 200;
        public const int FisNoUzunlugu = 30;
        public const int AciklamaUzunlugu = 500;
        public const int DosyaAdiUzunlugu = 260;

        private readonly CatalogContext _db;

        public LucaMuaviniService(CatalogContext db) => _db = db;

        public async Task<LucaMuavinYuklemeSonucuDto> YukleAsync(
            int firmaId, int yil, Stream dosya, string dosyaAdi, bool unvanOnay, CancellationToken ct = default)
        {
            var firma = await _db.Firmalar.AsNoTracking().FirstOrDefaultAsync(f => f.Id == firmaId, ct)
                ?? throw new KeyNotFoundException($"Firma bulunamadı: Id={firmaId}");

            var oku = LucaMuavinOkuyucu.Oku(dosya, yil);
            var sonuc = new LucaMuavinYuklemeSonucuDto { DosyaUnvani = oku.Unvan, FirmaUnvani = firma.Unvan };
            if (!oku.Gecerli)
            {
                sonuc.Hatalar.AddRange(oku.Hatalar);
                return sonuc;
            }

            if (oku.Satirlar.Any(s => s.HesapKodu.Length > KodUzunlugu || s.FisNo.Length > FisNoUzunlugu))
            {
                sonuc.Hatalar.Add("Dosyada beklenenden uzun hesap kodu ya da fiş numarası var. Kaydedilmedi.");
                return sonuc;
            }

            if (!unvanOnay && !SadeMetin.UnvanBenzer(oku.Unvan, firma.Unvan, firma.KisaAd))
            {
                sonuc.UnvanOnayiGerekli = true;
                return sonuc;
            }

            var yeni = new LucaMuavini
            {
                FirmaId = firmaId,
                Yil = yil,
                DosyaAdi = Kisalt(Path.GetFileName(dosyaAdi ?? string.Empty).Trim(), DosyaAdiUzunlugu),
                Unvan = Kisalt(oku.Unvan, AdUzunlugu),
                SonFisTarihi = oku.Satirlar.Max(s => s.Tarih),
                YuklenmeTarihi = DateTime.UtcNow,
                HesapSayisi = oku.HesapSayisi,
                SatirSayisi = oku.Satirlar.Count,
                ToplamTutar = oku.Satirlar.Sum(s => s.Borc),
                Satirlar = oku.Satirlar.Select(s => new LucaMuavinSatiri
                {
                    HesapKodu = s.HesapKodu,
                    HesapAdi = Kisalt(s.HesapAdi, AdUzunlugu),
                    Tarih = s.Tarih,
                    FisNo = s.FisNo,
                    Aciklama = Kisalt(s.Aciklama, AciklamaUzunlugu),
                    Borc = s.Borc,
                    Alacak = s.Alacak,
                }).ToList(),
            };

            // Eskinin silinmesi ve yeninin yazılması tek SaveChanges = tek transaction: hata olursa eskisi kalır.
            // Satırları veritabanı siler (cascade), belleğe alınmaz; cascade'i olmayan InMemory'de (testler) elle silinir.
            var eski = await _db.LucaMuavinleri.FirstOrDefaultAsync(m => m.FirmaId == firmaId && m.Yil == yil, ct);
            if (eski is not null)
            {
                if (!_db.Database.IsRelational())
                    _db.LucaMuavinSatirlari.RemoveRange(await _db.LucaMuavinSatirlari.Where(s => s.MuavinId == eski.Id).ToListAsync(ct));
                _db.LucaMuavinleri.Remove(eski);
            }
            _db.LucaMuavinleri.Add(yeni);
            await _db.SaveChangesAsync(ct);

            sonuc.Kaydedildi = true;
            sonuc.Muavin = Dto(yeni);
            return sonuc;
        }

        public async Task<LucaMuavinOzetDto?> OzetAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var m = await _db.LucaMuavinleri.AsNoTracking().FirstOrDefaultAsync(x => x.FirmaId == firmaId && x.Yil == yil, ct);
            return m is null ? null : Dto(m);
        }

        public async Task<MuavinDefteri?> DefterAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var satirlar = await Oku(Sorgu(firmaId, yil)).ToListAsync(ct);
            return satirlar.Count == 0 ? null : new MuavinDefteri(yil, satirlar);
        }

        public async Task<IReadOnlyList<MuavinSatiri>> SatirlarAsync(
            int firmaId, int yil, string hesapKodu, DateTime? bas = null, DateTime? bit = null, CancellationToken ct = default)
        {
            var kod = HesapKodlari.Normalize(hesapKodu);
            if (kod.Length == 0) return [];

            var alt = kod + " ";
            var sorgu = Sorgu(firmaId, yil).Where(s => s.HesapKodu == kod || s.HesapKodu.StartsWith(alt));
            if (bas is { } b) sorgu = sorgu.Where(s => s.Tarih >= b.Date);
            if (bit is { } e) sorgu = sorgu.Where(s => s.Tarih <= e.Date);
            return await Oku(sorgu).ToListAsync(ct);
        }

        private IQueryable<LucaMuavinSatiri> Sorgu(int firmaId, int yil) =>
            from m in _db.LucaMuavinleri.AsNoTracking()
            where m.FirmaId == firmaId && m.Yil == yil
            join s in _db.LucaMuavinSatirlari.AsNoTracking() on m.Id equals s.MuavinId
            select s;

        private static IQueryable<MuavinSatiri> Oku(IQueryable<LucaMuavinSatiri> sorgu) =>
            sorgu.OrderBy(s => s.HesapKodu).ThenBy(s => s.Tarih).ThenBy(s => s.Id)
                .Select(s => new MuavinSatiri(s.HesapKodu, s.HesapAdi, s.Tarih, s.FisNo, s.Aciklama, s.Borc, s.Alacak));

        private static LucaMuavinOzetDto Dto(LucaMuavini m) => new()
        {
            Yil = m.Yil,
            DosyaAdi = m.DosyaAdi,
            Unvan = m.Unvan,
            SonFisTarihi = m.SonFisTarihi,
            YuklenmeTarihi = m.YuklenmeTarihi,
            HesapSayisi = m.HesapSayisi,
            SatirSayisi = m.SatirSayisi,
            ToplamTutar = m.ToplamTutar,
        };

        private static string Kisalt(string metin, int uzunluk) => metin.Length <= uzunluk ? metin : metin[..uzunluk];
    }
}
