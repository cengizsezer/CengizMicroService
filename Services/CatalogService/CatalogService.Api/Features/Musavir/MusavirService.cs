using System.Globalization;
using System.Text.RegularExpressions;
using CatalogService.Api.Infrastructure.Auth;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.Musavir
{
    public sealed class MusavirException(string? field, string message, int durum = StatusCodes.Status400BadRequest) : Exception(message)
    {
        public string? Field { get; } = field;
        public int Durum { get; } = durum;
    }

    /// <summary>
    /// Müşavir: yıllık had ve tutarlar, kural notları, tebliğler. Yalnız gösterim ve kayıt; bordro hesaplayıcı dahil hiçbir
    /// modül buradan okumaz, burası da onların parametrelerine bakmaz.
    /// </summary>
    public sealed class MusavirService(CatalogContext db, TimeProvider saat, IHttpCurrentUser? kullanici = null)
    {
        public const int DegerUzunlugu = 100, IcerikUzunlugu = 8000;
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public async Task<MusavirDto> HepsiAsync(CancellationToken ct = default)
        {
            var icerik = (await db.MusavirIcerikleri.AsNoTracking().ToListAsync(ct)).ToLookup(x => x.KartId);
            var deger = (await db.MusavirDegerleri.AsNoTracking().ToListAsync(ct)).ToLookup(x => x.KalemId);
            var kalem = (await db.MusavirKalemleri.AsNoTracking().OrderBy(x => x.Sira).ThenBy(x => x.Id).ToListAsync(ct)).ToLookup(x => x.KartId);
            var kart = (await db.MusavirKartlari.AsNoTracking().OrderBy(x => x.Sira).ThenBy(x => x.Id).ToListAsync(ct)).ToLookup(x => x.BolumId ?? 0);

            List<MusavirKartDto> Kartlar(int bolumId) => kart[bolumId].Select(k => new MusavirKartDto(k.Id, k.Baslik, k.Genis, k.IlkYil, k.Tur,
                icerik[k.Id].OrderBy(x => x.Yil).Select(x => new MusavirIcerikDto(x.Yil, x.Metin)).ToList(),
                kalem[k.Id].Select(s => new MusavirKalemDto(s.Id, s.Ad, s.Madde, s.AnaAd, s.AnaSira,
                    deger[s.Id].OrderBy(d => d.Yil).Select(Dto).ToList())).ToList())).ToList();

            return new(
                await db.MusavirYillari.AsNoTracking().OrderBy(y => y.Yil).Select(y => new MusavirYilDto(y.Yil, y.YenidenDegerleme)).ToListAsync(ct),
                (await db.MusavirBolumleri.AsNoTracking().OrderBy(b => b.Sira).ToListAsync(ct))
                    .Select(b => new MusavirBolumDto(b.Id, b.Kod, b.Ad, b.YenidenDegerleme, Kartlar(b.Id))).ToList(),
                (await db.MusavirBelgeleri.AsNoTracking().OrderBy(b => b.Yil).ThenBy(b => b.Sira).ThenBy(b => b.Id).ToListAsync(ct)).Select(Dto).ToList(),
                Kartlar(0));
        }

        public async Task<MusavirDegerDto> DegerKaydetAsync(int kalemId, int yil, MusavirDegerKaydetDto istek, CancellationToken ct = default)
        {
            await YilDogrula(yil, ct);
            if (!Enum.IsDefined(istek.Durum)) throw new MusavirException("durum", "Geçersiz durum.");
            if (!await db.MusavirKalemleri.AnyAsync(k => k.Id == kalemId, ct)) throw Yok("Kalem");
            if (istek.BelgeId is { } b && !await db.MusavirBelgeleri.AnyAsync(x => x.Id == b && x.Yil == yil, ct))
                throw new MusavirException("belgeId", "Belge bu yıla ait değil.");

            var (sayi, metin) = Coz(istek.Deger);
            if (sayi is null && metin is null && istek.Durum != MusavirDurum.Bekleniyor)
                throw new MusavirException("deger", "Tutar boşsa durum \"Bekleniyor\" olmalı.");

            var d = await db.MusavirDegerleri.FirstOrDefaultAsync(x => x.KalemId == kalemId && x.Yil == yil, ct);
            if (d is null) db.MusavirDegerleri.Add(d = new() { KalemId = kalemId, Yil = yil });

            if (d.Sayi != sayi || d.Metin != metin || d.Durum != istek.Durum)
                db.MusavirGecmisi.Add(new()
                {
                    KalemId = kalemId, Yil = yil, Eski = Yaz(d.Sayi, d.Metin), Yeni = Yaz(sayi, metin),
                    EskiDurum = d.Durum, YeniDurum = istek.Durum, Kullanici = KullaniciAdi(), ZamanUtc = Simdi()
                });
            (d.Sayi, d.Metin, d.Durum, d.BelgeId) = (sayi, metin, istek.Durum, istek.BelgeId);
            await db.SaveChangesAsync(ct);
            return Dto(d);
        }

        public async Task<MusavirIcerikDto> IcerikKaydetAsync(int kartId, int yil, MusavirIcerikKaydetDto istek, CancellationToken ct = default)
        {
            await YilDogrula(yil, ct);
            var kart = await db.MusavirKartlari.FirstOrDefaultAsync(k => k.Id == kartId, ct) ?? throw Yok("Kart");
            if (kart.Tur == MusavirKartTuru.Kalem) throw new MusavirException(null, "Bu kartın tutarları kalem kalem düzeltilir.");

            var metin = string.Join('\n', (istek.Metin ?? "").Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0));
            if (metin.Length == 0) throw new MusavirException("metin", "Metin boş olamaz.");
            if (metin.Length > IcerikUzunlugu) throw new MusavirException("metin", $"Metin en çok {IcerikUzunlugu} karakter olabilir.");

            var i = await db.MusavirIcerikleri.FirstOrDefaultAsync(x => x.KartId == kartId && x.Yil == yil, ct);
            if (i?.Metin != metin)
            {
                db.MusavirGecmisi.Add(new() { KartId = kartId, Yil = yil, Eski = i?.Metin, Yeni = metin, Kullanici = KullaniciAdi(), ZamanUtc = Simdi() });
                if (i is null) db.MusavirIcerikleri.Add(i = new() { KartId = kartId, Yil = yil });
                i.Metin = metin;
                await db.SaveChangesAsync(ct);
            }
            return new(yil, metin);
        }

        public async Task<List<MusavirGecmisDto>> GecmisAsync(int? kalemId, int? kartId, CancellationToken ct = default)
            => kalemId is null && kartId is null
                ? throw new MusavirException(null, "Kalem ya da kart belirtilmeli.")
                : (await db.MusavirGecmisi.AsNoTracking()
                    .Where(g => kalemId != null ? g.KalemId == kalemId : g.KartId == kartId)
                    .OrderByDescending(g => g.Id).Take(100).ToListAsync(ct))
                  .Select(g => new MusavirGecmisDto(g.Yil, g.Eski, g.Yeni, g.EskiDurum, g.YeniDurum, g.Kullanici, DateTime.SpecifyKind(g.ZamanUtc, DateTimeKind.Utc)))
                  .ToList();

        /// <summary>Yeni yıl: bütün kalemler o yıl için "Bekleniyor" açılır; tutarlar sayfadan girilir, kod gerekmez.</summary>
        public async Task YilEkleAsync(MusavirYilEkleDto istek, CancellationToken ct = default)
        {
            var son = await db.MusavirYillari.MaxAsync(y => (int?)y.Yil, ct);
            if (istek.Yil is < 2000 or > 2100 || (son is { } s && istek.Yil != s + 1))
                throw new MusavirException("yil", son is null ? "Geçersiz yıl." : $"Eklenebilecek yıl: {son + 1}.");
            if (istek.YenidenDegerleme is <= 0 or > 1000) throw new MusavirException("yenidenDegerleme", "Oran 0 ile 1000 arasında olmalı.");

            db.MusavirYillari.Add(new() { Yil = istek.Yil, YenidenDegerleme = istek.YenidenDegerleme });
            foreach (var id in await db.MusavirKalemleri.Select(k => k.Id).ToListAsync(ct))
                db.MusavirDegerleri.Add(new() { KalemId = id, Yil = istek.Yil, Durum = MusavirDurum.Bekleniyor });
            await db.SaveChangesAsync(ct);
        }

        public async Task<MusavirBelgeDto> BelgeKaydetAsync(int? id, MusavirBelgeKaydetDto istek, CancellationToken ct = default)
        {
            await YilDogrula(istek.Yil, ct);
            string kod = Alan(istek.Kod, "kod", "Kısa ad", 60)!, ad = Alan(istek.Ad, "ad", "Ad", 250)!, adres = Alan(istek.Adres, "adres", "Adres", 300)!;
            if (!AdresGecerli(adres))
                throw new MusavirException("adres", "Adres https://www.resmigazete.gov.tr ile başlayıp .pdf ile bitmeli.");
            if (!await db.MusavirBolumleri.AnyAsync(b => b.Id == istek.BolumId, ct)) throw new MusavirException("bolumId", "Bölüm seçilmeli.");
            if (await db.MusavirBelgeleri.AnyAsync(b => b.Kod == kod && b.Id != id, ct)) throw new MusavirException("kod", $"\"{kod}\" kısa adı kullanılıyor.");

            MusavirBelge belge;
            if (id is null)
                db.MusavirBelgeleri.Add(belge = new() { Sira = 1 + (await db.MusavirBelgeleri.MaxAsync(b => (int?)b.Sira, ct) ?? 0) });
            else
                belge = await db.MusavirBelgeleri.FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw Yok("Belge");

            // Adres değişince saklanan PDF artık başka belgenindir; yeniden indirilmesi gerekir.
            if (id is not null && belge.Adres != adres) (belge.DosyaId, belge.DosyaUtc, belge.DosyaEkleyen) = (null, null, null);
            (belge.Kod, belge.Ad, belge.Adres, belge.BolumId, belge.Yil) = (kod, ad, adres, istek.BolumId, istek.Yil);
            belge.ResmiGazete = Alan(istek.ResmiGazete, "resmiGazete", "Resmî Gazete bilgisi", 100, false);
            belge.Yururluk = Alan(istek.Yururluk, "yururluk", "Yürürlük", 50, false);
            await db.SaveChangesAsync(ct);
            return Dto(belge);
        }

        /// <summary>Dosya servisine konmuş PDF'i belgeye bağlar.</summary>
        public async Task<MusavirBelgeDto> DosyaBaglaAsync(int id, int dosyaId, CancellationToken ct = default)
        {
            if (dosyaId <= 0) throw new MusavirException("dosyaId", "Geçersiz dosya.");
            var b = await db.MusavirBelgeleri.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw Yok("Belge");
            (b.DosyaId, b.DosyaUtc, b.DosyaEkleyen) = (dosyaId, Simdi(), KullaniciAdi());
            await db.SaveChangesAsync(ct);
            return Dto(b);
        }

        /// <summary>FileApiService'teki ResmiGazeteAdresi ile aynı kural; asıl indirme denetimi oradadır.</summary>
        public static bool AdresGecerli(string adres) =>
            Uri.TryCreate(adres, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.IsDefaultPort && u.UserInfo.Length == 0
            && u.Host is "www.resmigazete.gov.tr" or "resmigazete.gov.tr" && u.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

        /// <summary>"1.234,56" sayıdır; "%50", "4.610 – 7.354", "Binde 20" metindir. "12.5" gibi belirsiz yazım reddedilir.</summary>
        public static (decimal? Sayi, string? Metin) Coz(string? girdi)
        {
            var s = girdi?.Trim();
            if (string.IsNullOrEmpty(s)) return (null, null);
            if (Regex.IsMatch(s, @"^(\d{1,13}|\d{1,3}(\.\d{3}){1,4})(,\d{1,2})?$", RegexOptions.CultureInvariant))
                return (decimal.Parse(s.Replace(".", ""), NumberStyles.AllowDecimalPoint, Tr), null);
            if (Regex.IsMatch(s, @"^[\d.,\s]+$") && !Regex.IsMatch(s, @"^\d{2}\.\d{2}\.\d{4}$"))
                throw new MusavirException("deger", "Sayıyı 1.234,56 biçiminde yazın.");
            return s.Length > DegerUzunlugu ? throw new MusavirException("deger", $"Değer en çok {DegerUzunlugu} karakter olabilir.") : (null, s);
        }

        internal static string? Yaz(decimal? sayi, string? metin) => sayi is { } s ? s.ToString(s % 1 == 0 ? "N0" : "N2", Tr) : metin;

        private async Task YilDogrula(int yil, CancellationToken ct)
        {
            if (!await db.MusavirYillari.AnyAsync(y => y.Yil == yil, ct)) throw new MusavirException("yil", $"{yil} yılı tanımlı değil.");
        }

        private static string? Alan(string? deger, string alan, string ad, int uzunluk, bool zorunlu = true)
        {
            var s = deger?.Trim();
            if (string.IsNullOrEmpty(s)) return zorunlu ? throw new MusavirException(alan, $"{ad} boş olamaz.") : null;
            return s.Length > uzunluk ? throw new MusavirException(alan, $"{ad} en çok {uzunluk} karakter olabilir.") : s;
        }

        private static MusavirException Yok(string ne) => new(null, $"{ne} bulunamadı.", StatusCodes.Status404NotFound);
        private DateTime Simdi() => saat.GetUtcNow().UtcDateTime;

        private string? KullaniciAdi()
        {
            var ad = kullanici is { IsAuthenticated: true } ? kullanici.UserName : null;
            return ad is { Length: > 100 } ? ad[..100] : ad;
        }

        private static MusavirDegerDto Dto(MusavirDeger d) => new(d.Yil, d.Sayi, d.Metin, d.Durum, d.BelgeId);
        private static MusavirBelgeDto Dto(MusavirBelge b) => new(b.Id, b.Kod, b.BolumId, b.Yil, b.Ad, b.ResmiGazete, b.Yururluk, b.Adres, b.OncekiKarsilik,
            b.DosyaId, b.DosyaUtc is { } z ? DateTime.SpecifyKind(z, DateTimeKind.Utc) : null);
    }
}
