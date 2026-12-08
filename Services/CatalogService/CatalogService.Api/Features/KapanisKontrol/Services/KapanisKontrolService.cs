using CatalogService.Api.Features.KapanisKontrol.Domain;
using CatalogService.Api.Features.KapanisKontrol.Dtos;
using CatalogService.Api.Infrastructure.Auth;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.KapanisKontrol.Services
{
    /// <summary>Kural ihlali: controller 400 (ya da <see cref="Durum"/>) + { field, message } döner.</summary>
    public sealed class KapanisKontrolException : Exception
    {
        public string? Field { get; }
        public int Durum { get; }

        public KapanisKontrolException(string? field, string message, int durum = StatusCodes.Status400BadRequest) : base(message)
        {
            Field = field;
            Durum = durum;
        }

        public static KapanisKontrolException Bulunamadi(string ne) => new(null, $"{ne} bulunamadı.", StatusCodes.Status404NotFound);
    }

    public interface IKapanisKontrolService
    {
        Task<List<FirmaSecenekDto>> FirmalarAsync(CancellationToken ct = default);
        Task<MatrisDto> MatrisAsync(int yil, int ay, KontrolGrubu? grup, CancellationToken ct = default);
        Task<FirmaGorunumDto> FirmaGorunumAsync(int firmaId, int yil, int ay, CancellationToken ct = default);
        Task<DurumSonucDto> DurumKaydetAsync(DurumKaydetDto istek, CancellationToken ct = default);

        Task<List<KalemDto>> KalemlerAsync(CancellationToken ct = default);
        Task<KalemDto> KalemOlusturAsync(KalemOlusturDto istek, CancellationToken ct = default);
        Task<KalemDto> KalemAktiflikAsync(int kalemId, bool aktif, CancellationToken ct = default);

        Task<AtamaMatrisiDto> AtamalarAsync(KontrolGrubu? grup, CancellationToken ct = default);
        Task<AtamaSonucDto> AtamaAsync(AtamaDto istek, CancellationToken ct = default);
        Task<AtamaSonucDto> KalemTopluAtamaAsync(int kalemId, bool atanmis, CancellationToken ct = default);
        Task<AtamaSonucDto> FirmayaTumGenelleriAtaAsync(int firmaId, CancellationToken ct = default);
    }

    /// <summary>
    /// Aylık Kapanış Kontrolü. Okuma: firmalar = AKTİF firmalar (Firma.Aktif); kalemler = aktif
    /// kalemler. Hesaplar <see cref="KapanisMatrisKurucu"/>'da. Kalem silinmez, atama kaldırılınca
    /// geçmiş durum kayıtları silinmez.
    /// </summary>
    public class KapanisKontrolService : IKapanisKontrolService
    {
        public const int NotUzunlugu = 1000;

        private readonly CatalogContext _db;
        private readonly TimeProvider _saat;
        private readonly IHttpCurrentUser? _kullanici;

        public KapanisKontrolService(CatalogContext db, TimeProvider saat, IHttpCurrentUser? kullanici = null)
        {
            _db = db;
            _saat = saat;
            _kullanici = kullanici;
        }

        // ── Okuma ──────────────────────────────────────────────────────────────

        public async Task<List<FirmaSecenekDto>> FirmalarAsync(CancellationToken ct = default)
            => (await AktifFirmalarAsync(ct)).Select(f => new FirmaSecenekDto { Id = f.Id, Ad = f.Ad }).ToList();

        public async Task<MatrisDto> MatrisAsync(int yil, int ay, KontrolGrubu? grup, CancellationToken ct = default)
        {
            DonemDogrula(yil, ay);
            if (grup is not null) GrupDogrula(grup.Value);

            var firmalar = await AktifFirmalarAsync(ct);
            // Pasifler de gelir: o ay kaydı varsa salt okunur görünürler (kural KapanisMatrisKurucu.GorunurMu).
            var kalemler = await _db.KontrolKalemleri.AsNoTracking().ToListAsync(ct);
            var atamalar = (await _db.FirmaKontrolKalemleri.AsNoTracking()
                                     .Select(a => new { a.FirmaId, a.KontrolKalemiId }).ToListAsync(ct))
                           .Select(a => (a.FirmaId, a.KontrolKalemiId)).ToHashSet();
            var kayitlar = await _db.AylikKapanisKontrolleri.AsNoTracking()
                                    .Where(x => x.Yil == yil && x.Ay == ay).ToListAsync(ct);

            return KapanisMatrisKurucu.Kur(yil, ay, grup, firmalar, kalemler, atamalar, kayitlar);
        }

        public async Task<FirmaGorunumDto> FirmaGorunumAsync(int firmaId, int yil, int ay, CancellationToken ct = default)
        {
            DonemDogrula(yil, ay);
            var firma = await FirmaBulAsync(firmaId, ct);

            var kalemler = await _db.KontrolKalemleri.AsNoTracking()
                                    .Where(k => k.FirmaId == null || k.FirmaId == firmaId).ToListAsync(ct);
            var atanan = (await _db.FirmaKontrolKalemleri.AsNoTracking()
                                   .Where(a => a.FirmaId == firmaId).Select(a => a.KontrolKalemiId).ToListAsync(ct)).ToHashSet();
            var kayitlar = await _db.AylikKapanisKontrolleri.AsNoTracking()
                                    .Where(x => x.FirmaId == firmaId && x.Yil == yil && x.Ay == ay).ToListAsync(ct);

            return KapanisMatrisKurucu.Firma(yil, ay, firma, kalemler, atanan, kayitlar);
        }

        // ── Durum yazma ────────────────────────────────────────────────────────

        public async Task<DurumSonucDto> DurumKaydetAsync(DurumKaydetDto istek, CancellationToken ct = default)
        {
            DonemDogrula(istek.Yil, istek.Ay);
            if (!Enum.IsDefined(istek.Durum))
                throw new KapanisKontrolException("durum", "Geçersiz durum.");

            var not = string.IsNullOrWhiteSpace(istek.Not) ? null : istek.Not.Trim();
            if (not is { Length: > NotUzunlugu })
                throw new KapanisKontrolException("not", $"Not en çok {NotUzunlugu} karakter olabilir.");

            await FirmaBulAsync(istek.FirmaId, ct);
            var kalem = await _db.KontrolKalemleri.AsNoTracking().FirstOrDefaultAsync(k => k.Id == istek.KalemId, ct)
                        ?? throw KapanisKontrolException.Bulunamadi("Kalem");
            if (!kalem.Aktif)
                throw new KapanisKontrolException("kalemId", "Kalem pasif; durumu değiştirilemez.");
            if (kalem.FirmaId is not null && kalem.FirmaId != istek.FirmaId)
                throw new KapanisKontrolException("kalemId", "Kalem başka bir firmaya özel.");

            var atanmis = await _db.FirmaKontrolKalemleri.AnyAsync(a => a.FirmaId == istek.FirmaId && a.KontrolKalemiId == istek.KalemId, ct);
            if (KapanisMatrisKurucu.HucreTuruBul(atanmis, KapanisAyMaskesi.DonemdeMi(kalem.AyMaskesi, istek.Ay), kayitVar: false, aktif: kalem.Aktif) != HucreTuru.Acik)
                throw new KapanisKontrolException("kalemId",
                    atanmis ? "Bu ay bu kalemin dönemi değil." : "Kalem bu firmaya atanmamış; geçmiş kayıt salt okunurdur.");

            var sonuc = new DurumSonucDto
            {
                FirmaId = istek.FirmaId, Yil = istek.Yil, Ay = istek.Ay, KalemId = istek.KalemId,
                Durum = istek.Durum, Not = not
            };

            try
            {
                await UpsertAsync(istek, not, sonuc, ct);
            }
            catch (DbUpdateException)
            {
                // Aynı hücreye eşzamanlı ikinci yazma (unique index çakışması ya da araya giren silme):
                // izlenen yarım değişiklikleri at, güncel kaydı yeniden oku ve bir kez daha uygula.
                // Kullanıcı hata görmez; ikinci deneme de düşerse gerçek bir hatadır ve yukarı çıkar.
                _db.ChangeTracker.Clear();
                await UpsertAsync(istek, not, sonuc, ct);
            }

            return sonuc;
        }

        /// <summary>
        /// Upsert: kayıt varsa güncellenir, yoksa eklenir. Bakılmadı + not yok = kayıt yokla aynı anlam;
        /// tablo dolmasın diye varsa silinir.
        /// </summary>
        private async Task UpsertAsync(DurumKaydetDto istek, string? not, DurumSonucDto sonuc, CancellationToken ct)
        {
            var kayit = await _db.AylikKapanisKontrolleri.FirstOrDefaultAsync(x =>
                x.FirmaId == istek.FirmaId && x.Yil == istek.Yil && x.Ay == istek.Ay && x.KontrolKalemiId == istek.KalemId, ct);

            if (istek.Durum == KontrolDurumu.Bakilmadi && not is null)
            {
                if (kayit is not null)
                {
                    _db.AylikKapanisKontrolleri.Remove(kayit);
                    await _db.SaveChangesAsync(ct);
                }
                sonuc.GuncelleyenKullanici = null;
                sonuc.GuncellemeTarihi = null;
                return;
            }

            if (kayit is null)
            {
                kayit = new AylikKapanisKontrol
                {
                    FirmaId = istek.FirmaId, Yil = istek.Yil, Ay = istek.Ay, KontrolKalemiId = istek.KalemId
                };
                _db.AylikKapanisKontrolleri.Add(kayit);
            }

            kayit.Durum = istek.Durum;
            kayit.Not = not;
            kayit.GuncelleyenKullanici = KullaniciAdi();
            kayit.GuncellemeTarihi = _saat.GetUtcNow().UtcDateTime;
            await _db.SaveChangesAsync(ct);

            sonuc.GuncelleyenKullanici = kayit.GuncelleyenKullanici;
            sonuc.GuncellemeTarihi = kayit.GuncellemeTarihi;
        }

        // ── Kalemler ───────────────────────────────────────────────────────────

        public async Task<List<KalemDto>> KalemlerAsync(CancellationToken ct = default)
        {
            var kalemler = await _db.KontrolKalemleri.AsNoTracking().Include(k => k.Firma).ToListAsync(ct);
            var sayilar = await _db.FirmaKontrolKalemleri.AsNoTracking()
                                   .Where(a => a.Firma!.Aktif)
                                   .GroupBy(a => a.KontrolKalemiId)
                                   .Select(g => new { g.Key, Sayi = g.Count() })
                                   .ToDictionaryAsync(x => x.Key, x => x.Sayi, ct);

            return KapanisMatrisKurucu.Sirala(kalemler)
                .Select(k => KalemDtoYap(k, sayilar.GetValueOrDefault(k.Id)))
                .ToList();
        }

        public async Task<KalemDto> KalemOlusturAsync(KalemOlusturDto istek, CancellationToken ct = default)
        {
            var ad = istek.Ad?.Trim();
            if (string.IsNullOrEmpty(ad))
                throw new KapanisKontrolException("ad", "Ad zorunlu.");
            if (ad.Length > 200)
                throw new KapanisKontrolException("ad", "Ad en çok 200 karakter olabilir.");

            var kisaAd = istek.KisaAd?.Trim();
            if (string.IsNullOrEmpty(kisaAd))
                throw new KapanisKontrolException("kisaAd", "Kısa ad zorunlu (matris başlığı).");
            if (kisaAd.Length > 4)
                throw new KapanisKontrolException("kisaAd", "Kısa ad en çok 4 karakter olabilir.");

            var hesapKodu = string.IsNullOrWhiteSpace(istek.HesapKodu) ? null : istek.HesapKodu.Trim();
            if (hesapKodu is { Length: > 50 })
                throw new KapanisKontrolException("hesapKodu", "Hesap kodu en çok 50 karakter olabilir.");

            GrupDogrula(istek.Grup);
            if (!KapanisAyMaskesi.Gecerli(istek.AyMaskesi))
                throw new KapanisKontrolException("ayMaskesi", "En az bir ay seçilmeli.");

            if (istek.FirmaId is int firmaId)
                await FirmaBulAsync(firmaId, ct);

            var sira = istek.Sira ?? ((await _db.KontrolKalemleri.MaxAsync(k => (int?)k.Sira, ct)) ?? 0) + 10;
            var simdi = _saat.GetUtcNow().UtcDateTime;

            var kalem = new KontrolKalemi
            {
                Ad = ad,
                HesapKodu = hesapKodu,
                KisaAd = kisaAd,
                Grup = istek.Grup,
                AyMaskesi = istek.AyMaskesi,
                FirmaId = istek.FirmaId,
                Sira = sira,
                Aktif = true,
                OlusturmaZamani = simdi
            };
            _db.KontrolKalemleri.Add(kalem);

            // Özel kalem yalnız kendi firmasına, genel kalem bütün aktif firmalara (sonra kaldırılabilir).
            var firmalar = istek.FirmaId is int f
                ? new List<int> { f }
                : await _db.Firmalar.Where(x => x.Aktif).Select(x => x.Id).ToListAsync(ct);
            foreach (var id in firmalar)
                _db.FirmaKontrolKalemleri.Add(new FirmaKontrolKalemi { FirmaId = id, KontrolKalemi = kalem, AtanmaZamani = simdi });

            await _db.SaveChangesAsync(ct);

            await _db.Entry(kalem).Reference(k => k.Firma).LoadAsync(ct);
            return KalemDtoYap(kalem, firmalar.Count);
        }

        public async Task<KalemDto> KalemAktiflikAsync(int kalemId, bool aktif, CancellationToken ct = default)
        {
            var kalem = await _db.KontrolKalemleri.Include(k => k.Firma).FirstOrDefaultAsync(k => k.Id == kalemId, ct)
                        ?? throw KapanisKontrolException.Bulunamadi("Kalem");
            if (kalem.Aktif != aktif)
            {
                kalem.Aktif = aktif;
                await _db.SaveChangesAsync(ct);
            }

            var sayi = await _db.FirmaKontrolKalemleri.CountAsync(a => a.KontrolKalemiId == kalemId && a.Firma!.Aktif, ct);
            return KalemDtoYap(kalem, sayi);
        }

        // ── Atamalar ───────────────────────────────────────────────────────────

        public async Task<AtamaMatrisiDto> AtamalarAsync(KontrolGrubu? grup, CancellationToken ct = default)
        {
            if (grup is not null) GrupDogrula(grup.Value);

            var kalemler = await _db.KontrolKalemleri.AsNoTracking()
                                    .Where(k => k.Aktif && k.FirmaId == null && (grup == null || k.Grup == grup))
                                    .ToListAsync(ct);
            var firmalar = await AktifFirmalarAsync(ct);
            var atamalar = await _db.FirmaKontrolKalemleri.AsNoTracking()
                                    .Select(a => new { a.FirmaId, a.KontrolKalemiId }).ToListAsync(ct);
            var kalemIdleri = kalemler.Select(k => k.Id).ToHashSet();

            return new AtamaMatrisiDto
            {
                Kolonlar = KapanisMatrisKurucu.Sirala(kalemler).Select(KapanisMatrisKurucu.Kolon).ToList(),
                Firmalar = firmalar.Select(f => new AtamaFirmaDto
                {
                    FirmaId = f.Id,
                    FirmaAdi = f.Ad,
                    AtananKalemIdleri = atamalar.Where(a => a.FirmaId == f.Id && kalemIdleri.Contains(a.KontrolKalemiId))
                                                .Select(a => a.KontrolKalemiId).ToList()
                }).ToList()
            };
        }

        public async Task<AtamaSonucDto> AtamaAsync(AtamaDto istek, CancellationToken ct = default)
        {
            await FirmaBulAsync(istek.FirmaId, ct);
            var kalem = await _db.KontrolKalemleri.AsNoTracking().FirstOrDefaultAsync(k => k.Id == istek.KalemId, ct)
                        ?? throw KapanisKontrolException.Bulunamadi("Kalem");
            if (kalem.FirmaId is not null && kalem.FirmaId != istek.FirmaId)
                throw new KapanisKontrolException("kalemId", "Firmaya özel kalem başka firmaya atanamaz.");

            return await AtamalariUygulaAsync(kalem.Id, new[] { istek.FirmaId }, istek.Atanmis, ct);
        }

        public async Task<AtamaSonucDto> KalemTopluAtamaAsync(int kalemId, bool atanmis, CancellationToken ct = default)
        {
            var kalem = await _db.KontrolKalemleri.AsNoTracking().FirstOrDefaultAsync(k => k.Id == kalemId, ct)
                        ?? throw KapanisKontrolException.Bulunamadi("Kalem");
            if (kalem.FirmaId is not null)
                throw new KapanisKontrolException("kalemId", "Toplu atama yalnız genel kalemler içindir.");

            var firmalar = await _db.Firmalar.Where(f => f.Aktif).Select(f => f.Id).ToListAsync(ct);
            return await AtamalariUygulaAsync(kalemId, firmalar, atanmis, ct);
        }

        public async Task<AtamaSonucDto> FirmayaTumGenelleriAtaAsync(int firmaId, CancellationToken ct = default)
        {
            await FirmaBulAsync(firmaId, ct);

            var genel = await _db.KontrolKalemleri.Where(k => k.Aktif && k.FirmaId == null).Select(k => k.Id).ToListAsync(ct);
            var mevcut = (await _db.FirmaKontrolKalemleri.Where(a => a.FirmaId == firmaId)
                                   .Select(a => a.KontrolKalemiId).ToListAsync(ct)).ToHashSet();
            var simdi = _saat.GetUtcNow().UtcDateTime;

            var eklenecek = genel.Where(id => !mevcut.Contains(id)).ToList();
            foreach (var id in eklenecek)
                _db.FirmaKontrolKalemleri.Add(new FirmaKontrolKalemi { FirmaId = firmaId, KontrolKalemiId = id, AtanmaZamani = simdi });
            await _db.SaveChangesAsync(ct);

            return new AtamaSonucDto { Eklenen = eklenecek.Count };
        }

        /// <summary>Atama satırını ekler ya da siler. Silme yalnız atamayı kaldırır; durum kayıtları kalır.</summary>
        private async Task<AtamaSonucDto> AtamalariUygulaAsync(int kalemId, IReadOnlyCollection<int> firmaIdleri, bool atanmis, CancellationToken ct)
        {
            var mevcut = await _db.FirmaKontrolKalemleri
                                  .Where(a => a.KontrolKalemiId == kalemId && firmaIdleri.Contains(a.FirmaId))
                                  .ToListAsync(ct);
            var sonuc = new AtamaSonucDto();

            if (atanmis)
            {
                var atananlar = mevcut.Select(a => a.FirmaId).ToHashSet();
                var simdi = _saat.GetUtcNow().UtcDateTime;
                foreach (var id in firmaIdleri.Where(id => !atananlar.Contains(id)))
                {
                    _db.FirmaKontrolKalemleri.Add(new FirmaKontrolKalemi { FirmaId = id, KontrolKalemiId = kalemId, AtanmaZamani = simdi });
                    sonuc.Eklenen++;
                }
            }
            else
            {
                _db.FirmaKontrolKalemleri.RemoveRange(mevcut);
                sonuc.Kaldirilan = mevcut.Count;
            }

            await _db.SaveChangesAsync(ct);
            return sonuc;
        }

        // ── Yardımcılar ────────────────────────────────────────────────────────

        private async Task<List<KapanisMatrisKurucu.FirmaBilgi>> AktifFirmalarAsync(CancellationToken ct)
        {
            var firmalar = await _db.Firmalar.AsNoTracking().Where(f => f.Aktif)
                                    .Select(f => new { f.Id, f.KisaAd, f.Unvan }).ToListAsync(ct);
            return firmalar.Select(f => new KapanisMatrisKurucu.FirmaBilgi(f.Id, FirmaAdi(f.KisaAd, f.Unvan)))
                           .OrderBy(f => f.Ad, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true))
                           .ToList();
        }

        private async Task<KapanisMatrisKurucu.FirmaBilgi> FirmaBulAsync(int firmaId, CancellationToken ct)
        {
            var f = await _db.Firmalar.AsNoTracking().Where(x => x.Id == firmaId)
                             .Select(x => new { x.Id, x.KisaAd, x.Unvan }).FirstOrDefaultAsync(ct)
                    ?? throw KapanisKontrolException.Bulunamadi("Firma");
            return new KapanisMatrisKurucu.FirmaBilgi(f.Id, FirmaAdi(f.KisaAd, f.Unvan));
        }

        private static string FirmaAdi(string? kisaAd, string? unvan)
            => string.IsNullOrWhiteSpace(kisaAd) ? (unvan ?? string.Empty) : kisaAd;

        private static KalemDto KalemDtoYap(KontrolKalemi k, int atananFirmaSayisi) => new()
        {
            Id = k.Id,
            Ad = k.Ad,
            HesapKodu = k.HesapKodu,
            KisaAd = k.KisaAd,
            Grup = k.Grup,
            AyMaskesi = k.AyMaskesi,
            Periyot = KapanisAyMaskesi.Aciklama(k.AyMaskesi),
            FirmaId = k.FirmaId,
            FirmaAdi = k.Firma is null ? null : FirmaAdi(k.Firma.KisaAd, k.Firma.Unvan),
            Sira = k.Sira,
            Aktif = k.Aktif,
            AtananFirmaSayisi = atananFirmaSayisi
        };

        private static void DonemDogrula(int yil, int ay)
        {
            if (yil is < 2000 or > 2100) throw new KapanisKontrolException("yil", "Geçersiz yıl.");
            if (ay is < 1 or > 12) throw new KapanisKontrolException("ay", "Ay 1–12 arasında olmalı.");
        }

        private static void GrupDogrula(KontrolGrubu grup)
        {
            if (!Enum.IsDefined(grup)) throw new KapanisKontrolException("grup", "Geçersiz grup.");
        }

        private string? KullaniciAdi()
        {
            var ad = _kullanici is { IsAuthenticated: true } ? _kullanici.UserName : null;
            return ad is { Length: > 100 } ? ad[..100] : ad;
        }
    }
}
