using System.Globalization;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.Payroll.Parametreler
{
    /// <summary>
    /// Parametre ekranının okuma/yazma işi. Hesap yılları koddaki setten salt okunur gösterilir; taslak yıl
    /// tablodan gelir ve hiçbir hesaba girmez.
    /// </summary>
    public class BordroParametreServisi(CatalogContext db, IBordroParametreKaynagi kaynak, TimeProvider saat)
    {
        /// <summary>Ekrandan girilebilen yıl. Hesaba açılınca listeden çıkar.</summary>
        public const int TaslakYil = 2027;
        private const int TaslakAy = 1;

        public List<BordroYilDto> Yillar() => kaynak.Yillar.Select(kaynak.Bul).Select(s => new BordroYilDto
        {
            Yil = s!.Yil,
            Hesap = s.BordroVar,
            BeyanSiniri = s.Bul("bey"),
            StopajSecenekleri = Degerler(s, "st1", "st2", "st3"),
            EgitimOranlari = Degerler(s, "gDig", "gYl", "gDok"),
            YolYemek = s.Bul("ykg") is not null,
        }).Append(new BordroYilDto { Yil = TaslakYil, Taslak = true, Uyari = BordroYilMesaji.HesapYok(TaslakYil) }).ToList();

        private static List<decimal> Degerler(BordroParametreSeti s, params string[] anahtarlar) =>
            anahtarlar.Select(s.Bul).OfType<decimal>().ToList();

        /// <param name="kisi">Kilidi açan; null ise adlar, zamanlar ve dayanak gönderilmez.</param>
        public async Task<BordroParametreDto> GetirAsync(int yil, string? kisi, CancellationToken ct = default)
        {
            var taslak = yil == TaslakYil;
            var set = kaynak.Bul(yil);
            if (!taslak && set is null) throw new BordroParametreHatasi(404, $"{yil} yılı için bordro değeri yok.");

            var kayitlar = taslak
                ? await db.BordroParametreDegerleri.AsNoTracking().Where(x => x.Yil == yil && x.GecerliAy == TaslakAy)
                    .ToDictionaryAsync(x => x.Anahtar, ct)
                : new();
            var onceki = kaynak.Bul(yil - 1);

            var dto = new BordroParametreDto
            {
                Yil = yil, Taslak = taslak, Kisi = kisi, OncekiYil = onceki?.Yil, Toplam = BordroParametreAlanlari.Tumu.Count,
                Satirlar = BordroParametreAlanlari.Tumu.Select(a =>
                {
                    var k = kayitlar.GetValueOrDefault(a.Anahtar);
                    var dolu = k?.Deger is not null;
                    return new BordroParametreSatirDto
                    {
                        Anahtar = a.Anahtar, Grup = a.Grup, Ad = a.Ad, Birim = a.Birim, Not = a.Not,
                        Deger = taslak ? k?.Deger : set!.Bul(a.Anahtar),
                        Onceki = onceki?.Bul(a.Anahtar),
                        Surum = k?.Surum ?? 0,
                        Dogrulandi = dolu && k!.Dogrulayan is not null,
                        Durum = dolu ? k!.Durum : BordroDegerDurumu.Yeni,
                        SuresiBitti = taslak && a.SuresiBitti(yil) ? a.Bitis : null,
                        HerYilBelirlenir = BordroParametreAlanlari.HerYilBelirlenen.Contains(a.Anahtar),
                        Dayanak = kisi is null ? null : k?.Dayanak,
                        Giren = kisi is null || !dolu ? null : k!.Giren,
                        GirisZamani = kisi is null || !dolu ? null : k!.GirisZamani,
                        Dogrulayan = kisi is null ? null : k?.Dogrulayan,
                        DogrulamaZamani = kisi is null ? null : k?.DogrulamaZamani,
                    };
                }).ToList()
            };
            dto.Girilen = dto.Satirlar.Count(x => x.Deger is not null);
            dto.Dogrulanan = dto.Satirlar.Count(x => x.Dogrulandi);
            return dto;
        }

        public async Task<List<BordroGecmisDto>> GecmisAsync(int yil, CancellationToken ct = default)
        {
            var liste = await db.BordroParametreGecmisi.AsNoTracking().Where(x => x.Yil == yil)
                .OrderByDescending(x => x.Id).Take(1000).ToListAsync(ct);
            return liste.Select(x => new BordroGecmisDto
            {
                Ad = BordroParametreAlanlari.Bul(x.Anahtar)?.Ad ?? x.Anahtar,
                Birim = BordroParametreAlanlari.Bul(x.Anahtar)?.Birim ?? BordroParametreBirimi.Tutar,
                Islem = x.Islem, Eski = x.Eski, Yeni = x.Yeni, Durum = x.Durum, Dayanak = x.Dayanak, Kisi = x.Kisi, Zaman = x.Zaman
            }).ToList();
        }

        /// <summary>Ya hepsi yazılır ya hiçbiri.</summary>
        public async Task<BordroParametreDto> KaydetAsync(int yil, BordroKaydetDto dto, string kisi, CancellationToken ct = default)
        {
            YazilabilirMi(yil);
            var satirlar = dto.Satirlar ?? new();
            if (satirlar.Count == 0) throw new BordroParametreHatasi(400, "Kaydedilecek değer yok.");
            if (satirlar.GroupBy(x => x.Anahtar).Any(g => g.Count() > 1)) throw new BordroParametreHatasi(400, "Aynı değer iki kez gönderildi.");

            var kayitlar = await db.BordroParametreDegerleri.Where(x => x.Yil == yil && x.GecerliAy == TaslakAy).ToDictionaryAsync(x => x.Anahtar, ct);
            var son = kayitlar.Values.Where(x => x.Deger is not null).ToDictionary(x => x.Anahtar, x => x.Deger!.Value);
            foreach (var s in satirlar)
            {
                var alan = AlanBul(s.Anahtar);
                SurumDenetle(alan, kayitlar.GetValueOrDefault(s.Anahtar), s.Surum);
                if (s.Dayanak?.Trim().Length > 200) throw new BordroParametreHatasi(400, $"{alan.Ad}: dayanak en çok 200 karakter.", s.Anahtar);
                DurumDenetle(alan, kayitlar.GetValueOrDefault(s.Anahtar), s, yil);
                if (s.Deger is { } d) son[s.Anahtar] = d; else son.Remove(s.Anahtar);
            }
            // Yalnız bu kayıtta dokunulan alanların hataları; sıra denetimi kayıtlı değerlerle birlikte yapılır.
            foreach (var s in satirlar.Where(x => x.Deger is not null))
                if (BordroParametreDenetimi.Hata(BordroParametreAlanlari.Bul(s.Anahtar)!, s.Deger!.Value, son, kaynak.Bul(yil - 1)) is { } h)
                    throw new BordroParametreHatasi(400, h, s.Anahtar);

            var simdi = saat.GetUtcNow().UtcDateTime;
            foreach (var s in satirlar)
            {
                var dayanak = string.IsNullOrWhiteSpace(s.Dayanak) ? null : s.Dayanak.Trim();
                var k = kayitlar.GetValueOrDefault(s.Anahtar);
                var eski = k?.Deger;
                var degerDegisti = eski != s.Deger;
                var durum = YeniDurum(k, s);
                var durumDegisti = (k?.Durum ?? BordroDegerDurumu.Yeni) != durum;
                if (!degerDegisti && !durumDegisti && k?.Dayanak == dayanak) continue;
                if (k is null && s.Deger is null) throw new BordroParametreHatasi(400, $"{AlanBul(s.Anahtar).Ad}: dayanak için önce değeri girin.", s.Anahtar);

                if (k is null)
                    db.BordroParametreDegerleri.Add(k = new() { Yil = yil, GecerliAy = TaslakAy, Anahtar = s.Anahtar });
                // Durum da bir iddiadır ("kesin" ya da "geçici"): değişince yeniden doğrulanır.
                if (degerDegisti || durumDegisti)
                {
                    k.Deger = s.Deger;
                    k.Durum = durum;
                    k.Giren = kisi;
                    k.GirisZamani = simdi;
                    k.Dogrulayan = null;
                    k.DogrulamaZamani = null;
                }
                k.Dayanak = dayanak;
                k.Surum++;
                GecmisEkle(k, !degerDegisti ? durumDegisti ? BordroParametreIslemi.DurumDegisti : BordroParametreIslemi.DayanakDegisti
                    : s.Deger is null ? BordroParametreIslemi.Silindi
                    : eski is null ? BordroParametreIslemi.Girildi : BordroParametreIslemi.Degisti, eski, kisi, simdi);
            }
            await YazAsync(ct);
            return await GetirAsync(yil, kisi, ct);
        }

        public async Task<BordroParametreDto> DogrulaAsync(int yil, BordroDogrulaDto dto, string kisi, CancellationToken ct = default)
        {
            YazilabilirMi(yil);
            var alan = AlanBul(dto.Anahtar);
            var k = await db.BordroParametreDegerleri.SingleOrDefaultAsync(x => x.Yil == yil && x.GecerliAy == TaslakAy && x.Anahtar == dto.Anahtar, ct);
            SurumDenetle(alan, k, dto.Surum);
            if (k?.Deger is null) throw new BordroParametreHatasi(400, $"{alan.Ad}: girilmemiş değer doğrulanamaz.", alan.Anahtar);

            if (dto.Dogrulandi)
            {
                if (k.Giren == kisi) throw new BordroParametreHatasi(403, $"{alan.Ad}: kendi girdiğiniz değeri siz doğrulayamazsınız.", alan.Anahtar);
                if (k.Dogrulayan is not null) return await GetirAsync(yil, kisi, ct);
                k.Dogrulayan = kisi;
                k.DogrulamaZamani = saat.GetUtcNow().UtcDateTime;
            }
            else
            {
                if (k.Dogrulayan is null) return await GetirAsync(yil, kisi, ct);
                if (k.Dogrulayan != kisi) throw new BordroParametreHatasi(403, $"{alan.Ad}: doğrulamayı yalnız yapan kişi kaldırabilir.", alan.Anahtar);
                k.Dogrulayan = null;
                k.DogrulamaZamani = null;
            }
            k.Surum++;
            GecmisEkle(k, dto.Dogrulandi ? BordroParametreIslemi.Dogrulandi : BordroParametreIslemi.DogrulamaKalkti, k.Deger, kisi, saat.GetUtcNow().UtcDateTime);
            await YazAsync(ct);
            return await GetirAsync(yil, kisi, ct);
        }

        private void YazilabilirMi(int yil)
        {
            if (kaynak.Bul(yil) is not null) throw new BordroParametreHatasi(403, $"{yil} değerleri salt okunur.");
            if (yil != TaslakYil) throw new BordroParametreHatasi(404, $"{yil} yılı için değer girilemez.");
        }

        private static BordroParametreAlani AlanBul(string? anahtar) =>
            BordroParametreAlanlari.Bul(anahtar) ?? throw new BordroParametreHatasi(400, "Tanınmayan değer.");

        private static void SurumDenetle(BordroParametreAlani alan, BordroParametreDegeri? k, int surum)
        {
            if ((k?.Surum ?? 0) != surum) throw Cakisma($"{alan.Ad} siz ekrandayken değişti.", alan.Anahtar);
        }

        private static BordroDegerDurumu YeniDurum(BordroParametreDegeri? k, BordroKaydetSatirDto s) =>
            s.Deger is null ? BordroDegerDurumu.Yeni
            : s.Durum ?? (k is not null && k.Deger == s.Deger ? k.Durum : BordroDegerDurumu.Yeni);

        /// <summary>Önceki yılla sürdürme ve süresi biten kural denetimi; ekranın düğmelerine güvenilmez.</summary>
        private void DurumDenetle(BordroParametreAlani alan, BordroParametreDegeri? k, BordroKaydetSatirDto s, int yil)
        {
            if (s.Deger is null) return;
            if (s.Durum is { } istenen && !Enum.IsDefined(istenen)) throw new BordroParametreHatasi(400, $"{alan.Ad}: durum tanınmadı.", alan.Anahtar);
            if (YeniDurum(k, s) != BordroDegerDurumu.Yeni)
            {
                if (kaynak.Bul(yil - 1)?.Bul(alan.Anahtar) != s.Deger)
                    throw new BordroParametreHatasi(400, $"{alan.Ad}: {yil - 1} değeriyle aynı değil, \"{yil - 1} ile devam\" olarak kaydedilemez.", alan.Anahtar);
                if (k is { Deger: not null, Durum: BordroDegerDurumu.Yeni } && k.Deger != s.Deger)
                    throw new BordroParametreHatasi(400, $"{alan.Ad}: elle girilmiş değerin yerine {yil - 1} değeri yazılmaz. Önce değeri boşaltıp kaydedin.", alan.Anahtar);
            }
            if (alan.SuresiBitti(yil) && string.IsNullOrWhiteSpace(s.Dayanak))
                throw new BordroParametreHatasi(400, $"{alan.Ad}: süresi bitti, yeni dayanak gerekir ({alan.Bitis}).", alan.Anahtar);
        }

        private static BordroParametreHatasi Cakisma(string on, string? anahtar = null) =>
            new(409, $"{on} Hiçbir şey kaydedilmedi; güncel değerleri yükleyip yeniden deneyin.", anahtar);

        private void GecmisEkle(BordroParametreDegeri k, BordroParametreIslemi islem, decimal? eski, string kisi, DateTime zaman) =>
            db.BordroParametreGecmisi.Add(new()
            {
                Yil = k.Yil, GecerliAy = k.GecerliAy, Anahtar = k.Anahtar, Islem = islem, Eski = eski, Yeni = k.Deger, Durum = k.Durum,
                Dayanak = k.Dayanak, Kisi = kisi, Zaman = zaman
            });

        private async Task YazAsync(CancellationToken ct)
        {
            try { await db.SaveChangesAsync(ct); }
            // Sürüm okunduktan sonra başkası yazdı ya da aynı değeri ilk kez iki kişi girdi (benzersiz dizin).
            catch (DbUpdateConcurrencyException) { throw Cakisma("Değerler aynı anda başka biri tarafından değiştirildi."); }
            catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
            {
                throw Cakisma("Değerler aynı anda başka biri tarafından girildi.");
            }
        }
    }

    /// <summary>Girilen değerin biçim ve mantık denetimi. İlk hatayı döner.</summary>
    public static class BordroParametreDenetimi
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public static string? Hata(BordroParametreAlani a, decimal v, IReadOnlyDictionary<string, decimal> son, BordroParametreSeti? onceki)
        {
            if (v < 0) return $"{a.Ad}: eksi değer olamaz.";
            var basamak = a.Birim == BordroParametreBirimi.Tutar ? 2 : 4;
            if (Math.Round(v, basamak) != v) return $"{a.Ad}: virgülden sonra en çok {basamak} hane yazılabilir.";

            switch (a.Birim)
            {
                case BordroParametreBirimi.VarYok when v is not (0m or 1m): return $"{a.Ad}: Var ya da Yok seçin.";
                case BordroParametreBirimi.Ay when v != Math.Truncate(v) || v is < 1 or > 12: return $"{a.Ad}: ay 1 ile 12 arasında olmalı.";
                case BordroParametreBirimi.Oran or BordroParametreBirimi.Puan when v > 100: return $"{a.Ad}: 100'ü aşamaz.";
                case BordroParametreBirimi.Kat when v is 0 or > 100: return $"{a.Ad}: 0'dan büyük, en çok 100 olmalı.";
                case BordroParametreBirimi.Tutar when v > 1_000_000_000m: return $"{a.Ad}: tutar çok büyük.";
            }
            if (v == 0 && (a.Anahtar is "au" or "bey" || DilimSinirlari.Any(g => g.Contains(a.Anahtar)))) return $"{a.Ad}: sıfır olamaz.";

            // Kayan virgül, unutulan sıfır: 0,14 ya da 429.660. Kanunla sıfırlanan değer (0) serbest.
            if (a.Birim is BordroParametreBirimi.Tutar or BordroParametreBirimi.Oran && v > 0
                && onceki?.Bul(a.Anahtar) is > 0m and var o && (v > o * 10 || v < o / 10))
                return $"{a.Ad}: {Yaz(v)}, {onceki.Yil} değerinin ({Yaz(o)}) 10 katından uzak. Virgülü ve sıfırları kontrol edin.";

            foreach (var g in DilimSinirlari.Where(g => g.Contains(a.Anahtar)))
                if (!Artiyor(g, son)) return $"{a.Ad}: dilim sınırları küçükten büyüğe gitmeli.";
            foreach (var g in DilimOranlari.Where(g => g.Contains(a.Anahtar)))
                if (!Artiyor(g, son)) return $"{a.Ad}: dilim oranları küçükten büyüğe gitmeli.";
            if (a.Anahtar is "turB" or "turS" && son.TryGetValue("turB", out var b) && son.TryGetValue("turS", out var s) && b > s)
                return "Turizm desteğinin son ayı ilk aydan önce olamaz.";
            return null;
        }

        private static readonly string[][] DilimSinirlari = { new[] { "d1", "d2", "d3", "d4" }, new[] { "x1", "x2", "x3", "x4" } };
        private static readonly string[][] DilimOranlari = { new[] { "o1", "o2", "o3", "o4", "o5" }, new[] { "w1", "w2", "w3", "w4", "w5" } };

        private static bool Artiyor(string[] anahtarlar, IReadOnlyDictionary<string, decimal> son)
        {
            var dolu = anahtarlar.Where(son.ContainsKey).Select(k => son[k]).ToList();
            return dolu.Zip(dolu.Skip(1)).All(x => x.First < x.Second);
        }

        private static string Yaz(decimal v) => v.ToString("#,##0.####", Tr);
    }
}
