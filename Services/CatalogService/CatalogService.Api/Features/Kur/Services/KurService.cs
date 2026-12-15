using CatalogService.Api.Features.Kur.Domain;
using CatalogService.Api.Features.Kur.Dtos;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.Kur.Services
{
    public enum BugununBulteniSonucu
    {
        /// <summary>Bugünün bülteni DB'de (zaten vardı ya da şimdi kaydedildi).</summary>
        Var,

        /// <summary>today.xml hâlâ önceki günün bültenini veriyor (henüz yayımlanmadı ya da tatil).</summary>
        HenuzYok
    }

    public interface IKurService
    {
        /// <summary>DB'deki en yeni bülten; hiç yoksa null.</summary>
        Task<KurBulteniDto?> SonBultenAsync(CancellationToken ct = default);

        /// <summary>
        /// İstenen günün bülteni; o gün yoksa en fazla 10 gün geriye gidilir. DB'de olmayan
        /// gün TCMB arşivinden çekilip kaydedilir. 11 günde de yoksa null.
        /// </summary>
        /// <exception cref="KurKuralException">Gelecek tarih.</exception>
        Task<BultenSonucDto?> BulteniGetirAsync(DateOnly tarih, CancellationToken ct = default);

        /// <summary>Yılın 12 ayı için ay sonu bülteni (BultenTarihi &lt; ayın son günü).</summary>
        Task<List<AySonuDto>> AySonuAsync(int yil, CancellationToken ct = default);

        /// <summary>Worker: <paramref name="baslangicYili"/>'ndan bugüne eksik ay sonu bültenlerini doldurur.</summary>
        Task EksikAySonlariniDoldurAsync(int baslangicYili, CancellationToken ct = default);

        /// <summary>Worker: bugünün bülteni yoksa today.xml'i çeker.</summary>
        Task<BugununBulteniSonucu> BugununBulteniniCekAsync(CancellationToken ct = default);
    }

    public sealed class KurService : IKurService
    {
        /// <summary>İstenen gün dahil geriye bakılan en fazla gün sayısı (bugün + 10 gün).</summary>
        public const int GeriyeEnFazlaGun = 10;

        private readonly CatalogContext _db;
        private readonly ITcmbKurClient _tcmb;
        private readonly KurBulteniYokKaydi _yok;
        private readonly TimeProvider _saat;
        private readonly ILogger<KurService>? _logger;

        public KurService(CatalogContext db, ITcmbKurClient tcmb, KurBulteniYokKaydi yok, TimeProvider saat,
                          ILogger<KurService>? logger = null)
        {
            _db = db;
            _tcmb = tcmb;
            _yok = yok;
            _saat = saat;
            _logger = logger;
        }

        public async Task<KurBulteniDto?> SonBultenAsync(CancellationToken ct = default)
        {
            var bulten = await _db.KurBultenleri.AsNoTracking()
                .Include(b => b.Satirlar)
                .OrderByDescending(b => b.BultenTarihi)
                .FirstOrDefaultAsync(ct);

            return bulten is null ? null : Dto(bulten);
        }

        public async Task<BultenSonucDto?> BulteniGetirAsync(DateOnly tarih, CancellationToken ct = default)
        {
            var bugun = KurSaati.Bugun(_saat);
            if (tarih > bugun)
                throw new KurKuralException($"{tarih:dd.MM.yyyy} gelecekte; bülten henüz yok.");

            var alt = tarih.AddDays(-GeriyeEnFazlaGun);
            var dbdekiler = await _db.KurBultenleri.AsNoTracking()
                .Where(b => b.BultenTarihi >= alt && b.BultenTarihi <= tarih)
                .Select(b => b.BultenTarihi)
                .ToListAsync(ct);
            var dbde = dbdekiler.ToHashSet();

            for (var gun = tarih; gun >= alt; gun = gun.AddDays(-1))
            {
                KurBulteni? bulten = null;

                if (dbde.Contains(gun))
                {
                    bulten = await TekBultenAsync(gun, ct);
                }
                else if (!KurTakvimi.HaftaSonuMu(gun) && !_yok.Iceriyor(gun))
                {
                    var cekilen = await _tcmb.ArsivBulteniAsync(gun, ct);
                    if (cekilen is null)
                    {
                        // Yalnızca geçmiş gün: bugünün 404'ü 15:30'dan önce olağandır, birazdan değişir.
                        if (gun < bugun) _yok.Ekle(gun);
                        continue;
                    }

                    if (cekilen.Tarih != gun)
                        throw new InvalidOperationException(
                            $"TCMB arşivi {gun:dd.MM.yyyy} için {cekilen.Tarih:dd.MM.yyyy} tarihli bülten döndürdü.");

                    bulten = await KaydetAsync(cekilen, ct);
                }

                if (bulten is not null)
                    return new BultenSonucDto
                    {
                        IstenenTarih = tarih,
                        BultenTarihi = bulten.BultenTarihi,
                        GeriyeGidildi = bulten.BultenTarihi != tarih,
                        Bulten = Dto(bulten)
                    };
            }

            return null;
        }

        public async Task<List<AySonuDto>> AySonuAsync(int yil, CancellationToken ct = default)
        {
            var bugun = KurSaati.Bugun(_saat);

            var yilBasi = new DateOnly(yil, 1, 1);
            var yilSonu = new DateOnly(yil, 12, 31);
            var dbdekiler = await _db.KurBultenleri.AsNoTracking()
                .Where(b => b.BultenTarihi >= yilBasi && b.BultenTarihi <= yilSonu)
                .Select(b => b.BultenTarihi)
                .ToListAsync(ct);
            var dbde = dbdekiler.ToHashSet();

            var sonuc = new List<AySonuDto>(12);
            for (var ay = 1; ay <= 12; ay++)
            {
                var sonGun = KurTakvimi.AySonGunu(yil, ay);
                var sonHaftaIci = KurTakvimi.AySonuOncesiSonHaftaIci(yil, ay);

                // Dolma kuralı: ay sonundan önceki son hafta içi günün bülteni DB'de varsa
                // VEYA bugün ayın son günü ya da sonrasıysa. Aksi halde "bekleniyor" (gelecek aylar dahil).
                // Ay sonu bülteni en geç bir önceki gün yayımlanmıştır; son günün kendisi sayılmaz.
                var dolar = dbde.Contains(sonHaftaIci) || bugun >= sonGun;

                var satir = new AySonuDto { Yil = yil, Ay = ay, AySonGunu = sonGun, Bekleniyor = !dolar };
                if (dolar)
                    satir.Sonuc = await BulteniGetirAsync(sonGun.AddDays(-1), ct);

                sonuc.Add(satir);
            }

            return sonuc;
        }

        public async Task EksikAySonlariniDoldurAsync(int baslangicYili, CancellationToken ct = default)
        {
            var buYil = KurSaati.Bugun(_saat).Year;
            for (var yil = baslangicYili; yil <= buYil; yil++)
            {
                var aylar = await AySonuAsync(yil, ct);
                var eksik = aylar.Count(a => !a.Bekleniyor && a.Sonuc is null);
                if (eksik > 0)
                    _logger?.LogWarning("Kur: {Yil} yılında {Eksik} ayın ay sonu bülteni bulunamadı.", yil, eksik);
            }
        }

        public async Task<BugununBulteniSonucu> BugununBulteniniCekAsync(CancellationToken ct = default)
        {
            var bugun = KurSaati.Bugun(_saat);
            if (await _db.KurBultenleri.AnyAsync(b => b.BultenTarihi == bugun, ct))
                return BugununBulteniSonucu.Var;

            var cekilen = await _tcmb.BugununBulteniAsync(ct)
                ?? throw new InvalidOperationException("TCMB today.xml 404 döndü.");

            // Önceki günün bülteni de olsa DB'de yoksa saklanır; ama bugünün bülteni sayılmaz.
            await KaydetAsync(cekilen, ct);

            return cekilen.Tarih == bugun ? BugununBulteniSonucu.Var : BugununBulteniSonucu.HenuzYok;
        }

        /// <summary>Gün zaten varsa var olanı döndürür; eşzamanlı yazımda unique index çakışması yakalanır.</summary>
        private async Task<KurBulteni> KaydetAsync(TcmbBulten cekilen, CancellationToken ct)
        {
            var mevcut = await TekBultenAsync(cekilen.Tarih, ct);
            if (mevcut is not null) return mevcut;

            var bulten = new KurBulteni
            {
                BultenTarihi = cekilen.Tarih,
                BultenNo = cekilen.BultenNo,
                CekilmeZamani = _saat.GetUtcNow().UtcDateTime,
                Satirlar = cekilen.Kurlar.Select(k => new KurSatiri
                {
                    DovizKodu = k.DovizKodu,
                    DovizCinsi = k.DovizCinsi,
                    Birim = k.Birim,
                    DovizAlis = k.DovizAlis,
                    DovizSatis = k.DovizSatis,
                    EfektifAlis = k.EfektifAlis,
                    EfektifSatis = k.EfektifSatis
                }).ToList()
            };

            _db.KurBultenleri.Add(bulten);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear();
                return await TekBultenAsync(cekilen.Tarih, ct) ?? throw new InvalidOperationException(
                    $"{cekilen.Tarih:dd.MM.yyyy} bülteni kaydedilemedi.");
            }

            if (cekilen.Atlananlar.Count > 0)
                _logger?.LogInformation("Kur: {Tarih:dd.MM.yyyy} bülteninde alış/satışı boş dövizler atlandı: {Kodlar}",
                    cekilen.Tarih, string.Join(", ", cekilen.Atlananlar));

            return bulten;
        }

        private Task<KurBulteni?> TekBultenAsync(DateOnly gun, CancellationToken ct)
            => _db.KurBultenleri.AsNoTracking()
                .Include(b => b.Satirlar)
                .FirstOrDefaultAsync(b => b.BultenTarihi == gun, ct);

        private static KurBulteniDto Dto(KurBulteni b) => new()
        {
            BultenTarihi = b.BultenTarihi,
            BultenNo = b.BultenNo,
            CekilmeZamani = KurSaati.Utc(b.CekilmeZamani),
            CekilmeZamaniIstanbul = KurSaati.IstanbulSaati(b.CekilmeZamani),
            FaturaTarihi = KurTakvimi.FaturaTarihi(b.BultenTarihi),
            Satirlar = b.Satirlar
                .OrderBy(s => s.Id)
                .Select(s => new KurSatiriDto
                {
                    DovizKodu = s.DovizKodu,
                    DovizCinsi = s.DovizCinsi,
                    Birim = s.Birim,
                    DovizAlis = s.DovizAlis,
                    DovizSatis = s.DovizSatis,
                    EfektifAlis = s.EfektifAlis,
                    EfektifSatis = s.EfektifSatis
                }).ToList()
        };
    }
}
