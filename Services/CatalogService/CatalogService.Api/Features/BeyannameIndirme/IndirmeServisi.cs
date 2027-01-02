using System.IO.Compression;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using CatalogService.Api.Features.Declarations.Services;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.BeyannameIndirme
{
    /// <summary>
    /// Toplu Beyanname İndir'in bütün kuralları. Program bağlantıyı kendisi kurar ve iş sorar; kopan iş
    /// arka plan servisiyle değil, sonraki okuma/yoklamada sıraya döner (AjanIsServisi ile aynı yaklaşım).
    /// </summary>
    public class IndirmeServisi
    {
        public const int EnFazlaDeneme = 3, EnFazlaSirada = 5, EnFazlaFirma = 300, EnFazlaGun = 100, EnFazlaZip = 500;
        public const int EnBuyukBelge = 20 * 1024 * 1024;
        public const long EnBuyukZip = 200L * 1024 * 1024;
        public static readonly TimeSpan KopmaSuresi = TimeSpan.FromMinutes(5);

        private readonly CatalogContext _db;
        private readonly BeyannameFirmaErisimi _erisim;
        private readonly BeyannameAjanDurumu _ajan;
        private readonly TimeProvider _saat;
        private readonly TakipBaglayici _takip;
        private readonly ILogger<IndirmeServisi> _log;

        public IndirmeServisi(CatalogContext db, BeyannameFirmaErisimi erisim, BeyannameAjanDurumu ajan, TimeProvider saat, TakipBaglayici takip, ILogger<IndirmeServisi> log)
            => (_db, _erisim, _ajan, _saat, _takip, _log) = (db, erisim, ajan, saat, takip, log);

        private DateTime Simdi => _saat.GetUtcNow().UtcDateTime;
        // Türkiye 2016'dan beri sabit UTC+3; container saati UTC.
        private DateOnly Bugun => DateOnly.FromDateTime(Simdi.AddHours(3));

        // ── Site ────────────────────────────────────────────────────────────

        public async Task<EkranDto> EkranAsync(ClaimsPrincipal k, DateOnly baslangic, DateOnly bitis, CancellationToken ct)
        {
            AralikDenetle(baslangic, bitis);
            await KopanlariTopla(ct);
            var firmalar = (await _erisim.Firmalar(_db, k).Where(f => f.Aktif).OrderBy(f => f.KisaAd)
                    .Select(f => new { f.Id, f.KisaAd, f.Unvan, f.VergiKimlikNo }).ToListAsync(ct))
                .Select(f => new FirmaSatiriDto(f.Id, f.KisaAd, f.Unvan, NumaraGecerli(f.VergiKimlikNo))).ToList();
            if (!_erisim.Gorebilir(k)) return new(false, null, false, firmalar, new(), null, 0);

            var idler = firmalar.Select(f => f.Id).ToList();
            var (bas, son) = (baslangic.ToDateTime(TimeOnly.MinValue), bitis.AddDays(1).ToDateTime(TimeOnly.MinValue));
            var belgeler = await _db.IndirilenBelgeler.AsNoTracking()
                .Where(b => idler.Contains(b.FirmaId) && b.YuklemeZamani >= bas && b.YuklemeZamani < son)
                .OrderBy(b => b.Donem).ThenBy(b => b.Tur).ThenBy(b => b.YuklemeZamani).ThenBy(b => b.Anahtar)
                .Select(b => new BelgeDto(b.Id, b.FirmaId, b.Tur, b.Donem, b.Tahakkuk, b.YuklemeZamani, b.Not)).ToListAsync(ct);

            // Önce çalışan, sonra sıradaki ilk iş, yoksa en son biten.
            var isler = _db.IndirmeIsleri.AsNoTracking().Include(x => x.Firmalar);
            var is_ = await isler.Where(x => x.Durum == IndirmeDurumu.Calisiyor || x.Durum == IndirmeDurumu.Bekliyor)
                          .OrderByDescending(x => x.Durum).ThenBy(x => x.OlusturmaZamani).FirstOrDefaultAsync(ct)
                      ?? await isler.OrderByDescending(x => x.OlusturmaZamani).FirstOrDefaultAsync(ct);
            var sirada = await _db.IndirmeIsleri.CountAsync(x => x.Durum == IndirmeDurumu.Bekliyor, ct);
            var makine = _ajan.BagliMakine();
            return new(makine is not null, makine, true, firmalar, belgeler, is_ is null ? null : Dto(is_), sirada);
        }

        public async Task<Guid> BaslatAsync(ClaimsPrincipal k, YeniIsDto istek, CancellationToken ct)
        {
            AralikDenetle(istek.Baslangic, istek.Bitis);
            var istenen = (istek.FirmaIdler ?? new()).Distinct().ToList();
            if (istenen.Count == 0) throw new IndirmeKuralHatasi("En az bir firma seçin.");
            if (istenen.Count > EnFazlaFirma) throw new IndirmeKuralHatasi($"Bir seferde en çok {EnFazlaFirma} firma seçilebilir.");

            var firmalar = await _erisim.Firmalar(_db, k).Where(f => istenen.Contains(f.Id)).OrderBy(f => f.KisaAd)
                .Select(f => new { f.Id, f.Aktif, f.VergiKimlikNo }).ToListAsync(ct);
            if (firmalar.Count != istenen.Count) throw new IndirmeKuralHatasi("Seçilen firmalardan biri bulunamadı ya da erişiminiz yok.", 403);
            if (firmalar.Any(f => !f.Aktif || !NumaraGecerli(f.VergiKimlikNo))) throw new IndirmeKuralHatasi("Pasif ya da geçerli VKN'si ya da TC kimlik numarası olmayan firma indirilemez.");

            await KopanlariTopla(ct);
            if (await _db.IndirmeIsleri.CountAsync(x => x.Durum == IndirmeDurumu.Bekliyor, ct) >= EnFazlaSirada)
                throw new IndirmeKuralHatasi("Sırada çok iş var; bitmelerini bekleyin ya da birini iptal edin.", 409);

            var (id, ad) = Kisi(k);
            var yeni = new IndirmeIsi
            {
                Id = Guid.NewGuid(), Baslangic = istek.Baslangic, Bitis = istek.Bitis, OlusturanId = id, OlusturanAd = ad, OlusturmaZamani = Simdi,
                Firmalar = firmalar.Select((f, i) => new IndirmeFirmasi { FirmaId = f.Id, Sira = i }).ToList()
            };
            _db.IndirmeIsleri.Add(yeni);
            await _db.SaveChangesAsync(ct);
            return yeni.Id;
        }

        public async Task IptalAsync(ClaimsPrincipal k, Guid isId, CancellationToken ct)
        {
            if (!_erisim.Gorebilir(k)) throw new IndirmeKuralHatasi("Yetkiniz yok.", 403);
            var is_ = await _db.IndirmeIsleri.FirstOrDefaultAsync(x => x.Id == isId, ct) ?? throw new IndirmeKuralHatasi("İş bulunamadı.", 404);
            if (!is_.Acik) return;
            (is_.Durum, is_.BitisZamani, is_.IptalEdenAd) = (IndirmeDurumu.IptalEdildi, Simdi, Kisi(k).Ad);
            is_.Mesaj = $"{is_.IptalEdenAd} iptal etti.";
            await KaydetAsync(ct);
        }

        public async Task<(string Ad, byte[] Pdf)> BelgeAsync(ClaimsPrincipal k, Guid belgeId, CancellationToken ct)
        {
            var (belgeler, adlar) = await ErisilenBelgeler(k, new() { belgeId }, ct);
            var b = belgeler.Single();
            await ErisimYaz(k, belgeler, false, ct);
            return ($"{DosyaParcasi(adlar[b.FirmaId])} {b.Donem} {BelgeAdi(b)}.pdf", (await _db.BelgeIcerikleri.AsNoTracking().SingleAsync(x => x.BelgeId == b.Id, ct)).Pdf);
        }

        /// <summary>Kısa ad / dönem / belge düzeniyle, bilgisayardaki klasörlerin aynısı.</summary>
        public async Task<byte[]> ZipAsync(ClaimsPrincipal k, List<Guid>? idler, CancellationToken ct)
        {
            idler = (idler ?? new()).Distinct().ToList();
            if (idler.Count is 0 or > EnFazlaZip) throw new IndirmeKuralHatasi($"1 ile {EnFazlaZip} arasında belge seçin.");
            var (belgeler, adlar) = await ErisilenBelgeler(k, idler, ct);
            if (belgeler.Sum(b => (long)b.Boyut) > EnBuyukZip) throw new IndirmeKuralHatasi("Seçilen belgeler tek ZIP için çok büyük; daha az firma seçin.");
            await ErisimYaz(k, belgeler, true, ct);

            using var bellek = new MemoryStream();
            var kullanilan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var zip = new ZipArchive(bellek, ZipArchiveMode.Create, true))
                foreach (var b in belgeler)
                {
                    var kok = $"{DosyaParcasi(adlar[b.FirmaId])}/{b.Donem}/{BelgeAdi(b)}";
                    var ad = kok;
                    if (!kullanilan.Add(ad)) ad = $"{kok} ({b.YuklemeZamani:yyyy-MM-dd HH.mm.ss})";
                    for (var i = 2; ad != kok && !kullanilan.Add(ad); i++) ad = $"{kok} ({b.YuklemeZamani:yyyy-MM-dd HH.mm.ss}) {i}";
                    await using var y = zip.CreateEntry(ad + ".pdf", CompressionLevel.Fastest).Open();
                    await y.WriteAsync((await _db.BelgeIcerikleri.AsNoTracking().SingleAsync(x => x.BelgeId == b.Id, ct)).Pdf, ct);
                }
            return bellek.ToArray();
        }

        private async Task<(List<IndirilenBelge>, Dictionary<int, string>)> ErisilenBelgeler(ClaimsPrincipal k, List<Guid> idler, CancellationToken ct)
        {
            var belgeler = await _db.IndirilenBelgeler.AsNoTracking().Where(b => idler.Contains(b.Id)).OrderBy(b => b.YuklemeZamani).ThenBy(b => b.Anahtar).ToListAsync(ct);
            var firmaIdler = belgeler.Select(b => b.FirmaId).Distinct().ToList();
            var adlar = await _erisim.Firmalar(_db, k).Where(f => firmaIdler.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.KisaAd, ct);
            // Erişimi olmayana belgenin varlığı da söylenmez.
            if (belgeler.Count != idler.Count || adlar.Count != firmaIdler.Count) throw new IndirmeKuralHatasi("Belge bulunamadı.", 404);
            return (belgeler, adlar);
        }

        private async Task ErisimYaz(ClaimsPrincipal k, List<IndirilenBelge> belgeler, bool toplu, CancellationToken ct)
        {
            var (id, ad) = Kisi(k);
            _db.BelgeErisimleri.AddRange(belgeler.Select(b => new BelgeErisimi { BelgeId = b.Id, FirmaId = b.FirmaId, KullaniciId = id, KullaniciAd = ad, Toplu = toplu, Zaman = Simdi }));
            await _db.SaveChangesAsync(ct);
        }

        // ── Program ─────────────────────────────────────────────────────────

        public async Task<YoklamaYaniti> YoklaAsync(string ajanId, YoklamaDto y, CancellationToken ct)
        {
            _ajan.Ses(ajanId, Kirp(y.Makine, 60) ?? "bilgisayar", Kirp(y.Surum, 20) ?? "");
            await KopanlariTopla(ct);

            if (y.CalisanIsId is { } calisan)
            {
                var suren = await _db.IndirmeIsleri.FirstOrDefaultAsync(x => x.Id == calisan && x.AjanId == ajanId && x.Durum == IndirmeDurumu.Calisiyor, ct);
                if (suren is null) return new(true, null);
                (suren.SonSesZamani, suren.Mesaj) = (Simdi, Kirp(y.Mesaj, 500));
                await KaydetAsync(ct);
                return new(false, null);
            }

            // Program iş istiyor ama üstünde çalışan iş görünüyor: yeniden başlatılmış. Aynı iş geri verilir.
            var is_ = await _db.IndirmeIsleri.Include(x => x.Firmalar).Where(x => x.AjanId == ajanId && x.Durum == IndirmeDurumu.Calisiyor).OrderBy(x => x.OlusturmaZamani).FirstOrDefaultAsync(ct);
            if (is_ is not null && is_.Deneme >= EnFazlaDeneme)
            {
                Birak(is_);
                await KaydetAsync(ct);
                is_ = null;
            }
            is_ ??= await _db.IndirmeIsleri.Include(x => x.Firmalar).Where(x => x.Durum == IndirmeDurumu.Bekliyor).OrderBy(x => x.OlusturmaZamani).FirstOrDefaultAsync(ct);
            if (is_ is null) return new(false, null);

            var idler = is_.Firmalar.Select(f => f.FirmaId).ToList();
            var firmalar = await _db.Firmalar.AsNoTracking().Where(f => idler.Contains(f.Id) && f.Aktif).ToDictionaryAsync(f => f.Id, ct);
            var tcAranir = TcArayabilir(y.Surum);
            foreach (var f in is_.Firmalar)
                (f.Durum, f.Not) = !firmalar.TryGetValue(f.FirmaId, out var x) || !NumaraGecerli(x.VergiKimlikNo)
                        ? (IndirmeFirmaDurumu.Hatali, "Firma artık aktif değil ya da VKN'si / TC kimlik numarası geçersiz.")
                    : !tcAranir && TcGecerli(x.VergiKimlikNo)
                        ? (IndirmeFirmaDurumu.Hatali, $"Şahıs firması için ofisteki programın {TcSurumu} ya da yenisi gerekir.")
                    : (IndirmeFirmaDurumu.Bekliyor, (string?)null);
            var gidecek = is_.Firmalar.Where(f => f.Durum == IndirmeFirmaDurumu.Bekliyor).OrderBy(f => f.Sira)
                .Select(f => new PaketFirmasi(f.FirmaId, firmalar[f.FirmaId].KisaAd, firmalar[f.FirmaId].VergiKimlikNo.Trim())).ToList();

            (is_.Durum, is_.AjanId, is_.SonSesZamani, is_.Mesaj) = (IndirmeDurumu.Calisiyor, ajanId, Simdi, null);
            is_.BaslamaZamani ??= Simdi;
            is_.Deneme++;
            if (gidecek.Count == 0) (is_.Durum, is_.BitisZamani, is_.Mesaj) = (IndirmeDurumu.Basarisiz, Simdi, "İndirilecek firma kalmadı.");
            if (!await KaydetAsync(ct) || gidecek.Count == 0) return new(false, null);
            return new(false, new(is_.Id, is_.Baslangic, is_.Bitis, gidecek));
        }

        public async Task FirmaBildirAsync(string ajanId, Guid isId, int firmaId, FirmaBildirimi d, CancellationToken ct)
        {
            var (is_, f) = await KendiIsi(ajanId, isId, firmaId, ct);
            if (!Enum.IsDefined(d.Durum)) throw new IndirmeKuralHatasi("Durum geçersiz.");
            (f!.Durum, f.Not, f.Indi, f.Atlandi, f.Hatali) = (d.Durum, Kirp(d.Not, 500), Math.Max(0, d.Indi), Math.Max(0, d.Atlandi), Math.Max(0, d.Hatali));
            is_.SonSesZamani = Simdi;
            await KaydetAsync(ct);
        }

        public async Task<bool> BelgeEkleAsync(string ajanId, Guid isId, int firmaId, BelgeBilgisi b, byte[] pdf, CancellationToken ct)
        {
            await KendiIsi(ajanId, isId, firmaId, ct);
            if (pdf.Length is 0 or > EnBuyukBelge || !pdf.AsSpan().StartsWith("%PDF-"u8)) throw new IndirmeKuralHatasi("Dosya geçerli bir PDF değil ya da çok büyük.");
            if (!Regex.IsMatch(b.Tur ?? "", @"^[\p{L}0-9][\p{L}0-9 _-]{0,29}\z")) throw new IndirmeKuralHatasi("Beyanname türü geçersiz.");
            if (!Regex.IsMatch(b.Donem ?? "", @"^20[0-9]{2}-(0[1-9]|1[0-2])\z")) throw new IndirmeKuralHatasi("Dönem geçersiz.");
            if (string.IsNullOrWhiteSpace(b.Anahtar) || b.Anahtar.Length > 150) throw new IndirmeKuralHatasi("Belge anahtarı geçersiz.");
            if (await _db.IndirilenBelgeler.FirstOrDefaultAsync(x => x.FirmaId == firmaId && x.Anahtar == b.Anahtar, ct) is { } eski)
            {
                // Program inmiş SGK fişini yeniden doğrulamış olabilir: aynı dosyaysa yalnız notu güncellenir, tutarı yeniden okunur.
                var not = Kirp(b.Not, 200);
                if (eski.Tur != GibOzeti.Sgk || eski.Not == not || eski.Sha256 != Convert.ToHexString(SHA256.HashData(pdf))) return false;
                eski.Not = not;
                await _db.SaveChangesAsync(ct);
                if (await _db.TakipBelgeleri.AnyAsync(t => t.BelgeId == eski.Id, ct)) await TakipeIsle(eski.Id, ct);
                return false;
            }

            var id = Guid.NewGuid();
            _db.IndirilenBelgeler.Add(new IndirilenBelge
            {
                Id = id, FirmaId = firmaId, Anahtar = b.Anahtar, Tur = b.Tur!, Donem = b.Donem!, Tahakkuk = b.Tahakkuk, YuklemeZamani = b.YuklemeZamani,
                Not = Kirp(b.Not, 200), Boyut = pdf.Length, Sha256 = Convert.ToHexString(SHA256.HashData(pdf)), IsId = isId, AjanId = ajanId, EklenmeZamani = Simdi,
                Icerik = new BelgeIcerigi { BelgeId = id, Pdf = pdf }
            });
            await _db.SaveChangesAsync(ct);

            await TakipeIsle(id, ct);
            return true;
        }

        /// <summary>Belge saklandı; Takip'e bağlanamaması yüklemeyi bozmaz, "Takip'e işle" listesinde kalır.</summary>
        private async Task TakipeIsle(Guid belgeId, CancellationToken ct)
        {
            try { await _takip.IsleAsync(new[] { belgeId }, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { _log.LogError(ex, "Belge {BelgeId} Takip'e bağlanamadı", belgeId); }
        }

        public async Task BitirAsync(string ajanId, Guid isId, BitisBildirimi d, CancellationToken ct)
        {
            var is_ = await _db.IndirmeIsleri.FirstOrDefaultAsync(x => x.Id == isId && x.AjanId == ajanId, ct) ?? throw new IndirmeKuralHatasi("İş bulunamadı.", 404);
            if (!is_.Acik) return; // iptal edilmiş iş "tamamlandı"ya dönmez
            (is_.Durum, is_.BitisZamani, is_.Mesaj) = (d.Basarili ? IndirmeDurumu.Tamamlandi : IndirmeDurumu.Basarisiz, Simdi, Kirp(d.Mesaj, 500));
            await KaydetAsync(ct);
        }

        // ── Ortak ───────────────────────────────────────────────────────────

        private async Task<(IndirmeIsi, IndirmeFirmasi?)> KendiIsi(string ajanId, Guid isId, int firmaId, CancellationToken ct)
        {
            var is_ = await _db.IndirmeIsleri.Include(x => x.Firmalar).FirstOrDefaultAsync(x => x.Id == isId && x.AjanId == ajanId, ct);
            var f = is_?.Firmalar.FirstOrDefault(x => x.FirmaId == firmaId);
            if (is_ is null || f is null) throw new IndirmeKuralHatasi("İş bulunamadı.", 404);
            if (is_.Durum != IndirmeDurumu.Calisiyor) throw new IndirmeKuralHatasi("İş artık açık değil.", 409);
            return (is_, f);
        }

        private async Task KopanlariTopla(CancellationToken ct)
        {
            var esik = Simdi - KopmaSuresi;
            var kopan = await _db.IndirmeIsleri.Where(x => x.Durum == IndirmeDurumu.Calisiyor && x.SonSesZamani < esik).ToListAsync(ct);
            if (kopan.Count == 0) return;
            foreach (var x in kopan)
                if (x.Deneme >= EnFazlaDeneme) Birak(x);
                else (x.Durum, x.Mesaj) = (IndirmeDurumu.Bekliyor, "Programla bağlantı koptu; bağlanınca kaldığı yerden sürecek.");
            await KaydetAsync(ct);
        }

        private void Birak(IndirmeIsi x) =>
            (x.Durum, x.BitisZamani, x.Mesaj) = (IndirmeDurumu.Basarisiz, Simdi, $"Bağlantı {EnFazlaDeneme} kez koptu; iş bırakıldı. Yeniden İndir'e basarsanız inenler atlanır.");

        /// <summary>Başkası aynı anda değiştirdiyse sessizce vazgeçer; sonraki yoklama güncel hâli görür.</summary>
        private async Task<bool> KaydetAsync(CancellationToken ct)
        {
            try { await _db.SaveChangesAsync(ct); return true; }
            catch (DbUpdateConcurrencyException) { _db.ChangeTracker.Clear(); return false; }
        }

        private void AralikDenetle(DateOnly bas, DateOnly son)
        {
            if (bas > son) throw new IndirmeKuralHatasi("Başlangıç tarihi bitişten sonra.");
            if (son > Bugun) throw new IndirmeKuralHatasi("Bitiş tarihi bugünden sonra.");
            if (son.DayNumber - bas.DayNumber > EnFazlaGun) throw new IndirmeKuralHatasi($"Aralık en çok {EnFazlaGun} gün olabilir.");
        }

        private static (string Id, string Ad) Kisi(ClaimsPrincipal k)
        {
            var id = k.FindFirst("sub")?.Value ?? k.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var ad = k.FindFirst("name")?.Value ?? k.FindFirst("preferred_username")?.Value ?? k.FindFirst(ClaimTypes.Name)?.Value ?? k.FindFirst(ClaimTypes.Email)?.Value ?? $"#{id}";
            return (Kirp(id, 64) ?? "", Kirp(ad, 150) ?? "");
        }

        private static string BelgeAdi(IndirilenBelge b) => $"{b.Tur} {(b.Tahakkuk ? "tahakkuk" : "beyanname")}{(b.Tur == GibOzeti.Sgk && GibOzeti.SgkNo(b) is { Toplam: > 1 } n ? $" {n.No}" : "")}";

        private static string DosyaParcasi(string ad)
        {
            var s = Regex.Replace(ad, @"[^\p{L}\p{N} &()-]+", " ").Trim();
            return s.Length == 0 ? "Firma" : s;
        }

        private static string? Kirp(string? s, int n) => string.IsNullOrWhiteSpace(s) ? null : s.Trim() is var t && t.Length > n ? t[..n] : t;

        /// <summary>Şahıs firmasını TC ile arayabilen ilk program. Eskisi 11 haneli numara görünce bütün işi reddeder.</summary>
        public static readonly Version TcSurumu = new(1, 1, 1);

        private static bool TcArayabilir(string? surum) => Version.TryParse(surum, out var v) && v >= TcSurumu;

        /// <summary>Şirkette VKN, şahıs firmasında TC kimlik numarası.</summary>
        public static bool NumaraGecerli(string? ham) => VknGecerli(ham) || TcGecerli(ham);

        public static bool TcGecerli(string? ham)
        {
            var v = ham?.Trim() ?? "";
            if (v.Length != 11 || v[0] == '0' || v.Any(c => c is < '0' or > '9')) return false;
            var h = v.Select(c => c - '0').ToArray();
            var (tek, cift) = (h[0] + h[2] + h[4] + h[6] + h[8], h[1] + h[3] + h[5] + h[7]);
            return ((tek * 7 - cift) % 10 + 10) % 10 == h[9] && h.Take(10).Sum() % 10 == h[10];
        }

        /// <summary>10 hane ve kontrol hanesi.</summary>
        public static bool VknGecerli(string? ham)
        {
            var v = ham?.Trim() ?? "";
            if (v.Length != 10 || v.Any(c => c is < '0' or > '9')) return false;
            var toplam = 0;
            for (var i = 0; i < 9; i++)
            {
                var t = (v[i] - '0' + 9 - i) % 10;
                toplam += t == 9 ? 9 : t * (1 << (9 - i)) % 9;
            }
            return (10 - toplam % 10) % 10 == v[9] - '0';
        }

        private static IsDto Dto(IndirmeIsi x) => new(x.Id, x.Baslangic, x.Bitis, x.Durum, x.Mesaj, x.OlusturanAd, x.OlusturmaZamani, x.BitisZamani,
            x.Firmalar.OrderBy(f => f.Sira).Select(f => new IsFirmasiDto(f.FirmaId, f.Durum, f.Not, f.Indi, f.Atlandi, f.Hatali)).ToList());
    }
}
