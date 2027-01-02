using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FileApiService.Api.Core.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FileApiService.Api.Programlar
{
    public sealed record ProgramPaketDto(int Id, string Surum, string DosyaAdi, long Boyut, string Sha256, DateTime YuklemeUtc, string? Yukleyen);
    public sealed record ProgramDto(string Kod, string Ad, string Aciklama, IReadOnlyList<string> Adimlar, IReadOnlyList<ProgramPaketDto> Paketler);
    public sealed record ProgramIndirDto(string Url, string DosyaAdi);

    public sealed class ProgramHatasi(int durum, string mesaj) : Exception(mesaj) { public int Durum { get; } = durum; }

    public sealed class ProgramPaketServisi(FileDbContext db, IFileStorage depo, IPresignUrlService adres)
    {
        /// <summary>Yükleme üst sınırı. nginx ve gateway'deki 200 MB ile birlikte değişmeli.</summary>
        public const long EnFazlaBayt = 200L * 1024 * 1024;

        /// <summary>İndirme adresi kısa ömürlü: adres kopyalansa da birkaç dakika sonra çalışmaz.</summary>
        public static readonly TimeSpan AdresOmru = TimeSpan.FromMinutes(3);

        private static readonly string[] YasakUzantilar =
            { ".pdf", ".log", ".dat", ".xlsx", ".xls", ".csv", ".zip", ".har", ".env", ".pfx", ".pem", ".key" };

        /// <summary>Paketler yeniden eskiye; ilki indirilendir.</summary>
        public async Task<List<ProgramDto>> ListeAsync(CancellationToken ct)
        {
            var paketler = await db.ProgramPaketleri.AsNoTracking().ToListAsync(ct);
            return ProgramTanimlari.Hepsi.Select(t => new ProgramDto(t.Kod, t.Ad, t.Aciklama, t.Adimlar,
                paketler.Where(p => p.Kod == t.Kod).OrderByDescending(p => Version.Parse(p.Surum))
                        .Select(Dto).ToList())).ToList();
        }

        public async Task<ProgramIndirDto> IndirAsync(string kod, CancellationToken ct)
        {
            var son = (await db.ProgramPaketleri.AsNoTracking().Where(p => p.Kod == kod).ToListAsync(ct))
                .MaxBy(p => Version.Parse(p.Surum)) ?? throw new ProgramHatasi(404, "Bu program için yüklenmiş paket yok.");
            return new(await adres.GetReadUrlAsync(son.Key, AdresOmru, ct), son.DosyaAdi);
        }

        public async Task<ProgramPaketDto> YukleAsync(string kod, string dosyaAdi, Stream icerik, string? yukleyen, CancellationToken ct)
        {
            var tanim = ProgramTanimlari.Bul(kod) ?? throw new ProgramHatasi(404, "Program bulunamadı.");
            dosyaAdi = Path.GetFileName(dosyaAdi.Replace('\\', '/'));
            var onek = Path.GetFileNameWithoutExtension(tanim.ExeAdi);
            var m = Regex.Match(dosyaAdi, $@"^{Regex.Escape(onek)}-(\d{{1,5}}\.\d{{1,5}}\.\d{{1,5}})\.zip$", RegexOptions.CultureInvariant);
            if (!m.Success) throw new ProgramHatasi(400, $"Dosya adı \"{onek}-1.2.3.zip\" biçiminde olmalı.");
            var surum = m.Groups[1].Value;

            ZipDenetle(icerik, tanim);
            if (await db.ProgramPaketleri.AnyAsync(p => p.Kod == kod && p.Surum == surum, ct))
                throw new ProgramHatasi(409, $"{surum} sürümü zaten yüklü. Yeni sürüm numarasıyla yükleyin ya da eskisini silin.");

            icerik.Position = 0;
            var ozet = Convert.ToHexString(await SHA256.HashDataAsync(icerik, ct)).ToLowerInvariant();
            icerik.Position = 0;

            // Her yükleme ayrı klasörde: yarım kalan ya da aynı anda gelen ikinci yükleme ötekinin dosyasını ezemez.
            var paket = new ProgramPaketi
            {
                Kod = kod, Surum = surum, DosyaAdi = dosyaAdi, Key = $"programlar/{kod}/{surum}/{Guid.NewGuid():N}/{dosyaAdi}",
                Boyut = icerik.Length, Sha256 = ozet, YuklemeUtc = DateTime.UtcNow, Yukleyen = yukleyen is { Length: > 100 } ? yukleyen[..100] : yukleyen
            };
            await depo.UploadAsync(paket.Key, icerik, "application/zip", ct);
            db.ProgramPaketleri.Add(paket);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                await depo.DeleteAsync(paket.Key, CancellationToken.None);
                throw;
            }
            return Dto(paket);
        }

        public async Task SilAsync(string kod, int id, CancellationToken ct)
        {
            var p = await db.ProgramPaketleri.FirstOrDefaultAsync(x => x.Id == id && x.Kod == kod, ct)
                ?? throw new ProgramHatasi(404, "Paket bulunamadı.");
            db.ProgramPaketleri.Remove(p);
            await db.SaveChangesAsync(ct);
            await depo.DeleteAsync(p.Key, ct);
        }

        /// <summary>Asıl içerik denetimi paketleme script'inde; burada yanlış ya da veri taşıyan ZIP'in yüklenmesi önlenir.</summary>
        private static void ZipDenetle(Stream icerik, ProgramTanimi tanim)
        {
            try
            {
                icerik.Position = 0;
                using var zip = new ZipArchive(icerik, ZipArchiveMode.Read, leaveOpen: true);
                if (!zip.Entries.Any(e => e.FullName == tanim.ExeAdi))
                    throw new ProgramHatasi(400, $"ZIP'in kökünde {tanim.ExeAdi} yok.");
                var yasak = zip.Entries.FirstOrDefault(e => YasakUzantilar.Contains(Path.GetExtension(e.Name).ToLowerInvariant())
                                                            || e.FullName.Split('/', '\\').Contains(".."));
                if (yasak is not null) throw new ProgramHatasi(400, $"Pakette olmaması gereken dosya var: {yasak.FullName}");
            }
            catch (Exception e) when (e is InvalidDataException or IOException or ArgumentOutOfRangeException)
            {
                throw new ProgramHatasi(400, "Dosya geçerli bir ZIP değil.");
            }
        }

        private static ProgramPaketDto Dto(ProgramPaketi p) =>
            new(p.Id, p.Surum, p.DosyaAdi, p.Boyut, p.Sha256, DateTime.SpecifyKind(p.YuklemeUtc, DateTimeKind.Utc), p.Yukleyen);
    }
}
