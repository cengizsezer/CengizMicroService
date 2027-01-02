using System.Security.Claims;
using CatalogService.Api.Features.Declarations.Entities;
using CatalogService.Api.Features.Declarations.Services;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Api.Features.BeyannameIndirme
{
    /// <param name="Engel">Doluysa bu beyanname bağlanmaz; hiçbir şey yazılmaz.</param>
    public record TakipIslemi(List<Guid> BelgeIdler, string Firma, string Donem, string Tur, DateTime Yukleme, string? Engel, List<TakipHedefi> Hedefler);
    /// <param name="TutarBos">Tutar yoksa yerine yazılacak metin.</param>
    public record TakipHedefi(string Sutun, string Yapilacak, decimal? Tutar, DateOnly? Vade, string? TutarBos, string? Aciklama, List<string> Uyarilar);
    /// <param name="Kalan">Tek seferde bakılabilenden fazlası varsa geriye kalan beyanname sayısı.</param>
    public record TakipRaporu(List<TakipIslemi> Islemler, int Kalan);
    public record TakipIstegi(List<Guid> BelgeIdler);

    /// <summary>
    /// İndirilen belgeleri Beyanname Takip kayıtlarına bağlar. Önizleme ile yazma aynı koddur: önizleme değişiklikleri
    /// bellekte yapar, raporu alır ve kaydetmeden atar.
    ///
    /// Elle girilmiş tutar ve vade, ödenmiş kaydın tutarı, not ve ödeme durumu değiştirilmez; fark <see cref="GibOzeti.Uyarilar"/>
    /// ile gösterilir. Birim beyannamedir (bir GİB satırı = beyanname + tahakkuk).
    /// </summary>
    public class TakipBaglayici
    {
        /// <summary>Tek seferde okunan beyanname; her biri bir PDF açar.</summary>
        public const int EnFazlaBeyan = 300;
        private const string Muhtasar = "0003", Sgk = "4101";

        /// <summary>
        /// Takip kaydında tekil indeks yok (elle çift kayıt serbest); aynı hücreye iki kayıt açılmasını bu kilit önler.
        /// CatalogService tek örnek çalışır.
        /// </summary>
        private static readonly SemaphoreSlim Kilit = new(1, 1);

        private readonly CatalogContext _db;
        private readonly BeyannameFirmaErisimi _erisim;
        private readonly TimeProvider _saat;

        public TakipBaglayici(CatalogContext db, BeyannameFirmaErisimi erisim, TimeProvider saat) => (_db, _erisim, _saat) = (db, erisim, saat);

        /// <summary>GİB'in tür yazısından vergi kodu (programdaki BelgeAdi.Tur ile aynı yazımlar). Tanınmayan tür null.</summary>
        public static string? AnaKod(string tur) => BeyannameTuruEsleyici.Normalize(tur).Replace(" ", "") switch
        {
            "KDV1" => "0015",
            "KDV2" => "4017",
            "MUHSGK" => Muhtasar,
            GibOzeti.Sgk => Sgk,
            "DAMGA" or "DAMGAVERGISI" => "0040",
            "KGECICI" or "GECICI" or "GECICIVERGI" or "KURUMGECICI" or "KURUMGECICIVERGI" => "0033",
            "KURUMLAR" or "KURUMLARVERGISI" => "0010",
            _ => null
        };

        /// <summary>Yeni yüklenen belge; erişim denetimi program ucunda yapılmıştır.</summary>
        public Task<TakipRaporu> IsleAsync(IReadOnlyCollection<Guid> belgeIdler, CancellationToken ct) => Calistir(belgeIdler, null, true, ct);

        /// <summary>Takip'e bağlanmamış bütün belgeler için ne yapılacağını söyler, yazmaz.</summary>
        public async Task<TakipRaporu> OnizleAsync(ClaimsPrincipal k, CancellationToken ct)
        {
            var firmalar = await Firmalar(k, ct);
            var idler = await _db.IndirilenBelgeler.Where(b => firmalar.Contains(b.FirmaId) && !_db.TakipBelgeleri.Any(t => t.BelgeId == b.Id)).Select(b => b.Id).ToListAsync(ct);
            return await Calistir(idler, firmalar, false, ct);
        }

        /// <summary>Önizlemede onaylanan belgeleri işler. Arada bağlanmış olan belge ikinci kez bağlanmaz.</summary>
        public async Task<TakipRaporu> UygulaAsync(ClaimsPrincipal k, List<Guid>? belgeIdler, CancellationToken ct)
        {
            var firmalar = await Firmalar(k, ct);
            var idler = (belgeIdler ?? new()).Distinct().ToList();
            if (idler.Count is 0 or > EnFazlaBeyan * 2) throw new IndirmeKuralHatasi($"1 ile {EnFazlaBeyan * 2} arasında belge seçin.");
            return await Calistir(idler, firmalar, true, ct);
        }

        private async Task<HashSet<int>> Firmalar(ClaimsPrincipal k, CancellationToken ct)
        {
            if (!_erisim.Gorebilir(k)) throw new IndirmeKuralHatasi("Yetkiniz yok.", 403);
            return (await _erisim.Firmalar(_db, k).Select(f => f.Id).ToListAsync(ct)).ToHashSet();
        }

        private async Task<TakipRaporu> Calistir(IReadOnlyCollection<Guid> belgeIdler, HashSet<int>? firmaSiniri, bool yaz, CancellationToken ct)
        {
            await Kilit.WaitAsync(ct);
            try
            {
                var rapor = await Hazirla(belgeIdler, firmaSiniri, ct);
                if (yaz) await _db.SaveChangesAsync(ct);
                return rapor;
            }
            finally
            {
                _db.ChangeTracker.Clear();
                Kilit.Release();
            }
        }

        private sealed record Beyan(IndirilenBelge Ornek, string Sube, List<IndirilenBelge> Belgeler);

        private async Task<TakipRaporu> Hazirla(IReadOnlyCollection<Guid> belgeIdler, HashSet<int>? firmaSiniri, CancellationToken ct)
        {
            var istenen = belgeIdler.ToHashSet();
            var secilen = await _db.IndirilenBelgeler.Where(b => istenen.Contains(b.Id)).ToListAsync(ct);
            if (firmaSiniri is not null && secilen.Any(b => !firmaSiniri.Contains(b.FirmaId))) throw new IndirmeKuralHatasi("Belge bulunamadı.", 404);
            var firmaIdler = secilen.Select(b => b.FirmaId).Distinct().ToList();
            var donemler = secilen.Select(b => b.Donem).Distinct().ToList();

            // Beyannamenin öbür yarısı daha önce bağlanmış olabilir; ikisi birlikte değerlendirilir.
            var beyanlar = (await _db.IndirilenBelgeler.Where(b => firmaIdler.Contains(b.FirmaId) && donemler.Contains(b.Donem)).ToListAsync(ct))
                .GroupBy(b => (b.FirmaId, GibOzeti.Parcala(b).Beyan))
                .Where(g => g.Any(b => istenen.Contains(b.Id)))
                .Select(g => new Beyan(g.First(), GibOzeti.Parcala(g.First()).Sube, g.ToList()))
                .OrderBy(b => b.Ornek.YuklemeZamani).ThenBy(b => b.Ornek.FirmaId)   // düzeltme öncekinden sonra işlensin
                .ToList();
            var kalan = Math.Max(0, beyanlar.Count - EnFazlaBeyan);
            beyanlar = beyanlar.Take(EnFazlaBeyan).ToList();

            var firmalar = await _db.Firmalar.AsNoTracking().Where(f => firmaIdler.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct);
            var turler = await _db.BeyannameTurleri.AsNoTracking().OrderBy(t => t.Sira).ThenBy(t => t.Id).ToListAsync(ct);
            var yillar = donemler.Select(d => int.Parse(d[..4])).Distinct().ToList();
            var kayitlar = await _db.Declarations.Where(d => d.FirmaId != null && firmaIdler.Contains(d.FirmaId.Value) && yillar.Contains(d.Year)).ToListAsync(ct);
            var kayitIdler = kayitlar.Select(d => d.Id).ToList();
            var bagliOlanlar = await _db.TakipBelgeleri.Include(t => t.Belge).Where(t => kayitIdler.Contains(t.DeclarationId)).ToListAsync(ct);
            var baglar = kayitlar.ToDictionary(d => d, d => bagliOlanlar.Where(t => t.DeclarationId == d.Id).ToList());

            var islemler = new List<TakipIslemi>();
            foreach (var b in beyanlar) islemler.Add(await Bagla(b, firmalar.GetValueOrDefault(b.Ornek.FirmaId), turler, baglar, ct));
            return new(islemler, kalan);
        }

        private async Task<TakipIslemi> Bagla(Beyan b, Firma? firma, List<BeyannameTuru> turler, Dictionary<Declaration, List<TakipBelgesi>> baglar, CancellationToken ct)
        {
            var (tur, donem) = (b.Ornek.Tur, b.Ornek.Donem);
            TakipIslemi Sonuc(string? engel, List<TakipHedefi>? hedefler = null) =>
                new(b.Belgeler.Select(x => x.Id).ToList(), firma is null ? $"Firma {b.Ornek.FirmaId}" : BeyannameFirmasi.AdOf(firma.KisaAd, firma.Unvan), donem, tur, b.Ornek.YuklemeZamani, engel, hedefler ?? new());

            if (firma is null) return Sonuc("Firma bulunamadı.");
            if (AnaKod(tur) is not { } anaKod) return Sonuc("Bu beyanname türünün Takip'te sütunu yok.");

            var fisBelgesi = tur == GibOzeti.Sgk ? null : b.Belgeler.FirstOrDefault(x => x.Tahakkuk);   // SGK fişleri aşağıda tek tek okunur
            var fis = fisBelgesi is null ? null : TahakkukOkuyucu.Oku(await Pdf(fisBelgesi.Id, ct));
            if (fis?.Vkn is { } vkn && vkn != firma.VergiKimlikNo?.Trim()) return Sonuc("Tahakkuktaki VKN firmanınkiyle aynı değil.");
            if (fis?.Donem is { } d && d != donem) return Sonuc("Tahakkuktaki dönem belgenin dönemiyle aynı değil.");

            BeyannameTuru? Sutun(string kod) => turler.FirstOrDefault(t => t.Aktif && t.Kod?.Trim() == kod);
            var (yil, ay) = (int.Parse(donem[..4]), int.Parse(donem[5..]));
            string? KayitKodu(Declaration x) => BeyannameTuruEsleyici.Esle(turler, x.DeclarationType)?.Kod?.Trim();
            var hucreler = baglar.Keys.Where(x => x.FirmaId == firma.Id && x.Year == yil && x.Month == ay).ToList();

            // Fişin her satırı tek bir hücreye gider: kendi sütunu (ya da kaydı) olan kod oraya, geri kalanı ana kodun hücresine.
            // Böylece hücrelerin toplamı fişin ödenecek toplamıdır ve hiçbir kod iki kez sayılmaz.
            // 4101 sütunu yalnız SGK'nın kendi fişlerinden dolar; MUHSGK fişindeki 4101 satırı hiçbir hücreye eklenmez (§160).
            var satirlar = fis?.Satirlar ?? Array.Empty<TahakkukSatiri>();
            bool KaydiVar(string kod) => hucreler.Any(x => KayitKodu(x) == kod);
            var kodlar = satirlar.Select(s => s.Kod).Where(k => k != Sgk && (Sutun(k) is not null || KaydiVar(k))).ToList();
            // Önceki beyannamenin bağlı olduğu sütun düzeltmede yoksa da yeni beyanname onu geçersiz kılar.
            kodlar.AddRange(hucreler.Where(x => baglar[x].Any(t => t.Belge!.Tur == tur && GibOzeti.Parcala(t.Belge).Sube == b.Sube)).Select(KayitKodu).OfType<string>());
            bool Ayri(string kod) => kod != anaKod && (kodlar.Contains(kod) || kod == Sgk);
            // MUHSGK fişinde 0003 yoksa ve ona düşen başka tutar da yoksa boş 0003 kaydı açılmaz.
            if (anaKod != Muhtasar || kodlar.Count == 0 || satirlar.Any(s => s.Odenecek != 0 && !Ayri(s.Kod))) kodlar.Insert(0, anaKod);
            kodlar = kodlar.Distinct().ToList();

            // Önce bütün hedefler belirlenir: biri engelliyse hiçbiri yazılmaz.
            var hedefler = new List<(string Kod, BeyannameTuru Tur, Declaration? Kayit)>();
            foreach (var kod in kodlar)
            {
                var adaylar = hucreler.Where(x => KayitKodu(x) == kod).ToList();
                var bagli = adaylar.Where(x => baglar[x].Count > 0).ToList();
                if (bagli.Count > 0) adaylar = bagli;
                if (adaylar.Count > 1) return Sonuc($"Bu dönemde {kod} için {adaylar.Count} kayıt var; hangisine bağlanacağı belli değil.");
                var sutun = Sutun(kod) ?? (adaylar.Count == 1 ? turler.First(t => t.Kod?.Trim() == kod) : null);
                if (sutun is null) return Sonuc($"{kod} sütunu Tanımlar'da yok ya da kapalı.");
                if (adaylar.Count == 0 && !firma.Aktif) return Sonuc("Firma pasif; yeni kayıt açılmaz.");
                hedefler.Add((kod, sutun, adaylar.FirstOrDefault()));
            }

            var rapor = new List<TakipHedefi>();
            foreach (var (kod, sutun, var_) in hedefler)
            {
                var kayit = var_ ?? new Declaration
                {
                    TenantNo = string.Empty, CompanyName = BeyannameFirmasi.AdOf(firma.KisaAd, firma.Unvan), FirmaId = firma.Id, DeclarationType = sutun.Deger, Year = yil, Month = ay,
                    DueDate = Declaration.BosVade, TutarKaynagi = AlanKaynagi.Bos, VadeKaynagi = AlanKaynagi.Bos
                };
                if (var_ is null) { _db.Declarations.Add(kayit); baglar[kayit] = new(); }
                var liste = baglar[kayit];
                var oncekiVar = liste.Any(t => t.Belge!.Tur == tur && GibOzeti.Parcala(t.Belge) is var p && p.Sube == b.Sube && p.Beyan != GibOzeti.Parcala(b.Ornek).Beyan);

                // Programın notu sonradan değişebilir ("kontrol edin" kalkar): bağlı SGK fişi de yeniden okunur.
                if (tur == GibOzeti.Sgk)
                    foreach (var bagli in liste.Where(t => b.Belgeler.Any(x => x.Id == t.BelgeId)).ToList()) SgkYaz(bagli, await Pdf(bagli.BelgeId, ct));
                foreach (var belge in b.Belgeler.Where(x => liste.All(t => t.BelgeId != x.Id)))
                {
                    var bag = new TakipBelgesi { Declaration = kayit, BelgeId = belge.Id, Belge = belge, EklenmeZamani = _saat.GetUtcNow().UtcDateTime };
                    if (tur == GibOzeti.Sgk) SgkYaz(bag, await Pdf(belge.Id, ct));
                    else if (belge.Tahakkuk) FisiYaz(bag, fis!, kod, kod == anaKod ? s => !Ayri(s.Kod) : s => s.Kod == kod, kodGerekli: kod != Muhtasar);
                    _db.TakipBelgeleri.Add(bag);
                    if (!liste.Contains(bag)) liste.Add(bag);
                }

                var g = GibOzeti.Hesapla(liste)!;
                Guncelle(kayit, g);
                rapor.Add(new($"{sutun.Kod} {sutun.Ad}",
                    (var_ is null ? "Yeni kayıt" : "Var olan kayda bağlanır") + (oncekiVar ? "; düzeltme, son yüklenen geçerli olur" : ""),
                    kayit.TutarKaynagi == AlanKaynagi.Bos ? null : kayit.Amount,
                    kayit.VadeKaynagi == AlanKaynagi.Bos ? null : DateOnly.FromDateTime(kayit.DueDate),
                    kayit.TutarKaynagi == AlanKaynagi.Bos ? g.BosNedeni : null, g.Aciklama, GibOzeti.Uyarilar(kayit, g)));
            }
            return Sonuc(null, rapor);
        }

        /// <param name="buHucrenin">Fişin bu hücreye düşen satırları.</param>
        /// <param name="kodGerekli">Hücrenin kendi kodu fişte yoksa tutar yazılmaz: fiş başka bir beyannamenin olabilir.</param>
        private static void FisiYaz(TakipBelgesi bag, TahakkukFisi fis, string kod, Func<TahakkukSatiri, bool> buHucrenin, bool kodGerekli)
        {
            static string Dokum(IEnumerable<TahakkukSatiri> x) => string.Join(" + ", x.Select(s => $"{s.Kod} ({s.Ad}) {GibOzeti.Para(s.Odenecek)}"));
            var satirlar = fis.Satirlar.Where(buHucrenin).ToList();
            string metin;
            if (fis.Neden is { } n) metin = $"Tahakkuktan tutar alınmadı: {n}.";
            else if (satirlar.Count == 0 || (kodGerekli && satirlar.All(s => s.Kod != kod))) metin = $"Tahakkukta {kod} satırı yok.";
            else
            {
                (bag.Tutar, bag.Vade) = (satirlar.Sum(s => s.Odenecek), satirlar.Min(s => s.Vade));
                var kalan = fis.Satirlar.Where(s => !buHucrenin(s) && s.Kod != Sgk).ToList();
                var sgk = fis.Satirlar.Where(s => s.Kod == Sgk).ToList();
                metin = $"Tahakkuk: {Dokum(satirlar)}." + (kalan.Count == 0 ? "" : $" Ayrı hücrede: {Dokum(kalan)}.") + (sgk.Count == 0 ? "" : $" Eklenmedi, SGK sütununa ait: {Dokum(sgk)}.");
            }
            bag.Aciklama = metin.Length > 300 ? metin[..299] + "…" : metin;
        }

        private Task<byte[]> Pdf(Guid belgeId, CancellationToken ct) => _db.BelgeIcerikleri.AsNoTracking().Where(x => x.BelgeId == belgeId).Select(x => x.Pdf).SingleAsync(ct);

        private static void SgkYaz(TakipBelgesi bag, byte[] pdf)
        {
            var (no, toplam) = GibOzeti.SgkNo(bag.Belge!);
            var ad = toplam > 1 ? $"SGK fişi {no}/{toplam}" : "SGK fişi";
            if (GibOzeti.SgkKontrol(bag.Belge!)) { (bag.Tutar, bag.Vade, bag.Aciklama) = (null, null, $"{ad}: {bag.Belge!.Not}; tutarı alınmadı."); return; }
            var fis = SgkFisOkuyucu.Oku(pdf);
            (bag.Tutar, bag.Vade) = (fis.Tutar, fis.Vade);
            bag.Aciklama = fis.Tutar is { } t ? $"{ad}: {GibOzeti.Para(t)}." : $"{ad}: tutar alınmadı, {fis.Neden}.";
        }

        private static void Guncelle(Declaration d, GibDurumu g)
        {
            if (d.DeclarationStatus < DeclarationStatus.Approved) d.DeclarationStatus = DeclarationStatus.Approved;
            bool Yazilir(AlanKaynagi k) => k == AlanKaynagi.Bos || (k == AlanKaynagi.Gib && d.PaymentStatus != PaymentStatus.Paid);
            if (Yazilir(d.TutarKaynagi)) (d.Amount, d.TutarKaynagi) = g.Tutar is { } t ? (t, AlanKaynagi.Gib) : (0m, AlanKaynagi.Bos);
            if (Yazilir(d.VadeKaynagi)) (d.DueDate, d.VadeKaynagi) = g.Vade is { } v ? (v.ToDateTime(TimeOnly.MinValue), AlanKaynagi.Gib) : (Declaration.BosVade, AlanKaynagi.Bos);
        }
    }
}
