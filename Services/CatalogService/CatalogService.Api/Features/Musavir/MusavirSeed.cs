using System.Text.Json;
using System.Text.Json.Serialization;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.Musavir
{
    /// <summary>
    /// Başlangıç verisi: <c>Infrastructure/Setup/SeedFiles/musavir-hadleri.json</c>. Her açılışta yalnız OLMAYAN kaydı
    /// ekler (kodla, değerde kalem + yılla bakar); var olana hiç dokunmaz, sayfadan düzeltilen tutar ve metin ezilmez.
    /// </summary>
    public static class MusavirSeed
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

        public static async Task SeedVeLoglaAsync(CatalogContext db, string icerikKoku, ILogger logger, CancellationToken ct = default)
        {
            var n = await SeedAsync(db, Oku(icerikKoku), ct);
            if (n > 0) logger.LogInformation("Müşavir: {Adet} başlangıç kaydı eklendi.", n);
        }

        public static Kok Oku(string icerikKoku) => JsonSerializer.Deserialize<Kok>(
            File.ReadAllText(Path.Combine(icerikKoku, "Infrastructure", "Setup", "SeedFiles", "musavir-hadleri.json")), Json)!;

        public static async Task<int> SeedAsync(CatalogContext db, Kok kok, CancellationToken ct = default)
        {
            var yillar = await db.MusavirYillari.Select(y => y.Yil).ToListAsync(ct);
            db.MusavirYillari.AddRange(kok.Yillar.Where(y => !yillar.Contains(y.Yil))
                .Select(y => new MusavirYil { Yil = y.Yil, YenidenDegerleme = y.YenidenDegerleme }));

            var bolumler = await db.MusavirBolumleri.ToDictionaryAsync(b => b.Kod, ct);
            for (var i = 0; i < kok.Bolumler.Count; i++)
            {
                var b = kok.Bolumler[i];
                if (bolumler.ContainsKey(b.Kod)) continue;
                db.MusavirBolumleri.Add(bolumler[b.Kod] = new() { Kod = b.Kod, Ad = b.Ad, Sira = i + 1, YenidenDegerleme = b.YenidenDegerleme });
            }

            var belgeler = await db.MusavirBelgeleri.ToDictionaryAsync(b => b.Kod, ct);
            for (var i = 0; i < kok.Belgeler.Count; i++)
            {
                var b = kok.Belgeler[i];
                if (belgeler.ContainsKey(b.Kod)) continue;
                db.MusavirBelgeleri.Add(belgeler[b.Kod] = new()
                {
                    Kod = b.Kod, Bolum = bolumler[b.Bolum], Yil = b.Yil, Sira = i + 1, Ad = b.Ad, ResmiGazete = b.ResmiGazete,
                    Yururluk = b.Yururluk, Adres = b.Adres, OncekiKarsilik = b.OncekiKarsilik
                });
            }

            var kartlar = await db.MusavirKartlari.ToDictionaryAsync(k => k.Kod, ct);
            var kalemler = await db.MusavirKalemleri.ToDictionaryAsync(k => k.Kod, ct);
            var icerikler = (await db.MusavirIcerikleri.Select(x => new { x.Kart!.Kod, x.Yil }).ToListAsync(ct)).Select(x => (x.Kod, x.Yil)).ToHashSet();
            var degerler = (await db.MusavirDegerleri.Select(x => new { x.Kalem!.Kod, x.Yil }).ToListAsync(ct)).Select(x => (x.Kod, x.Yil)).ToHashSet();

            foreach (var (bolum, liste) in kok.Bolumler.Select(b => ((string?)b.Kod, b.Kartlar)).Prepend((null, kok.GenelKartlar)))
                for (var i = 0; i < liste.Count; i++)
                {
                    var k = liste[i];
                    if (!kartlar.TryGetValue(k.Kod, out var kart))
                        db.MusavirKartlari.Add(kart = kartlar[k.Kod] = new()
                        {
                            Kod = k.Kod, Bolum = bolum is null ? null : bolumler[bolum], Baslik = k.Baslik, Sira = i + 1,
                            Genis = k.Genis, IlkYil = k.IlkYil, Tur = k.Tur
                        });

                    foreach (var (yil, metin) in k.Icerik ?? new())
                        if (!icerikler.Contains((k.Kod, yil)))
                            db.MusavirIcerikleri.Add(new() { Kart = kart, Yil = yil, Metin = metin });

                    for (var j = 0; j < (k.Kalemler?.Count ?? 0); j++)
                    {
                        var s = k.Kalemler![j];
                        if (!kalemler.TryGetValue(s.Kod, out var kalem))
                            db.MusavirKalemleri.Add(kalem = kalemler[s.Kod] = new()
                            {
                                Kod = s.Kod, Kart = kart, Ad = s.Ad, Madde = s.Madde, Sira = j + 1, AnaAd = s.AnaAd, AnaSira = s.AnaSira
                            });
                        foreach (var (yil, d) in s.Degerler)
                            if (!degerler.Contains((s.Kod, yil)))
                                db.MusavirDegerleri.Add(new()
                                {
                                    Kalem = kalem, Yil = yil, Sayi = d.Sayi, Metin = d.Metin, Durum = d.Durum,
                                    Belge = d.Belge is null ? null : belgeler[d.Belge]
                                });
                    }
                }

            return db.ChangeTracker.HasChanges() ? await db.SaveChangesAsync(ct) : 0;
        }

        public sealed record Kok(List<YilS> Yillar, List<BelgeS> Belgeler, List<KartS> GenelKartlar, List<BolumS> Bolumler);
        public sealed record YilS(int Yil, decimal? YenidenDegerleme);
        public sealed record BelgeS(string Kod, string Bolum, int Yil, string Ad, string? ResmiGazete, string? Yururluk, string Adres, string? OncekiKarsilik);
        public sealed record BolumS(string Kod, string Ad, bool YenidenDegerleme, List<KartS> Kartlar);
        public sealed record KartS(string Kod, string Baslik, bool Genis, int? IlkYil, MusavirKartTuru Tur, Dictionary<int, string>? Icerik, List<KalemS>? Kalemler);
        public sealed record KalemS(string Kod, string Ad, string Madde, string? AnaAd, int? AnaSira, Dictionary<int, DegerS> Degerler);
        public sealed record DegerS(decimal? Sayi, string? Metin, MusavirDurum? Durum, string? Belge);
    }
}
