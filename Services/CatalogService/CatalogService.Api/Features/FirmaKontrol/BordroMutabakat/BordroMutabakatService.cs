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

        /// <summary>
        /// "Bu ay bordro yok" satırının dosya adı — tek yer. Yüklenen dosya bu adı alamaz
        /// (uzantı kapısı .xls/.xlsx ister); DTO'daki <c>BordroYok</c> buradan türer.
        /// </summary>
        public const string BordroYokDosyaAdi = "(bordro yok)";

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
            HaricHesaplar = [],
            MuhtasarHesaplari = [],
            OdenecekKdvHesaplari = [],
            TesvikKayitSekli = TesvikKayitSekli.GiderdenDusulur,
            VarsayilanMi = true,
            GuncellenmeTarihi = null,
        };

        // ---------------------------------------------------------------- icmal

        public Task<BordroIcmalYuklemeSonucuDto> IcmalYukleAsync(
            int firmaId, int yil, Stream dosya, string dosyaAdi, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(dosya);
            return IcmalYukleAsync(firmaId, yil, [new BordroIcmalDosyasi(dosyaAdi, dosya)], ct);
        }

        public async Task<BordroIcmalYuklemeSonucuDto> IcmalYukleAsync(
            int firmaId, int yil, IReadOnlyList<BordroIcmalDosyasi> dosyalar, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(dosyalar);
            await FirmaVarMiAsync(firmaId, ct);

            var sonuc = new BordroIcmalYuklemeSonucuDto();
            foreach (var d in dosyalar)
                sonuc.Dosyalar.Add(await DosyaYukleAsync(firmaId, yil, d, ct));

            // Üst düzey liste: tek dosyada önceki yanıtla aynı (öneksiz), çok dosyada dosya adı önekli.
            var onekli = sonuc.Dosyalar.Count > 1;
            foreach (var d in sonuc.Dosyalar)
            {
                sonuc.Hatalar.AddRange(d.Hatalar.Select(h => onekli ? $"{d.DosyaAdi}: {h}" : h));
                sonuc.Uyarilar.AddRange(d.Uyarilar.Select(u => onekli ? $"{d.DosyaAdi}: {u}" : u));
            }

            sonuc.Basarili = sonuc.Dosyalar.Any(d => d.Kaydedildi);
            if (sonuc.Basarili)
                sonuc.Icmal = await IcmalGetirAsync(firmaId, yil, ct);
            return sonuc;
        }

        /// <summary>
        /// Tek dosya, kendi SaveChanges'ı ile: hatası diğer dosyaları etkilemez.
        /// Luca aylık → yalnız o ay upsert; 12 aylık icmal → firma-yılın ayları değiştirilir.
        /// </summary>
        private async Task<BordroIcmalDosyaSonucuDto> DosyaYukleAsync(
            int firmaId, int yil, BordroIcmalDosyasi dosya, CancellationToken ct)
        {
            var ad = DosyaAdiTemizle(dosya.Ad);
            var sonuc = new BordroIcmalDosyaSonucuDto { DosyaAdi = ad };

            if (!UzantiGecerli(dosya.Ad))
            {
                sonuc.Hatalar.Add(UzantiHatasi);
                return sonuc;
            }

            var oku = BordroIcmalDosyaOkuyucu.Oku(dosya.Icerik);
            sonuc.Bicim = oku.Bicim.ToString();
            sonuc.Aylar = oku.Aylar.Select(a => a.Ay).OrderBy(a => a).ToList();
            sonuc.Uyarilar.AddRange(oku.Uyarilar);
            if (!oku.Gecerli)
            {
                sonuc.Hatalar.AddRange(oku.Hatalar);
                return sonuc;
            }

            var simdi = DateTime.UtcNow;
            if (oku.Bicim == BordroDosyaBicimi.LucaAylik)
            {
                var a = oku.Aylar.Single();
                if (oku.Yil != yil)
                {
                    sonuc.Hatalar.Add(
                        $"Dosya {BordroIcmalExcelParser.AyAdlari[a.Ay - 1]} {oku.Yil} bordrosu; seçili yıl {yil}. Kaydedilmedi.");
                    return sonuc;
                }

                // Yalnız bu ay: varsa güncellenir, yoksa eklenir; diğer aylara dokunulmaz.
                var kayit = await _db.BordroIcmalAylari
                    .FirstOrDefaultAsync(x => x.FirmaId == firmaId && x.Yil == yil && x.Ay == a.Ay, ct);
                if (kayit is null)
                {
                    kayit = new BordroIcmalAy { FirmaId = firmaId, Yil = yil, Ay = a.Ay };
                    _db.BordroIcmalAylari.Add(kayit);
                }
                Doldur(kayit, a, ad, simdi);
            }
            else
            {
                // Idempotent: firma-yılın mevcut ayları silinir, dosyadakiler yazılır — tek
                // SaveChanges = tek transaction (FirmaKontrolMizanService.KaydetAsync deseni).
                var mevcut = await _db.BordroIcmalAylari
                    .Where(x => x.FirmaId == firmaId && x.Yil == yil)
                    .ToListAsync(ct);
                if (mevcut.Count > 0)
                    _db.BordroIcmalAylari.RemoveRange(mevcut);

                foreach (var a in oku.Aylar)
                {
                    var kayit = new BordroIcmalAy { FirmaId = firmaId, Yil = yil, Ay = a.Ay };
                    Doldur(kayit, a, ad, simdi);
                    _db.BordroIcmalAylari.Add(kayit);
                }
            }

            await _db.SaveChangesAsync(ct);
            sonuc.Kaydedildi = true;
            return sonuc;
        }

        private static void Doldur(BordroIcmalAy k, BordroIcmalAySatiri a, string dosyaAdi, DateTime simdi)
        {
            k.PersonelSayisi = a.PersonelSayisi;
            k.Brut = a.Brut;
            k.SgkIsci = a.SgkIsci;
            k.IssizlikIsci = a.IssizlikIsci;
            k.SgkIsveren = a.SgkIsveren;
            k.IssizlikIsveren = a.IssizlikIsveren;
            k.TesvikIndirimi = a.TesvikIndirimi;
            k.OdenecekGv = a.OdenecekGv;
            k.OdenecekDv = a.OdenecekDv;
            k.Net = a.Net;
            k.DosyaAdi = dosyaAdi;
            k.YuklenmeTarihi = simdi;
        }

        /// <summary>Bordro yüklemesinde kabul edilen uzantılar (.xlsx: 12 aylık icmal ya da Luca; .xls: Luca).</summary>
        public static bool UzantiGecerli(string? dosyaAdi)
        {
            var uzanti = Path.GetExtension(dosyaAdi ?? string.Empty);
            return string.Equals(uzanti, ".xlsx", StringComparison.OrdinalIgnoreCase)
                || string.Equals(uzanti, ".xls", StringComparison.OrdinalIgnoreCase);
        }

        public const string UzantiHatasi = "Yalnız .xlsx ve .xls dosyaları kabul edilir.";

        public async Task<BordroIcmalDto> IcmalGetirAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var aylar = await IcmalAylariAsync(firmaId, yil, ct);
            var dosyalar = aylar.Where(a => a.DosyaAdi != BordroYokDosyaAdi)
                .Select(a => a.DosyaAdi).Distinct(StringComparer.Ordinal).ToList();
            return new BordroIcmalDto
            {
                Yil = yil,
                DosyaAdi = dosyalar.Count switch { 0 => null, 1 => dosyalar[0], var n => $"{n} dosya" },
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

        public async Task<BordroIcmalDto> IcmalAyBordroYokAsync(int firmaId, int yil, int ay, CancellationToken ct = default)
        {
            await FirmaVarMiAsync(firmaId, ct);

            // Sıfır ay: hesaplayıcı kümülatif gideri eksiksiz bulur, ayın tahakkuku 0 olur.
            var kayit = await _db.BordroIcmalAylari
                .FirstOrDefaultAsync(x => x.FirmaId == firmaId && x.Yil == yil && x.Ay == ay, ct);
            if (kayit is null)
            {
                kayit = new BordroIcmalAy { FirmaId = firmaId, Yil = yil, Ay = ay };
                _db.BordroIcmalAylari.Add(kayit);
            }
            Doldur(kayit, new BordroIcmalAySatiri(ay, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), BordroYokDosyaAdi, DateTime.UtcNow);

            await _db.SaveChangesAsync(ct);
            return await IcmalGetirAsync(firmaId, yil, ct);
        }

        public async Task IcmalAySilAsync(int firmaId, int yil, int ay, CancellationToken ct = default)
        {
            var mevcut = await _db.BordroIcmalAylari
                .Where(a => a.FirmaId == firmaId && a.Yil == yil && a.Ay == ay)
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

            var kayit = await _db.BordroHesapEslemeleri.FirstOrDefaultAsync(e => e.FirmaId == firmaId, ct);
            var eski = kayit is null ? null : KayittanDto(kayit);

            var esleme = new BordroHesapEslemesi
            {
                GiderHesaplari = Temizle(dto.GiderHesaplari),
                GvHesaplari = Temizle(dto.GvHesaplari),
                DvHesaplari = Temizle(dto.DvHesaplari),
                SgkHesaplari = Temizle(dto.SgkHesaplari),
                NetHesaplari = Temizle(dto.NetHesaplari),
                TesvikGelirHesaplari = Temizle(dto.TesvikGelirHesaplari),
                HaricHesaplar = Temizle(dto.HaricHesaplar ?? eski?.HaricHesaplar),
                MuhtasarHesaplari = Temizle(dto.MuhtasarHesaplari ?? eski?.MuhtasarHesaplari),
                OdenecekKdvHesaplari = Temizle(dto.OdenecekKdvHesaplari ?? eski?.OdenecekKdvHesaplari),
                MuhtasarTurKodlari = TurKodlariTemizle(dto.MuhtasarTurKodlari ?? eski?.MuhtasarTurKodlari),
            };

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
                EksikAyVar = s.EksikAyVar,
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
                HaricHesaplar = e.HaricHesaplar.ToList(),
                MuhtasarHesaplari = e.MuhtasarHesaplari.ToList(),
                OdenecekKdvHesaplari = e.OdenecekKdvHesaplari.ToList(),
                MuhtasarTurKodlari = e.MuhtasarTurKodlari.Select(t => new TurKoduEslemesiDto { Kod = t.Kod, Hesaplar = t.Hesaplar.ToList() }).ToList(),
                TesvikKayitSekli = kayit.TesvikKayitSekli,
                VarsayilanMi = false,
                GuncellenmeTarihi = kayit.GuncellenmeTarihi,
            };
        }

        private static List<TurKoduEslemesi> TurKodlariTemizle(List<TurKoduEslemesiDto>? kodlar)
        {
            var sonuc = (kodlar ?? []).Select(t => new TurKoduEslemesi((t.Kod ?? string.Empty).Trim(), Temizle(t.Hesaplar))).Where(t => t.Hesaplar.Count > 0).ToList();
            if (sonuc.Any(t => t.Kod.Length != 3 || !t.Kod.All(char.IsAsciiDigit)) || sonuc.DistinctBy(t => t.Kod).Count() != sonuc.Count)
                throw new ArgumentException("Muhtasar tür kodu 3 haneli olmalı ve bir kez geçmeli.");
            if (sonuc.SelectMany(t => t.Hesaplar).FirstOrDefault(h => !LucaMuavin.HesapKodlari.Kapsar("360", h)) is { } yanlis)
                throw new ArgumentException($"Muhtasar tür kodunun hesabı 360 ile başlamalı: {LucaMuavin.HesapKodlari.Goster(yanlis)}.");
            return sonuc;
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
            DosyaAdi = a.DosyaAdi,
            YuklenmeTarihi = a.YuklenmeTarihi,
            BordroYok = a.DosyaAdi == BordroYokDosyaAdi,
        };

        private async Task FirmaVarMiAsync(int firmaId, CancellationToken ct)
        {
            if (!await _db.Firmalar.AnyAsync(f => f.Id == firmaId, ct))
                throw new KeyNotFoundException($"Firma bulunamadı: Id={firmaId}");
        }
    }
}
