using CatalogService.Api.Features.FirmaKlasorleri.Domain;
using CatalogService.Api.Features.FirmaKlasorleri.Dtos;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Features.Yapilacaklar.Domain;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CatalogService.Api.Features.FirmaKlasorleri.Services
{
    public interface IFirmaKlasorleriService
    {
        KlasorAyarlariDto Ayarlar();

        /// <summary>Bütün aktif firmaların seçili dönemdeki SON taraması. <paramref name="yil"/> boşsa varsayılan yıl.</summary>
        Task<FirmaKlasorOzetiDto> OzetAsync(int? yil, KlasorTuru tur, int? donem, CancellationToken ct = default);

        /// <summary>Tarama sonucunu yeni kayıt olarak ekler; önceki taramalar durur.</summary>
        Task<FirmaKlasorSatiriDto> TaramaKaydetAsync(KlasorTaramaKaydetDto dto, CancellationToken ct = default);

        Task<string?> KlasorAdiGuncelleAsync(int firmaId, string? klasorAdi, CancellationToken ct = default);
    }

    /// <summary>Kural ihlali → 400 <c>{ field, message }</c>.</summary>
    public sealed class FirmaKlasorleriKuralException : Exception
    {
        public FirmaKlasorleriKuralException(string field, string message) : base(message) => Field = field;
        public string Field { get; }
    }

    /// <summary>
    /// Firma Panosu → Dönem Klasörleri. Sunucu dosya sistemine DOKUNMAZ: klasörleri kullanıcının tarayıcısı tarar ve
    /// oluşturur, buraya yalnız sonuç gelir. Yalnız AKTİF firmalar; klasör adı girilmemiş firma taranamaz.
    /// </summary>
    public class FirmaKlasorleriService : IFirmaKlasorleriService
    {
        private readonly CatalogContext _db;
        private readonly FirmaKlasorleriAyarlari _ayar;
        private readonly TimeProvider _saat;

        public FirmaKlasorleriService(CatalogContext db, IOptionsSnapshot<FirmaKlasorleriAyarlari> ayar, TimeProvider saat)
        {
            _db = db;
            _ayar = ayar.Value;
            _saat = saat;
        }

        private DateTime Bugun => _saat.GetLocalNow().Date;

        public KlasorAyarlariDto Ayarlar()
        {
            AyarDenetle();
            return new KlasorAyarlariDto
            {
                KokYolu = _ayar.KokYolu,
                AltKlasorler = _ayar.AltKlasorler,
                SayilmayanDosyalar = _ayar.SayilmayanDosyalar,
                SayilmayanOnEkler = _ayar.SayilmayanOnEkler,
                VarsayilanYil = KlasorDonemKurallari.VarsayilanYil(Bugun)
            };
        }

        public async Task<FirmaKlasorOzetiDto> OzetAsync(int? yil, KlasorTuru tur, int? donem, CancellationToken ct = default)
        {
            AyarDenetle();
            var y = yil ?? KlasorDonemKurallari.VarsayilanYil(Bugun);
            DonemDenetle(y, tur, donem);

            var firmalar = await _db.Firmalar.AsNoTracking().Where(f => f.Aktif).OrderBy(f => f.KisaAd).ToListAsync(ct);

            // Her firmanın son taraması; klasör adı o günden beri değiştiyse eski klasörün sonucu sayılmaz.
            // Kayıtlar yalnız eklendiği için en büyük Id = en yeni tarama.
            var sonIdler = await (
                from t in _db.FirmaKlasorTaramalari
                join f in _db.Firmalar on t.FirmaId equals f.Id
                where f.Aktif && t.KlasorAdi == f.KlasorAdi && t.Yil == y && t.Tur == tur && t.Donem == donem
                group t.Id by t.FirmaId into g
                select g.Max()).ToListAsync(ct);

            var taramalar = await _db.FirmaKlasorTaramalari.AsNoTracking()
                .Include(t => t.KlasorDurumlari)
                .Where(t => sonIdler.Contains(t.Id))
                .ToDictionaryAsync(t => t.FirmaId, ct);

            return new FirmaKlasorOzetiDto
            {
                Yil = y,
                Tur = tur,
                Donem = donem,
                Donemler = await DonemlerAsync(y, ct),
                SonTaramaZamani = taramalar.Count == 0 ? null : Utc(taramalar.Values.Max(t => t.TaramaZamani)),
                Firmalar = firmalar.Select(f => Satir(f, taramalar.GetValueOrDefault(f.Id), y, tur, donem)).ToList()
            };
        }

        public async Task<FirmaKlasorSatiriDto> TaramaKaydetAsync(KlasorTaramaKaydetDto dto, CancellationToken ct = default)
        {
            AyarDenetle();
            DonemDenetle(dto.Yil, dto.Tur, dto.Donem);

            var firma = await AktifFirmaAsync(dto.FirmaId, ct);
            if (string.IsNullOrWhiteSpace(firma.KlasorAdi))
                throw new FirmaKlasorleriKuralException("klasorAdi", "Firmanın klasör adı tanımsız; önce klasör adını kaydedin.");

            var gelen = dto.Klasorler ?? new();
            if (gelen.Count != _ayar.AltKlasorler.Count || !gelen.Select(k => k.Ad).ToHashSet().SetEquals(_ayar.AltKlasorler))
                throw new FirmaKlasorleriKuralException("klasorler", "Klasör listesi ayarla uyuşmuyor; sayfayı yenileyip tekrar tarayın.");
            if (gelen.Any(k => k.DosyaSayisi < 0 || (!k.Var && k.DosyaSayisi > 0)))
                throw new FirmaKlasorleriKuralException("klasorler", "Dosya sayısı geçersiz.");

            var adla = gelen.ToDictionary(k => k.Ad);
            var tarama = new FirmaKlasorTarama
            {
                FirmaId = firma.Id,
                Yil = dto.Yil,
                Tur = dto.Tur,
                Donem = dto.Donem,
                KlasorAdi = firma.KlasorAdi,
                TaramaZamani = _saat.GetUtcNow().UtcDateTime,
                KlasorDurumlari = _ayar.AltKlasorler.Select((ad, i) => new FirmaKlasorDurumu
                {
                    Sira = i + 1,
                    Ad = ad,
                    Var = adla[ad].Var,
                    DosyaSayisi = adla[ad].DosyaSayisi,
                    EnYeniDosyaTarihi = adla[ad].DosyaSayisi > 0 ? adla[ad].EnYeniDosyaTarihi?.UtcDateTime : null
                }).ToList()
            };

            _db.FirmaKlasorTaramalari.Add(tarama);
            await _db.SaveChangesAsync(ct);
            return Satir(firma, tarama, dto.Yil, dto.Tur, dto.Donem);
        }

        public async Task<string?> KlasorAdiGuncelleAsync(int firmaId, string? klasorAdi, CancellationToken ct = default)
        {
            var firma = await AktifFirmaAsync(firmaId, ct);
            var ad = string.IsNullOrWhiteSpace(klasorAdi) ? null : klasorAdi.Trim();

            if (ad is not null)
            {
                if (KlasorDonemKurallari.KlasorAdiSorunu(ad) is { } sorun)
                    throw new FirmaKlasorleriKuralException("klasorAdi", sorun);

                // İki firma aynı klasörü gösterirse biri diğerinin dosyalarıyla "Hazır" görünür.
                var sahibi = await _db.Firmalar.AsNoTracking()
                    .Where(f => f.Aktif && f.Id != firmaId && f.KlasorAdi == ad)
                    .Select(f => f.KisaAd)
                    .FirstOrDefaultAsync(ct);
                if (sahibi is not null)
                    throw new FirmaKlasorleriKuralException("klasorAdi", $"\"{ad}\" klasörü zaten {sahibi} firmasında tanımlı.");
            }

            if (firma.KlasorAdi != ad)
            {
                firma.KlasorAdi = ad;
                firma.UpdatedAt = _saat.GetUtcNow().UtcDateTime;
                await _db.SaveChangesAsync(ct);
            }
            return ad;
        }

        private async Task<Firma> AktifFirmaAsync(int firmaId, CancellationToken ct)
            => await _db.Firmalar.FirstOrDefaultAsync(f => f.Id == firmaId && f.Aktif, ct)
               ?? throw new KeyNotFoundException("Aktif firma bulunamadı.");

        private async Task<List<KlasorDonemiDto>> DonemlerAsync(int yil, CancellationToken ct)
        {
            // Aktif'e BAKILMAZ: seed, son günü geçmiş satırları pasif yazar ama tarih yine doğrudur.
            var satirlar = await _db.VergiTakvimi.AsNoTracking()
                .Where(t => t.Yil == yil &&
                            ((t.MukellefiyetKodu == KlasorDonemKurallari.GeciciVergiKodu && t.Tekrar == IsTekrari.UcAylik) ||
                             (t.MukellefiyetKodu == MukellefiyetSiniflandirici.KurumlarVergisiKodu && t.Tekrar == IsTekrari.Yillik)))
                .Select(t => new { t.MukellefiyetKodu, t.DonemNo, t.SonGun })
                .ToListAsync(ct);

            var gecici = satirlar.Where(t => t.MukellefiyetKodu == KlasorDonemKurallari.GeciciVergiKodu)
                .GroupBy(t => t.DonemNo).ToDictionary(g => g.Key, g => g.First().SonGun);
            var kurumlar = satirlar.FirstOrDefault(t => t.MukellefiyetKodu == MukellefiyetSiniflandirici.KurumlarVergisiKodu)?.SonGun;

            return KlasorDonemKurallari.Donemler(gecici, kurumlar, Bugun);
        }

        private FirmaKlasorSatiriDto Satir(Firma f, FirmaKlasorTarama? t, int yil, KlasorTuru tur, int? donem)
        {
            var satir = new FirmaKlasorSatiriDto { FirmaId = f.Id, KisaAd = f.KisaAd, Unvan = f.Unvan };
            if (string.IsNullOrWhiteSpace(f.KlasorAdi))
            {
                satir.OnerilenKlasorAdi = f.KisaAd;
                satir.Durum = FirmaKlasorDurum.KlasorAdiTanimsiz;
                return satir;
            }

            satir.KlasorAdi = f.KlasorAdi;
            satir.GoreliYol = KlasorDonemKurallari.GoreliYol(_ayar, f.KlasorAdi, yil, tur, donem);
            satir.TamYol = $"{_ayar.KokYolu.TrimEnd('\\')}\\{satir.GoreliYol}";
            satir.SonTarama = t is null ? null : Tarama(t);
            satir.Durum = satir.SonTarama switch
            {
                null => FirmaKlasorDurum.Taranmadi,
                { Eksik: 0 } => FirmaKlasorDurum.Hazir,
                _ => FirmaKlasorDurum.EksikVar
            };
            return satir;
        }

        private static KlasorTaramaDto Tarama(FirmaKlasorTarama t)
        {
            var dolu = t.KlasorDurumlari.Count(k => k.DosyaSayisi > 0);
            return new KlasorTaramaDto
            {
                Id = t.Id,
                TaramaZamani = Utc(t.TaramaZamani),
                Dolu = dolu,
                Toplam = t.KlasorDurumlari.Count,
                Eksik = t.KlasorDurumlari.Count - dolu,
                Klasorler = t.KlasorDurumlari.OrderBy(k => k.Sira).Select(k => new KlasorDurumuDto
                {
                    Ad = k.Ad,
                    Var = k.Var,
                    DosyaSayisi = k.DosyaSayisi,
                    EnYeniDosyaTarihi = k.EnYeniDosyaTarihi is { } z ? new DateTimeOffset(Utc(z)) : null
                }).ToList()
            };
        }

        /// <summary>SQL Server'dan Kind'sız döner; işaretlenmezse istemci yerel saat sanar.</summary>
        private static DateTime Utc(DateTime t) => DateTime.SpecifyKind(t, DateTimeKind.Utc);

        private static void DonemDenetle(int yil, KlasorTuru tur, int? donem)
        {
            if (yil is < 2000 or > 2100)
                throw new FirmaKlasorleriKuralException("yil", "Yıl geçersiz.");
            if (!KlasorDonemKurallari.DonemGecerli(tur, donem))
                throw new FirmaKlasorleriKuralException("donem", "Dönem geçersiz: Geçici'de 1–4 seçilmeli, Kurumlar'da boş olmalı.");
        }

        private void AyarDenetle()
        {
            if (_ayar.AltKlasorler.Count == 0 || string.IsNullOrWhiteSpace(_ayar.GeciciYolu) || string.IsNullOrWhiteSpace(_ayar.KurumlarYolu))
                throw new FirmaKlasorleriKuralException("ayar", "Sunucu ayarında FirmaKlasorleri bölümü eksik.");
        }
    }
}
