using CatalogService.Api.Features.KapanisKontrol.Domain;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.KapanisKontrol
{
    /// <summary>
    /// Aylık Kapanış Kontrolü başlangıç kalemleri. TEK SEFERLİK — kalem tablosu boşsa yazar ve
    /// genel kalemleri o anki AKTİF firmaların hepsine atar; bir kalem bile varsa dokunmaz
    /// (pasife alınan ya da atamadan çıkarılan kalem geri gelmez).
    /// </summary>
    public static class KapanisKontrolSeed
    {
        public static readonly (string Ad, string? HesapKodu, string KisaAd, KontrolGrubu Grup, int AyMaskesi)[] Kalemler =
        {
            ("Bankalar",                     "102",       "102", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),
            ("Verilecek Çekler",             "103",       "103", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),
            ("Gelecek Aylara Ait Giderler",  "180",       "180", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),
            ("Gelir Tahakkukları",           "181",       "181", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),
            ("KDV",                          "191-391",   "KDV", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),
            ("Ödenecek Vergi ve Fonlar",     "360",       "360", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),
            ("Gelecek Aylara Ait Gelirler",  "380",       "380", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),
            ("Gider Tahakkukları",           "381",       "381", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),
            ("Gider Hesapları",              "7xx",       "7xx", KontrolGrubu.HesapKontrolu, KapanisAyMaskesi.Aylik),

            ("Amortisman",                   null,        "AMR", KontrolGrubu.KayitIslemi,   KapanisAyMaskesi.Aylik),
            ("Personel Fişi",                null,        "PRS", KontrolGrubu.KayitIslemi,   KapanisAyMaskesi.Aylik),
            ("Kur Değerleme",                null,        "KUR", KontrolGrubu.KayitIslemi,   KapanisAyMaskesi.Aylik),
            ("Karşılık ve Reeskont",         null,        "RSK", KontrolGrubu.KayitIslemi,   KapanisAyMaskesi.SadeceAralik),

            // Yapılacaklar'daki yasal "geçici vergi beyanı" işiyle karışmasın diye adı "karşılığı".
            ("Geçici vergi karşılığı",       "193 / 371", "GV",  KontrolGrubu.Beyan,         KapanisAyMaskesi.UcAltiDokuz),
        };

        /// <returns>Yazılan kalem sayısı (tablo doluysa 0).</returns>
        public static Task<int> SeedAsync(CatalogContext db, CancellationToken ct = default)
        {
            // Retry stratejisi açık: yazma stratejinin İÇİNDE; yeniden denemede yarım izlenenler atılır.
            var deneme = 0;
            return db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                if (++deneme > 1) db.ChangeTracker.Clear();
                if (await db.KontrolKalemleri.AnyAsync(ct)) return 0;

                var simdi = DateTime.UtcNow;
                var kalemler = Kalemler.Select((k, i) => new KontrolKalemi
                {
                    Ad = k.Ad,
                    HesapKodu = k.HesapKodu,
                    KisaAd = k.KisaAd,
                    Grup = k.Grup,
                    AyMaskesi = k.AyMaskesi,
                    Sira = (i + 1) * 10,
                    Aktif = true,
                    OlusturmaZamani = simdi
                }).ToList();

                var aktifFirmalar = await db.Firmalar.Where(f => f.Aktif).Select(f => f.Id).ToListAsync(ct);

                foreach (var kalem in kalemler)
                {
                    db.KontrolKalemleri.Add(kalem);
                    foreach (var firmaId in aktifFirmalar)
                        db.FirmaKontrolKalemleri.Add(new FirmaKontrolKalemi { FirmaId = firmaId, KontrolKalemi = kalem, AtanmaZamani = simdi });
                }

                await db.SaveChangesAsync(ct);   // tek SaveChanges = tek transaction
                return kalemler.Count;
            });
        }

        public static async Task SeedVeLoglaAsync(CatalogContext db, ILogger logger)
        {
            var yazilan = await SeedAsync(db);
            if (yazilan > 0) logger.LogInformation("Kapanış kontrolü: {Sayi} başlangıç kalemi yazıldı ve aktif firmalara atandı.", yazilan);
            else logger.LogInformation("Kapanış kontrolü: kalem tablosu dolu, seed atlandı.");
        }
    }
}
