using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Features.BeyanCizelgesi.Dtos;
using CatalogService.Api.Infrastructure.Auth;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.BeyanCizelgesi.Services
{
    /// <summary>Kural ihlali: controller 400 (ya da <see cref="Durum"/>) + { field, message } döner.</summary>
    public sealed class BeyanCizelgesiException : Exception
    {
        public string? Field { get; }
        public int Durum { get; }

        public BeyanCizelgesiException(string? field, string message, int durum = StatusCodes.Status400BadRequest) : base(message)
        {
            Field = field;
            Durum = durum;
        }

        public static BeyanCizelgesiException Bulunamadi(string ne) => new(null, $"{ne} bulunamadı.", StatusCodes.Status404NotFound);
    }

    public interface IBeyanCizelgesiService
    {
        Task<CizelgeDto> CizelgeAsync(int yil, int ay, CancellationToken ct = default);
        Task<HucreSonucDto> DurumKaydetAsync(DurumKaydetDto istek, CancellationToken ct = default);
        Task<NotKaydetDto> NotKaydetAsync(NotKaydetDto istek, CancellationToken ct = default);
        Task<(byte[] Icerik, string DosyaAdi)> ExcelAsync(int yil, int ay, CancellationToken ct = default);
        Task<FirmaBeyanAyarlariDto> FirmaAyarlariAsync(int firmaId, CancellationToken ct = default);
        Task<FirmaBeyanAyarlariDto> FirmaAyarlariKaydetAsync(int firmaId, FirmaBeyanAyarlariKaydetDto istek, CancellationToken ct = default);
    }

    /// <summary>
    /// Beyanname → Beyan Çizelgesi. Satırlar AKTİF firmalar (Firma.Aktif); muhtasar dönemi Firma'dan,
    /// e-defter FirmaSicilBilgisi'nden okunur. Kurallar <see cref="BeyanCizelgesiKurucu"/>'da.
    /// Beyan Takip / Yapılacaklar / Kapanış Kontrolü ile veri paylaşmaz; GİB'den inen beyannameler (BeyannameBelgeleri)
    /// kayıtsız hücrenin varsayılanını Verildi yapar.
    /// Durum ve ayar kayıtları yalnız varsayılandan sapmadır: varsayılana dönen kayıt silinir.
    /// </summary>
    public class BeyanCizelgesiService : IBeyanCizelgesiService
    {
        public const int NotUzunlugu = 1000;

        private readonly CatalogContext _db;
        private readonly TimeProvider _saat;
        private readonly IHttpCurrentUser? _kullanici;

        public BeyanCizelgesiService(CatalogContext db, TimeProvider saat, IHttpCurrentUser? kullanici = null)
        {
            _db = db;
            _saat = saat;
            _kullanici = kullanici;
        }

        // ── Okuma ──────────────────────────────────────────────────────────────

        public async Task<CizelgeDto> CizelgeAsync(int yil, int ay, CancellationToken ct = default)
        {
            DonemDogrula(yil, ay);

            var firmalar = await FirmalarAsync(null, ct);
            var ayarlar = (await _db.BeyanFirmaAyarlari.AsNoTracking()
                                    .Select(a => new { a.FirmaId, a.BeyanKodu, a.Var }).ToListAsync(ct))
                          .ToDictionary(a => (a.FirmaId, a.BeyanKodu), a => a.Var);
            var kayitlar = await _db.BeyanDurumlari.AsNoTracking()
                                    .Where(x => x.Yil == yil && x.Ay == ay).ToListAsync(ct);
            var notlar = await _db.BeyanFirmaNotlari.AsNoTracking()
                                  .Where(x => x.Yil == yil && x.Ay == ay)
                                  .ToDictionaryAsync(x => x.FirmaId, x => x.Metin, ct);

            return BeyanCizelgesiKurucu.Kur(yil, ay, firmalar, ayarlar, kayitlar, notlar, await GibAsync(null, yil, ay, ct));
        }

        /// <summary>
        /// GİB'den inen beyannameler (son yükleme zamanıyla). Çizelgeye yazılmaz, okunurken varsayılan durumu belirler;
        /// elle işaretlenmiş hücre kayıt olduğu için etkilenmez.
        /// </summary>
        private async Task<Dictionary<(int, string), DateTime>> GibAsync(int? firmaId, int yil, int ay, CancellationToken ct)
        {
            var donem = $"{yil:D4}-{ay:D2}";
            return (await _db.IndirilenBelgeler.AsNoTracking()
                    .Where(b => b.Donem == donem && (firmaId == null || b.FirmaId == firmaId))
                    .Select(b => new { b.FirmaId, b.Tur, b.YuklemeZamani }).ToListAsync(ct))
                .Select(b => (b.FirmaId, Kod: BeyanCizelgesiKurucu.GibKolonu(b.Tur), b.YuklemeZamani))
                .Where(b => b.Kod is not null)
                .GroupBy(b => (b.FirmaId, b.Kod!))
                .ToDictionary(g => g.Key, g => g.Max(b => b.YuklemeZamani));
        }

        /// <summary>Seçili ayın .xlsx dökümü; sayılar ekranla aynı kurucudan (<see cref="BeyanCizelgesiExcel"/>).</summary>
        public async Task<(byte[] Icerik, string DosyaAdi)> ExcelAsync(int yil, int ay, CancellationToken ct = default)
        {
            var cizelge = await CizelgeAsync(yil, ay, ct);
            return (BeyanCizelgesiExcel.Uret(cizelge), BeyanCizelgesiExcel.DosyaAdi(yil, ay));
        }

        // ── Durum ──────────────────────────────────────────────────────────────

        public async Task<HucreSonucDto> DurumKaydetAsync(DurumKaydetDto istek, CancellationToken ct = default)
        {
            DonemDogrula(istek.Yil, istek.Ay);
            KodDogrula(istek.BeyanKodu);
            if (!Enum.IsDefined(istek.Durum))
                throw new BeyanCizelgesiException("durum", "Geçersiz durum.");

            var firma = await FirmaBulAsync(istek.FirmaId, ct);
            var ayar = await _db.BeyanFirmaAyarlari.AsNoTracking()
                                .Where(a => a.FirmaId == istek.FirmaId && a.BeyanKodu == istek.BeyanKodu)
                                .Select(a => (bool?)a.Var).FirstOrDefaultAsync(ct);
            var gib = await GibAsync(istek.FirmaId, istek.Yil, istek.Ay, ct);
            DateTime? gibYukleme = gib.TryGetValue((istek.FirmaId, istek.BeyanKodu), out var z) ? z : null;
            if (!BeyanCizelgesiKurucu.FirmadaVarMi(istek.BeyanKodu, firma.EDefter, ayar, gibYukleme is not null))
                throw new BeyanCizelgesiException("beyanKodu", "Bu beyanname bu firmada yok; durumu değiştirilemez.");

            var varsayilan = BeyanCizelgesiKurucu.VarsayilanDurum(istek.BeyanKodu, firma.MuhtasarDonemi, istek.Ay, gibYukleme is not null);
            try
            {
                await DurumUpsertAsync(istek, varsayilan, ct);
            }
            catch (DbUpdateException)
            {
                // Aynı hücreye eşzamanlı ikinci yazma (unique çakışma ya da araya giren silme):
                // izlenenleri at, güncel kaydı yeniden oku, bir kez daha uygula. İkinci düşüş gerçek hatadır.
                _db.ChangeTracker.Clear();
                await DurumUpsertAsync(istek, varsayilan, ct);
            }

            return new HucreSonucDto
            {
                FirmaId = istek.FirmaId, Yil = istek.Yil, Ay = istek.Ay,
                Hucre = new HucreDto
                {
                    Kod = istek.BeyanKodu, Var = true, Durum = istek.Durum, Otomatik = istek.Durum == varsayilan,
                    GibYukleme = gibYukleme, GibFarki = gibYukleme is not null && istek.Durum != BeyanDurumu.Verildi
                }
            };
        }

        /// <summary>Varsayılana eşit durum = kayıt yok (varsa silinir); değilse eklenir/güncellenir.</summary>
        private async Task DurumUpsertAsync(DurumKaydetDto istek, BeyanDurumu varsayilan, CancellationToken ct)
        {
            var kayit = await _db.BeyanDurumlari.FirstOrDefaultAsync(x =>
                x.FirmaId == istek.FirmaId && x.Yil == istek.Yil && x.Ay == istek.Ay && x.BeyanKodu == istek.BeyanKodu, ct);

            if (istek.Durum == varsayilan)
            {
                if (kayit is null) return;
                _db.BeyanDurumlari.Remove(kayit);
                await _db.SaveChangesAsync(ct);
                return;
            }

            if (kayit is null)
            {
                kayit = new BeyanDurumKaydi { FirmaId = istek.FirmaId, Yil = istek.Yil, Ay = istek.Ay, BeyanKodu = istek.BeyanKodu };
                _db.BeyanDurumlari.Add(kayit);
            }

            kayit.Durum = istek.Durum;
            kayit.GuncelleyenKullanici = KullaniciAdi();
            kayit.UpdatedAt = _saat.GetUtcNow().UtcDateTime;
            await _db.SaveChangesAsync(ct);
        }

        // ── Not ────────────────────────────────────────────────────────────────

        public async Task<NotKaydetDto> NotKaydetAsync(NotKaydetDto istek, CancellationToken ct = default)
        {
            DonemDogrula(istek.Yil, istek.Ay);
            var metin = string.IsNullOrWhiteSpace(istek.Metin) ? null : istek.Metin.Trim();
            if (metin is { Length: > NotUzunlugu })
                throw new BeyanCizelgesiException("metin", $"Not en çok {NotUzunlugu} karakter olabilir.");
            await FirmaBulAsync(istek.FirmaId, ct);

            try
            {
                await NotUpsertAsync(istek, metin, ct);
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                await NotUpsertAsync(istek, metin, ct);
            }

            return new NotKaydetDto { FirmaId = istek.FirmaId, Yil = istek.Yil, Ay = istek.Ay, Metin = metin };
        }

        private async Task NotUpsertAsync(NotKaydetDto istek, string? metin, CancellationToken ct)
        {
            var kayit = await _db.BeyanFirmaNotlari.FirstOrDefaultAsync(x =>
                x.FirmaId == istek.FirmaId && x.Yil == istek.Yil && x.Ay == istek.Ay, ct);

            if (metin is null)
            {
                if (kayit is null) return;
                _db.BeyanFirmaNotlari.Remove(kayit);
                await _db.SaveChangesAsync(ct);
                return;
            }

            if (kayit is null)
            {
                kayit = new BeyanFirmaNotu { FirmaId = istek.FirmaId, Yil = istek.Yil, Ay = istek.Ay };
                _db.BeyanFirmaNotlari.Add(kayit);
            }

            kayit.Metin = metin;
            kayit.GuncelleyenKullanici = KullaniciAdi();
            kayit.UpdatedAt = _saat.GetUtcNow().UtcDateTime;
            await _db.SaveChangesAsync(ct);
        }

        // ── Firma kartı (Firma detay → "Verdiği beyannameler") ─────────────────

        public async Task<FirmaBeyanAyarlariDto> FirmaAyarlariAsync(int firmaId, CancellationToken ct = default)
        {
            var firma = await FirmaBulAsync(firmaId, ct);
            var ayarlar = await _db.BeyanFirmaAyarlari.AsNoTracking().Where(a => a.FirmaId == firmaId)
                                   .ToDictionaryAsync(a => a.BeyanKodu, a => a.Var, ct);

            return new FirmaBeyanAyarlariDto
            {
                FirmaId = firmaId,
                MuhtasarDonemi = firma.MuhtasarDonemi,
                SicilEDefter = firma.EDefter,
                Beyannameler = BeyanKolonlari.Hepsi.Select(k =>
                {
                    var varsayilan = BeyanCizelgesiKurucu.VarsayilanVar(k.Kod, firma.EDefter);
                    var elle = ayarlar.TryGetValue(k.Kod, out var a);
                    return new FirmaBeyanAyariDto
                    {
                        Kod = k.Kod, Ad = k.Ad, VarsayilanVar = varsayilan, Elle = elle, Var = elle ? a : varsayilan
                    };
                }).ToList()
            };
        }

        /// <summary>
        /// Kartın KAYDET'i: muhtasar dönemi (Firma kaydına) + beyanname ayarları tek SaveChanges'ta.
        /// Ayarlar çizelgedeki kuralla yazılır: varsayılana eşit değer = kayıt yok. Geçmiş durum kayıtlarına dokunmaz.
        /// </summary>
        public async Task<FirmaBeyanAyarlariDto> FirmaAyarlariKaydetAsync(int firmaId, FirmaBeyanAyarlariKaydetDto istek, CancellationToken ct = default)
        {
            if (!Enum.IsDefined(istek.MuhtasarDonemi))
                throw new BeyanCizelgesiException("muhtasarDonemi", "Geçersiz muhtasar dönemi.");
            foreach (var b in istek.Beyannameler) KodDogrula(b.BeyanKodu);
            if (istek.Beyannameler.GroupBy(b => b.BeyanKodu).Any(g => g.Count() > 1))
                throw new BeyanCizelgesiException("beyannameler", "Aynı beyanname birden fazla gönderildi.");

            var firmaKaydi = await _db.Firmalar.FirstOrDefaultAsync(f => f.Id == firmaId, ct)
                             ?? throw BeyanCizelgesiException.Bulunamadi("Firma");
            var eDefter = await _db.FirmaSicilBilgileri.AsNoTracking().Where(s => s.FirmaId == firmaId)
                                   .Select(s => s.EDefter).FirstOrDefaultAsync(ct);

            if (firmaKaydi.MuhtasarDonemi != istek.MuhtasarDonemi)
            {
                firmaKaydi.MuhtasarDonemi = istek.MuhtasarDonemi;
                firmaKaydi.UpdatedAt = DateTime.UtcNow;
            }

            var mevcut = await _db.BeyanFirmaAyarlari.Where(a => a.FirmaId == firmaId).ToListAsync(ct);
            var simdi = _saat.GetUtcNow().UtcDateTime;
            foreach (var b in istek.Beyannameler)
            {
                var kayit = mevcut.FirstOrDefault(a => a.BeyanKodu == b.BeyanKodu);
                if (b.Var == BeyanCizelgesiKurucu.VarsayilanVar(b.BeyanKodu, eDefter))
                {
                    if (kayit is not null) _db.BeyanFirmaAyarlari.Remove(kayit);
                    continue;
                }

                if (kayit is null)
                {
                    kayit = new BeyanFirmaAyari { FirmaId = firmaId, BeyanKodu = b.BeyanKodu };
                    _db.BeyanFirmaAyarlari.Add(kayit);
                }
                if (kayit.Var == b.Var && kayit.Id != 0) continue;   // değişmedi
                kayit.Var = b.Var;
                kayit.GuncelleyenKullanici = KullaniciAdi();
                kayit.UpdatedAt = simdi;
            }

            await _db.SaveChangesAsync(ct);
            return await FirmaAyarlariAsync(firmaId, ct);
        }

        // ── Yardımcılar ────────────────────────────────────────────────────────

        /// <summary>Aktif firmalar (<paramref name="firmaId"/> verilirse yalnız o, aktif olmasa da) + sicildeki e-defter.</summary>
        private async Task<List<BeyanCizelgesiKurucu.FirmaBilgi>> FirmalarAsync(int? firmaId, CancellationToken ct)
        {
            var sorgu = _db.Firmalar.AsNoTracking();
            sorgu = firmaId is int id ? sorgu.Where(f => f.Id == id) : sorgu.Where(f => f.Aktif);
            var firmalar = await sorgu.Select(f => new { f.Id, f.Unvan, f.KisaAd, f.MuhtasarDonemi }).ToListAsync(ct);

            var idler = firmalar.Select(f => f.Id).ToList();
            var eDefter = await _db.FirmaSicilBilgileri.AsNoTracking()
                                   .Where(s => idler.Contains(s.FirmaId))
                                   .Select(s => new { s.FirmaId, s.EDefter }).ToListAsync(ct);
            var eDefterSozluk = eDefter.GroupBy(s => s.FirmaId).ToDictionary(g => g.Key, g => g.First().EDefter);

            return firmalar.Select(f => new BeyanCizelgesiKurucu.FirmaBilgi(
                    f.Id,
                    string.IsNullOrWhiteSpace(f.Unvan) ? f.KisaAd : f.Unvan,
                    f.MuhtasarDonemi,
                    eDefterSozluk.TryGetValue(f.Id, out var e) ? e : null))
                .ToList();
        }

        private async Task<BeyanCizelgesiKurucu.FirmaBilgi> FirmaBulAsync(int firmaId, CancellationToken ct)
            => (await FirmalarAsync(firmaId, ct)).FirstOrDefault() ?? throw BeyanCizelgesiException.Bulunamadi("Firma");

        private static void DonemDogrula(int yil, int ay)
        {
            if (yil is < 2000 or > 2100) throw new BeyanCizelgesiException("yil", "Geçersiz yıl.");
            if (ay is < 1 or > 12) throw new BeyanCizelgesiException("ay", "Ay 1–12 arasında olmalı.");
        }

        private static void KodDogrula(string? kod)
        {
            if (!BeyanKolonlari.GecerliMi(kod)) throw new BeyanCizelgesiException("beyanKodu", "Geçersiz beyanname kodu.");
        }

        private string? KullaniciAdi()
        {
            var ad = _kullanici is { IsAuthenticated: true } ? _kullanici.UserName : null;
            return ad is { Length: > 100 } ? ad[..100] : ad;
        }
    }
}
