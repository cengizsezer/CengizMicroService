using System.Globalization;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using CatalogService.Api.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using static CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.MutabakatMetni;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler
{
    public interface IBeyannameService
    {
        /// <summary>
        /// Dosyaları okuyup önizleme satırlarını verir; <paramref name="kaydet"/> ise seçilenleri saklar.
        /// İki adımda da aynı denetim çalışır: kayıt, önizlemeden gelen tutarlara değil yeniden okunan PDF'e dayanır. PDF saklanmaz.
        /// </summary>
        Task<List<BeyannameSatiriDto>> IsleAsync(IReadOnlyList<(string Ad, byte[] Icerik)> dosyalar, IReadOnlyCollection<BeyannameSecimiDto> secimler, bool kaydet, CancellationToken ct = default);
    }

    public class BeyannameService : IBeyannameService
    {
        private readonly CatalogContext _db;

        /// <summary>PDF → satırlar; testler uydurma metin verebilsin.</summary>
        private readonly Func<byte[], List<string>> _metin;

        public BeyannameService(CatalogContext db) : this(db, PdfMetni.Satirlar) { }

        public BeyannameService(CatalogContext db, Func<byte[], List<string>> metin) => (_db, _metin) = (db, metin);

        private sealed record Satir(BeyannameSatiriDto Dto, BeyannameKunyesi? Beyan, BeyannameSecimiDto Secim);
        private sealed record FirmaOzeti(int Id, string Vkn, string Unvan, string KisaAd, bool Aktif);

        public async Task<List<BeyannameSatiriDto>> IsleAsync(
            IReadOnlyList<(string Ad, byte[] Icerik)> dosyalar, IReadOnlyCollection<BeyannameSecimiDto> secimler, bool kaydet, CancellationToken ct = default)
        {
            var firmalar = await _db.Firmalar.AsNoTracking().Select(f => new FirmaOzeti(f.Id, f.VergiKimlikNo, f.Unvan, f.KisaAd, f.Aktif)).ToListAsync(ct);

            var satirlar = new List<Satir>();
            for (var i = 0; i < dosyalar.Count; i++)
            {
                var secim = secimler.FirstOrDefault(s => s.Sira == i) ?? new BeyannameSecimiDto { Sira = i };
                var dto = new BeyannameSatiriDto { Sira = i, Dosya = KimlikMaskesi.Uygula(Path.GetFileName(dosyalar[i].Ad)) };
                satirlar.Add(new(dto, Oku(dto, dosyalar[i].Icerik), secim));
            }

            foreach (var s in satirlar) FirmaBul(s, firmalar);

            // Firması ve ayı belli, okunabilen satırlar; aynı ay için birden çok belge olabilir.
            foreach (var s in satirlar.Where(s => s is { Beyan: MuhsgkBeyani, Secim.EkBeyan: true, Dto.FirmaId: not null } && s.Dto.Durum is BeyannameDurumu.Hazir))
                (s.Dto.Durum, s.Dto.YerineGecerGerekli, s.Dto.Aciklamalar) = (BeyannameDurumu.EkBeyan, true, ["Ek beyan desteklenmiyor; kaydedilmez. Tutarlar otomatik toplanmaz."]);

            var gruplar = satirlar.Where(s => s.Beyan is not null && s.Dto.FirmaId is not null && s.Dto.Durum is BeyannameDurumu.Hazir or BeyannameDurumu.OnayGerekli)
                .GroupBy(s => (s.Dto.Tur, FirmaId: s.Dto.FirmaId!.Value, Yil: s.Beyan!.Yil!.Value, Ay: s.Beyan.Ay!.Value)).ToList();
            var firmaIdleri = gruplar.Select(g => g.Key.FirmaId).Distinct().ToList();
            var yillar = gruplar.Select(g => g.Key.Yil).Distinct().ToList();
            var kayitlar = await _db.AylikBeyanTutarlari.Where(b => firmaIdleri.Contains(b.FirmaId) && yillar.Contains(b.Yil)).ToListAsync(ct);
            var muhtasarlar = await _db.MuhtasarBeyanlari.Include(b => b.Satirlar).Where(b => firmaIdleri.Contains(b.FirmaId) && yillar.Contains(b.Yil)).ToListAsync(ct);

            foreach (var g in gruplar)
            {
                // Aynı ayın KDV1'i ve MUHSGK'sı birlikte kaydedilebilir; elle satır ikisi için ortaktır, listeye eklenir.
                var anahtar = (g.Key.FirmaId, g.Key.Yil, g.Key.Ay);
                var elle = kayitlar.FirstOrDefault(k => (k.FirmaId, k.Yil, k.Ay) == anahtar);
                IBeyanKaydi kayit = g.Key.Tur == BeyannameTuru.Muhsgk
                    ? new MuhtasarKaydi(_db, anahtar, muhtasarlar.FirstOrDefault(k => (k.FirmaId, k.Yil, k.Ay) == anahtar), elle)
                    : new KdvKaydi(_db, anahtar, elle, kayitlar);
                Karsilastir([.. g], kayit);
                if (satirlar.Any(s => s.Dto.Durum == BeyannameDurumu.EkBeyan && (s.Dto.FirmaId, s.Dto.Yil, s.Dto.Ay) == anahtar) && g.Key.Tur == BeyannameTuru.Muhsgk)
                    foreach (var s in g) s.Dto.Aciklamalar.Add("Bu ay için ek beyan da var; kayıt yalnız bu belgeyi içerir, defter farkı çıkabilir.");
                if (!kaydet) continue;

                var secilen = g.Where(s => s.Secim.Kaydet && s.Dto.Durum is BeyannameDurumu.Hazir or BeyannameDurumu.KayitVar).ToList();
                if (secilen.Count > 1)
                {
                    foreach (var s in secilen) s.Dto.Aciklamalar.Add("Kaydedilmedi: aynı ay için yalnız bir beyanname seçin.");
                    continue;
                }
                if (secilen.Count == 0) continue;

                var (dto, beyan, secim) = secilen[0];
                if (dto.Durum == BeyannameDurumu.KayitVar && secim.UzerineYazDamgasi != dto.Mevcut!.Damga)
                {
                    dto.Aciklamalar.Add(secim.UzerineYazDamgasi is null
                        ? "Kaydedilmedi: üzerine yazma onaylanmadı."
                        : "Kaydedilmedi: kayıt siz bakarken değişti. Yeni tutarları görüp tekrar onaylayın.");
                    continue;
                }

                if (dto.YerineGecerGerekli && !secim.YerineGecer)
                {
                    dto.Aciklamalar.Add("Kaydedilmedi: \"Bu belge öncekinin yerine geçer\" onaylanmadı.");
                    continue;
                }

                kayit.Yaz(beyan!);
                (dto.Durum, dto.Aciklamalar, dto.Mevcut, dto.YerineGecerGerekli, dto.Otekiler) = (BeyannameDurumu.Kaydedildi, [], null, false, []);

                // Aynı ayın öteki belgeleri artık bu kaydın karşısındadır; ilk açıklama gruptaki onay zamanlarıdır, kalır.
                foreach (var o in g.Where(o => o.Dto.Durum is BeyannameDurumu.Hazir or BeyannameDurumu.KayitVar))
                {
                    o.Dto.Aciklamalar = [o.Dto.Aciklamalar[0]];
                    o.Dto.Otekiler = [];
                    o.Dto.Onerilen = o.Beyan!.OnayZamani > kayit.OnayZamani;
                    KayitlaKarsilastir(o, kayit);
                }
            }

            if (kaydet)
            {
                // MUHSGK'nın yerine geçtiği elle tutar satırdaki son bilgiyse satır da kalkar.
                foreach (var k in kayitlar.Where(k => k.Bos)) _db.AylikBeyanTutarlari.Remove(k);
                await _db.SaveChangesAsync(ct);
            }
            return satirlar.Select(s => s.Dto).ToList();
        }

        private BeyannameKunyesi? Oku(BeyannameSatiriDto dto, byte[] icerik)
        {
            BeyannameKunyesi? Red(string neden)
            {
                dto.Durum = BeyannameDurumu.Reddedildi;
                dto.Aciklamalar.Add(neden);
                return null;
            }

            if (icerik.Length == 0) return Red("Dosya boş.");
            List<string> metin;
            try
            {
                metin = _metin(icerik);
            }
            catch (SayfaSiniriAsildiException ex)
            {
                return Red(ex.Message);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Kütüphane bozuk dosyada türlü istisnalar atar. Belge kişisel veri içerebileceği için ayrıntı loglanmaz.
                return Red("PDF açılamadı; dosya bozuk, şifreli ya da PDF değil.");
            }
            if (metin.Count == 0) return Red("PDF'te metin yok (taranmış görüntü olabilir).");

            BeyannameKunyesi? b;
            IReadOnlyList<string> hatalar;
            if (Kdv1Okuyucu.Coz(metin) is { Beyan: { } kdv } k)
            {
                (b, hatalar) = (kdv, k.Hatalar);
                dto.Tur = BeyannameTuru.Kdv1;
                (dto.OncekiDevreden, dto.Indirilecek, dto.SorumluIndirim, dto.ToplamKdv) = (kdv.OncekiDevreden, kdv.Indirilecek, kdv.SorumluIndirim, kdv.Toplam);
                (dto.Odenecek, dto.SonrakiDevreden, dto.Tecil, dto.Iade) = (kdv.Odenecek, kdv.SonrakiDevreden, kdv.Tecil, kdv.Iade);
                (dto.IstisnaTeslim, dto.TeslimBedeli) = (kdv.IstisnaTeslim, kdv.TeslimBedeli);
            }
            else if (MuhsgkOkuyucu.Coz(metin) is { Beyan: { } muh } m)
            {
                (b, hatalar) = (muh, m.Hatalar);
                dto.Tur = BeyannameTuru.Muhsgk;
                dto.DonemTipi = muh.DonemTipi;
                dto.TurKodlari = muh.Satirlar.Select(x => new TurKoduTutariDto { Kod = x.Kod, Gayrisafi = x.Gayrisafi, Kesinti = x.Kesinti }).ToList();
                (dto.ToplamGayrisafi, dto.ToplamKesinti, dto.Terkin, dto.Mahsup) = (muh.ToplamGayrisafi, muh.ToplamKesinti, muh.Terkin, muh.Mahsup);
                (dto.Tecil, dto.Iade, dto.OdenecekDamga, dto.OdenecekToplam) = (muh.Tecil, muh.Iade, muh.OdenecekDamga, muh.OdenecekVergi + muh.OdenecekDamga);
                (dto.PrimeEsasKazanc, dto.CalisanSayisi) = (muh.PrimeEsasKazanc, muh.CalisanSayisi);
                if (hatalar.Count == 0 && MuhtasarBeyani.PdftenKur(muh).Incelenmeli) dto.Aciklamalar.Add("İncelenmeli: belgede mahsup, iade, tecil ya da terkin var.");
            }
            else
            {
                dto.Durum = BeyannameDurumu.Desteklenmiyor;
                dto.Aciklamalar.Add("KDV1 ya da MUHSGK beyannamesi değil.");
                return null;
            }

            (dto.BelgeUnvani, dto.Yil, dto.Ay, dto.OnayZamani) = (b.Unvan, b.Yil, b.Ay, b.OnayZamani);
            dto.BelgeKimligi = b.Vkn is not null ? $"VKN {b.Vkn}" : b.MaskeliTckn is not null ? $"TCKN {b.MaskeliTckn}" : string.Empty;
            if (hatalar.Count > 0)
            {
                dto.Durum = BeyannameDurumu.Reddedildi;
                dto.Aciklamalar.AddRange(hatalar);
            }
            return b;
        }

        private static void FirmaBul(Satir s, List<FirmaOzeti> firmalar)
        {
            var (dto, b, secim) = s;
            if (b is null) return;
            var red = dto.Durum == BeyannameDurumu.Reddedildi;

            var bulunan = b.Vkn is null ? null : firmalar.FirstOrDefault(f => f.Vkn == b.Vkn);
            if (bulunan is { Aktif: true })
            {
                (dto.FirmaId, dto.FirmaUnvani) = (bulunan.Id, bulunan.Unvan);
                return;
            }
            if (red) return;
            if (bulunan is not null)
            {
                dto.Durum = BeyannameDurumu.Reddedildi;
                dto.Aciklamalar.Add($"Bu VKN pasif bir firmaya ait: {bulunan.Unvan}.");
                return;
            }

            dto.FirmaSecilebilir = true;
            var secilen = firmalar.FirstOrDefault(f => f.Aktif && f.Id == secim.FirmaId);
            if (secilen is null)
            {
                dto.Durum = BeyannameDurumu.FirmaSec;
                dto.Aciklamalar.Add("Firma bulunamadı; listeden seçin.");
                return;
            }

            (dto.FirmaId, dto.FirmaUnvani) = (secilen.Id, secilen.Unvan);
            var nedenler = new List<string>();
            if (b.Vkn is not null) nedenler.Add("belgedeki VKN bu firmanınki değil");
            if (!SadeMetin.UnvanBenzer(b.Unvan, secilen.Unvan, secilen.KisaAd)) nedenler.Add("unvan benzemiyor");
            if (nedenler.Count == 0 || secim.Onay) return;
            dto.Durum = BeyannameDurumu.OnayGerekli;
            dto.Aciklamalar.Add($"Onay gerekli: {string.Join(", ", nedenler)}.");
        }

        private static bool AyniBelge(BeyannameKunyesi a, BeyannameKunyesi b) => (a, b) switch
        {
            (Kdv1Beyani x, Kdv1Beyani y) => AylikBeyanTutari.PdftenKur(x).KdvAyni(AylikBeyanTutari.PdftenKur(y)),
            (MuhsgkBeyani x, MuhsgkBeyani y) => MuhtasarBeyani.PdftenKur(x).Ayni(MuhtasarBeyani.PdftenKur(y)),
            _ => false
        };

        private static OtekiBeyannameDto Oteki(string baslik, MuhtasarBeyani b) => new()
        {
            Baslik = baslik, OnayZamani = b.OnayZamani, ToplamGayrisafi = b.ToplamGayrisafi, ToplamKesinti = b.ToplamKesinti,
            OdenecekDamga = b.OdenecekDamga, OdenecekToplam = b.OdenecekToplam
        };

        /// <summary>Aynı firma, tür ve ayın belgelerini birbiriyle ve saklananla karşılaştırır.</summary>
        private static void Karsilastir(List<Satir> grup, IBeyanKaydi kayit)
        {
            var farkli = new List<Satir>();
            foreach (var s in grup)
            {
                if (farkli.Any(f => AyniBelge(f.Beyan!, s.Beyan!)))
                {
                    s.Dto.Durum = BeyannameDurumu.AyniDosya;
                    s.Dto.Aciklamalar = ["Aynı beyanname bu seçimde birden çok kez var."];
                }
                else farkli.Add(s);
            }

            var enYeni = farkli.MaxBy(s => s.Beyan!.OnayZamani)!;
            foreach (var s in farkli)
            {
                s.Dto.Onerilen = s == enYeni && !(kayit.OnayZamani > s.Beyan!.OnayZamani);
                if (farkli.Count > 1)
                {
                    s.Dto.Aciklamalar.Insert(s.Beyan is MuhsgkBeyani ? 0 : s.Dto.Aciklamalar.Count, $"Bu ay için {farkli.Count} beyanname seçildi; onay zamanları: {string.Join(" / ", farkli.OrderBy(f => f.Beyan!.OnayZamani).Select(f => Zaman(f.Beyan!.OnayZamani)))}. "
                        + (s == enYeni ? "En yenisi bu." : "Daha yenisi var."));
                    if (s.Beyan is MuhsgkBeyani)
                    {
                        // Düzeltme mi ek beyan mı belgeden anlaşılmıyor; kullanıcı söyler.
                        s.Dto.YerineGecerGerekli = true;
                        s.Dto.Otekiler = farkli.Where(f => f != s).Select(f => Oteki(f.Dto.Dosya, MuhtasarBeyani.PdftenKur((MuhsgkBeyani)f.Beyan!))).ToList();
                    }
                }

                KayitlaKarsilastir(s, kayit);
            }
        }

        private static void KayitlaKarsilastir(Satir s, IBeyanKaydi kayit)
        {
            if (!kayit.Var) return;
            if (kayit.Ayni(s.Beyan!))
            {
                (s.Dto.Durum, s.Dto.Aciklamalar, s.Dto.YerineGecerGerekli, s.Dto.Otekiler) = (BeyannameDurumu.ZatenKayitli, ["Bu beyanname zaten kayıtlı."], false, []);
                return;
            }
            s.Dto.Mevcut = kayit.Mevcut();
            if (kayit.Muhtasar is { } m)
            {
                s.Dto.YerineGecerGerekli = true;
                s.Dto.Otekiler.Insert(0, Oteki("Kayıtlı", m));
            }
            if (s.Dto.Durum == BeyannameDurumu.Hazir) s.Dto.Durum = BeyannameDurumu.KayitVar;
            s.Dto.Aciklamalar.Add(kayit.OnayZamani is null ? "Bu ay için elle girilmiş tutar var."
                : kayit.OnayZamani > s.Beyan!.OnayZamani ? "Kayıtlı beyannamenin onayı daha yeni."
                : kayit.OnayZamani == s.Beyan.OnayZamani ? "Aynı onay zamanlı beyanname kayıtlı ama tutarlar farklı (elle değiştirilmiş olabilir)."
                : "Bu beyannamenin onayı kayıtlı olandan yeni.");
        }

        // ── Saklanan kayıt: türler yalnız burada ayrılır ──

        private interface IBeyanKaydi
        {
            bool Var { get; }

            /// <summary>null: kayıt yok ya da elle girilmiş.</summary>
            DateTime? OnayZamani { get; }

            /// <summary>Kayıtlı MUHSGK; KDV'de her zaman null.</summary>
            MuhtasarBeyani? Muhtasar { get; }
            bool Ayni(BeyannameKunyesi b);
            MevcutBeyannameDto Mevcut();
            void Yaz(BeyannameKunyesi b);
        }

        private sealed class KdvKaydi(CatalogContext db, (int FirmaId, int Yil, int Ay) anahtar, AylikBeyanTutari? kayit, List<AylikBeyanTutari> kayitlar) : IBeyanKaydi
        {
            public bool Var => kayit is { KdvVar: true };
            public DateTime? OnayZamani => kayit?.KdvOnayZamani;
            public MuhtasarBeyani? Muhtasar => null;
            public bool Ayni(BeyannameKunyesi b) => kayit!.KdvAyni(AylikBeyanTutari.PdftenKur((Kdv1Beyani)b));

            public MevcutBeyannameDto Mevcut() => new()
            {
                OnayZamani = kayit!.KdvOnayZamani, Indirilecek = kayit.KdvIndirilecek, ToplamKdv = kayit.KdvToplam,
                SonrakiDevreden = kayit.KdvDevreden, Odenecek = kayit.KdvOdenecek,
                Damga = kayit.GuncellenmeTarihi.Ticks.ToString(CultureInfo.InvariantCulture),
            };

            public void Yaz(BeyannameKunyesi b)
            {
                if (kayit is null)
                {
                    db.AylikBeyanTutarlari.Add(kayit = new AylikBeyanTutari { FirmaId = anahtar.FirmaId, Yil = anahtar.Yil, Ay = anahtar.Ay });
                    kayitlar.Add(kayit);
                }
                kayit.PdfYaz((Kdv1Beyani)b);
                kayit.GuncellenmeTarihi = DateTime.UtcNow;
            }
        }

        private sealed class MuhtasarKaydi(CatalogContext db, (int FirmaId, int Yil, int Ay) anahtar, MuhtasarBeyani? kayit, AylikBeyanTutari? elle) : IBeyanKaydi
        {
            public bool Var => kayit is not null || elle?.MuhtasarToplam is not null;
            public DateTime? OnayZamani => kayit?.OnayZamani;
            public MuhtasarBeyani? Muhtasar => kayit;
            public bool Ayni(BeyannameKunyesi b) => elle?.MuhtasarToplam is null && kayit!.Ayni(MuhtasarBeyani.PdftenKur((MuhsgkBeyani)b));

            /// <summary>Elle tutarın satırı KDV ile ortaktır; onun zamanı değil tutarın kendisi izlenir.</summary>
            public MevcutBeyannameDto Mevcut() => new()
            {
                OnayZamani = kayit?.OnayZamani, ElleToplam = elle?.MuhtasarToplam,
                Damga = string.Create(CultureInfo.InvariantCulture, $"{kayit?.GuncellenmeTarihi.Ticks}/{elle?.MuhtasarToplam:0.00}"),
            };

            public void Yaz(BeyannameKunyesi b)
            {
                if (kayit is null) db.MuhtasarBeyanlari.Add(kayit = new MuhtasarBeyani { FirmaId = anahtar.FirmaId, Yil = anahtar.Yil, Ay = anahtar.Ay });
                kayit.PdfYaz((MuhsgkBeyani)b);
                kayit.GuncellenmeTarihi = DateTime.UtcNow;
                if (elle is not null) elle.MuhtasarToplam = null;
            }
        }
    }
}
