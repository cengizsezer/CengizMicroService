using System.Text.Json;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    public class BordroMutabakatService : IBordroMutabakatService
    {
        /// <summary>Mutabakatın okuduğu mizan dönemi: Cari (FirmaKontrolMizanSatir.Donem = 1).</summary>
        public const int CariDonem = 1;

        public const string IcmalYokHatasi = "Bu yıl için bordro icmali yüklenmemiş.";
        public const string MizanYokHatasi = "Bu yıl için Cari mizan yüklenmemiş (Firma Kontrol › Mizan).";
        public const string Ana360Uyarisi =
            "360 ana hesabı eşli: KDV ve stopajlar da bu hesapta olabilir, ücret GV/damga alt hesaplarını eşleyin.";

        private const int DosyaAdiUzunlugu = 260;

        private static readonly JsonSerializerOptions JsonAyar = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };

        private readonly CatalogContext _db;

        public BordroMutabakatService(CatalogContext db) => _db = db;

        // ---------------------------------------------------------------- varsayılan eşleme

        /// <summary>Kayıt yokken kullanılan eşleme — tek yer.</summary>
        public static BordroHesapEslemesiDto VarsayilanEsleme() => new()
        {
            GiderHesaplari = ["770"],
            GvHesaplari = ["360"],
            DvHesaplari = [],
            SgkHesaplari = ["361"],
            NetHesaplari = ["335"],
            TesvikGelirHesaplari = ["602"],
            TesvikKayitSekli = TesvikKayitSekli.GiderdenDusulur,
            VarsayilanMi = true,
            GuncellenmeTarihi = null,
        };

        // ---------------------------------------------------------------- icmal

        public async Task<BordroIcmalYuklemeSonucuDto> IcmalYukleAsync(
            int firmaId, int yil, Stream dosya, string dosyaAdi, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(dosya);
            await FirmaVarMiAsync(firmaId, ct);

            var parse = BordroIcmalExcelParser.Parse(dosya);
            if (!parse.Gecerli)
            {
                return new BordroIcmalYuklemeSonucuDto
                {
                    Basarili = false,
                    Hatalar = parse.Hatalar.ToList(),
                    Uyarilar = parse.Uyarilar.ToList(),
                };
            }

            // Idempotent: firma-yılın mevcut ayları silinir, dosyadakiler yazılır — tek
            // SaveChanges = tek transaction (FirmaKontrolMizanService.KaydetAsync deseni).
            var mevcut = await _db.BordroIcmalAylari
                .Where(a => a.FirmaId == firmaId && a.Yil == yil)
                .ToListAsync(ct);
            if (mevcut.Count > 0)
                _db.BordroIcmalAylari.RemoveRange(mevcut);

            var ad = DosyaAdiTemizle(dosyaAdi);
            var simdi = DateTime.UtcNow;
            foreach (var a in parse.Aylar)
            {
                _db.BordroIcmalAylari.Add(new BordroIcmalAy
                {
                    FirmaId = firmaId,
                    Yil = yil,
                    Ay = a.Ay,
                    PersonelSayisi = a.PersonelSayisi,
                    Brut = a.Brut,
                    SgkIsci = a.SgkIsci,
                    IssizlikIsci = a.IssizlikIsci,
                    SgkIsveren = a.SgkIsveren,
                    IssizlikIsveren = a.IssizlikIsveren,
                    TesvikIndirimi = a.TesvikIndirimi,
                    OdenecekGv = a.OdenecekGv,
                    OdenecekDv = a.OdenecekDv,
                    Net = a.Net,
                    DosyaAdi = ad,
                    YuklenmeTarihi = simdi,
                });
            }

            await _db.SaveChangesAsync(ct);

            return new BordroIcmalYuklemeSonucuDto
            {
                Basarili = true,
                Uyarilar = parse.Uyarilar.ToList(),
                Icmal = await IcmalGetirAsync(firmaId, yil, ct),
            };
        }

        public async Task<BordroIcmalDto> IcmalGetirAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var aylar = await IcmalAylariAsync(firmaId, yil, ct);
            return new BordroIcmalDto
            {
                Yil = yil,
                DosyaAdi = aylar.FirstOrDefault()?.DosyaAdi,
                YuklenmeTarihi = aylar.Count == 0 ? null : aylar.Max(a => a.YuklenmeTarihi),
                Aylar = aylar.Select(AyDto).ToList(),
            };
        }

        public async Task IcmalSilAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var mevcut = await _db.BordroIcmalAylari
                .Where(a => a.FirmaId == firmaId && a.Yil == yil)
                .ToListAsync(ct);
            if (mevcut.Count == 0) return;

            _db.BordroIcmalAylari.RemoveRange(mevcut);
            await _db.SaveChangesAsync(ct);
        }

        // ---------------------------------------------------------------- eşleme

        public async Task<BordroHesapEslemesiDto> EslemeGetirAsync(int firmaId, CancellationToken ct = default)
        {
            var kayit = await _db.BordroHesapEslemeleri.AsNoTracking()
                .FirstOrDefaultAsync(e => e.FirmaId == firmaId, ct);
            return kayit is null ? VarsayilanEsleme() : KayittanDto(kayit);
        }

        public async Task<BordroHesapEslemesiDto> EslemeKaydetAsync(
            int firmaId, BordroHesapEslemesiDto dto, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            if (!Enum.IsDefined(dto.TesvikKayitSekli))
                throw new ArgumentException($"Geçersiz teşvik kayıt şekli: {(int)dto.TesvikKayitSekli}.", nameof(dto));

            await FirmaVarMiAsync(firmaId, ct);

            var esleme = new BordroHesapEslemesi
            {
                GiderHesaplari = Temizle(dto.GiderHesaplari),
                GvHesaplari = Temizle(dto.GvHesaplari),
                DvHesaplari = Temizle(dto.DvHesaplari),
                SgkHesaplari = Temizle(dto.SgkHesaplari),
                NetHesaplari = Temizle(dto.NetHesaplari),
                TesvikGelirHesaplari = Temizle(dto.TesvikGelirHesaplari),
            };

            var kayit = await _db.BordroHesapEslemeleri.FirstOrDefaultAsync(e => e.FirmaId == firmaId, ct);
            if (kayit is null)
            {
                kayit = new BordroHesapEslemesiKaydi { FirmaId = firmaId };
                _db.BordroHesapEslemeleri.Add(kayit);
            }

            kayit.EslemeJson = JsonSerializer.Serialize(esleme, JsonAyar);
            kayit.TesvikKayitSekli = dto.TesvikKayitSekli;
            kayit.GuncellenmeTarihi = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            return KayittanDto(kayit);
        }

        // ---------------------------------------------------------------- mutabakat

        public async Task<BordroMutabakatDto> MutabakatHesaplaAsync(
            int firmaId, int yil, int? karsilastirmaAyi, bool maasAyIcindeOdendi, CancellationToken ct = default)
        {
            await FirmaVarMiAsync(firmaId, ct);

            var icmal = await IcmalAylariAsync(firmaId, yil, ct);
            var esleme = await EslemeGetirAsync(firmaId, ct);

            var satirlar = await _db.FirmaKontrolMizanSatirlari.AsNoTracking()
                .Where(m => m.FirmaId == firmaId && m.Yil == yil && m.Donem == CariDonem)
                .ToListAsync(ct);
            var agac = await _db.FirmaKontrolMizanAgaclari.AsNoTracking()
                .FirstOrDefaultAsync(a => a.FirmaId == firmaId && a.Yil == yil && a.Donem == CariDonem, ct);

            var sonuc = new BordroMutabakatDto
            {
                Yil = yil,
                MaasAyIcindeOdendi = maasAyIcindeOdendi,
                TesvikKayitSekli = esleme.TesvikKayitSekli,
                MizanYuklenmeTarihi = satirlar.Count == 0 ? null : satirlar.Max(s => s.UploadedAt),
                IcmalYuklenmeTarihi = icmal.Count == 0 ? null : icmal.Max(a => a.YuklenmeTarihi),
                IcmalDosyaAdi = icmal.FirstOrDefault()?.DosyaAdi,
                YukluAylar = icmal.Select(a => a.Ay).OrderBy(a => a).ToList(),
            };

            if (icmal.Count == 0) sonuc.Hatalar.Add(IcmalYokHatasi);
            if (satirlar.Count == 0) sonuc.Hatalar.Add(MizanYokHatasi);
            if (sonuc.Hatalar.Count > 0) return sonuc;

            var aylar = icmal.Select(a => new BordroIcmalAySatiri(
                a.Ay, a.PersonelSayisi, a.Brut, a.SgkIsci, a.IssizlikIsci, a.SgkIsveren, a.IssizlikIsveren,
                a.TesvikIndirimi, a.OdenecekGv, a.OdenecekDv, a.Net)).ToList();
            var ay = karsilastirmaAyi ?? BordroMutabakatHesaplayici.VarsayilanKarsilastirmaAyi(aylar)!.Value;
            sonuc.KarsilastirmaAyi = ay;

            Func<string, decimal?> okuyucu;
            try
            {
                okuyucu = MizanBakiyeOkuyucu.Olustur(satirlar, AgacDugumleri(agac));
            }
            catch (InvalidOperationException ex)
            {
                // Okuyucunun "aynı kod iki kez" istisnası: 500 değil, okunur hata.
                sonuc.Hatalar.Add($"Cari mizan okunamadı: {ex.Message}");
                return sonuc;
            }

            if (esleme.VarsayilanMi && esleme.GvHesaplari.Select(MizanBakiyeOkuyucu.Normalize).SequenceEqual(["360"]))
                sonuc.Uyarilar.Add(Ana360Uyarisi);

            var hesap = BordroMutabakatHesaplayici.Hesapla(
                aylar,
                new BordroHesapEslemesi
                {
                    GiderHesaplari = esleme.GiderHesaplari,
                    GvHesaplari = esleme.GvHesaplari,
                    DvHesaplari = esleme.DvHesaplari,
                    SgkHesaplari = esleme.SgkHesaplari,
                    NetHesaplari = esleme.NetHesaplari,
                    TesvikGelirHesaplari = esleme.TesvikGelirHesaplari,
                },
                ay, esleme.TesvikKayitSekli, maasAyIcindeOdendi, okuyucu);

            sonuc.Hatalar.AddRange(hesap.Hatalar);
            sonuc.Uyarilar.AddRange(hesap.Uyarilar);
            sonuc.Gecerli = sonuc.Hatalar.Count == 0;
            sonuc.Satirlar = hesap.Satirlar.Select(s => new MutabakatSatiriDto
            {
                HesapGrubu = s.HesapGrubu,
                HesapGrubuAdi = s.HesapGrubu.ToString(),
                Aciklama = s.Aciklama,
                Beklenen = s.Beklenen,
                MizanBakiyesi = s.MizanBakiyesi,
                Fark = s.Fark,
                Tutuyor = s.Tutuyor,
            }).ToList();

            return sonuc;
        }

        // ---------------------------------------------------------------- yardımcılar

        private Task<List<BordroIcmalAy>> IcmalAylariAsync(int firmaId, int yil, CancellationToken ct) =>
            _db.BordroIcmalAylari.AsNoTracking()
                .Where(a => a.FirmaId == firmaId && a.Yil == yil)
                .OrderBy(a => a.Ay)
                .ToListAsync(ct);

        private static List<MizanHamDugumDto> AgacDugumleri(Features.FirmaKontrol.Domain.FirmaKontrolMizanAgac? agac)
        {
            if (agac is null) return [];
            try
            {
                return JsonSerializer.Deserialize<List<MizanHamDugumDto>>(agac.DugumlerJson, JsonAyar) ?? [];
            }
            catch (JsonException)
            {
                // FirmaKontrolMizanService.GetAgaclarAsync gibi: bozuk ağaç yokmuş sayılır;
                // alt kırılımlar "mizanda yok" olarak görünür.
                return [];
            }
        }

        private static BordroHesapEslemesiDto KayittanDto(BordroHesapEslemesiKaydi kayit)
        {
            BordroHesapEslemesi? e;
            try { e = JsonSerializer.Deserialize<BordroHesapEslemesi>(kayit.EslemeJson, JsonAyar); }
            catch (JsonException) { e = null; }

            if (e is null) return VarsayilanEsleme();

            return new BordroHesapEslemesiDto
            {
                GiderHesaplari = e.GiderHesaplari.ToList(),
                GvHesaplari = e.GvHesaplari.ToList(),
                DvHesaplari = e.DvHesaplari.ToList(),
                SgkHesaplari = e.SgkHesaplari.ToList(),
                NetHesaplari = e.NetHesaplari.ToList(),
                TesvikGelirHesaplari = e.TesvikGelirHesaplari.ToList(),
                TesvikKayitSekli = kayit.TesvikKayitSekli,
                VarsayilanMi = false,
                GuncellenmeTarihi = kayit.GuncellenmeTarihi,
            };
        }

        /// <summary>Normalize eder ("360.01" → "360 01"), boşları atar, ilk görüleni tutarak yinelenenleri atar.</summary>
        private static List<string> Temizle(IEnumerable<string?>? kodlar) =>
            (kodlar ?? [])
                .Select(MizanBakiyeOkuyucu.Normalize)
                .Where(k => k.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .ToList();

        private static string DosyaAdiTemizle(string? dosyaAdi)
        {
            var ad = Path.GetFileName(dosyaAdi ?? string.Empty).Trim();
            if (ad.Length == 0) ad = "icmal.xlsx";
            return ad.Length <= DosyaAdiUzunlugu ? ad : ad[..DosyaAdiUzunlugu];
        }

        private static BordroIcmalAyDto AyDto(BordroIcmalAy a) => new()
        {
            Ay = a.Ay,
            PersonelSayisi = a.PersonelSayisi,
            Brut = a.Brut,
            SgkIsci = a.SgkIsci,
            IssizlikIsci = a.IssizlikIsci,
            SgkIsveren = a.SgkIsveren,
            IssizlikIsveren = a.IssizlikIsveren,
            TesvikIndirimi = a.TesvikIndirimi,
            OdenecekGv = a.OdenecekGv,
            OdenecekDv = a.OdenecekDv,
            Net = a.Net,
        };

        private async Task FirmaVarMiAsync(int firmaId, CancellationToken ct)
        {
            if (!await _db.Firmalar.AnyAsync(f => f.Id == firmaId, ct))
                throw new KeyNotFoundException($"Firma bulunamadı: Id={firmaId}");
        }
    }
}
