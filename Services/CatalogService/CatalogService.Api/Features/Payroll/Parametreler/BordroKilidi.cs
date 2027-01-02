using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace CatalogService.Api.Features.Payroll.Parametreler
{
    public sealed record BordroOturumu(string Kisi, string Anahtar, int SureSaniye);

    public enum BordroGirisSonucu { Acildi, Yanlis, Kapali, AyarYok }

    /// <summary>
    /// Parametre ekranının kilidi. Uygulama girişinden bağımsızdır: girişsiz sayfada da aynı çalışır.
    ///
    /// Kişiler koddan, şifre özetleri yalnız ayardan (<c>BordroKilit:CengizOzeti</c>, <c>BordroKilit:MudurOzeti</c>).
    /// Ayar yoksa ya da bozuksa servis normal açılır, o kişi için ekran kilitli kalır.
    ///
    /// Oturumlar ve sayaçlar bellekte: servis tek örnek çalışıyor; yeniden başlatma herkesi kilitler.
    /// Saat <see cref="TimeProvider"/>'dan gelir. Şifre ve oturum anahtarı hiçbir yere yazılmaz.
    /// </summary>
    public sealed class BordroKilidi
    {
        public const string Cengiz = "Cengiz";
        public const string Mudur = "Müdür";

        public static readonly TimeSpan Hareketsizlik = TimeSpan.FromMinutes(10);
        public static readonly TimeSpan KapanmaSuresi = TimeSpan.FromMinutes(15);
        /// <summary>Kullanılıyor olsa da bir oturum bundan uzun yaşamaz.</summary>
        public static readonly TimeSpan EnUzunOturum = TimeSpan.FromHours(8);
        public const int KisiHakki = 5;
        /// <summary>15 dakikada, bütün kişi ve IP'ler toplamında izin verilen yanlış deneme.</summary>
        public const int GenelHak = 40;

        private sealed class Oturum { public required string Kisi; public required DateTimeOffset Basladi; public DateTimeOffset Son; }
        private sealed class Sayac { public int Adet; public DateTimeOffset Ilk; public DateTimeOffset? Kapali; }

        private readonly TimeProvider _saat;
        private readonly Dictionary<string, string?> _ozetler;
        private readonly string _bosOzet = BordroSifreOzeti.Uret(Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));
        private readonly ConcurrentDictionary<string, Oturum> _oturumlar = new();
        private readonly Dictionary<string, Sayac> _sayaclar = new();
        private readonly Queue<DateTimeOffset> _genel = new();
        private readonly object _kapi = new();

        public BordroKilidi(IConfiguration ayar, TimeProvider saat, ILogger<BordroKilidi> logger)
        {
            _saat = saat;
            _ozetler = new()
            {
                [Cengiz] = ayar["BordroKilit:CengizOzeti"],
                [Mudur] = ayar["BordroKilit:MudurOzeti"],
            };
            foreach (var (kisi, ozet) in _ozetler.ToList())
            {
                if (BordroSifreOzeti.Gecerli(ozet)) continue;
                _ozetler[kisi] = null;
                logger.LogWarning("Bordro parametre kilidi: {Kisi} için şifre özeti {Durum}; ekran bu kişiye kapalı.",
                    kisi, string.IsNullOrWhiteSpace(ozet) ? "tanımlı değil" : "okunamadı");
            }
        }

        /// <summary>Yazım farkı şifre denemesi yakmasın: "mudur", "MÜDÜR" aynı kişi.</summary>
        private static string? KisiBul(string? ad) => Sade(ad) switch { "cengiz" => Cengiz, "mudur" => Mudur, _ => null };

        private static string Sade(string? ad) =>
            (ad ?? "").Trim().Replace('İ', 'i').Replace('I', 'i').Replace('ı', 'i').ToLowerInvariant().Replace('ü', 'u');

        public (BordroGirisSonucu Sonuc, BordroOturumu? Oturum) Ac(string? ad, string? sifre, string ip)
        {
            var simdi = _saat.GetUtcNow();
            var kisi = KisiBul(ad);
            var anahtar = $"{kisi ?? "?"}|{ip}";

            if (_ozetler.Values.All(x => x is null)) return (BordroGirisSonucu.AyarYok, null);

            // Hak, şifre hesaplanmadan ÖNCE düşülür: aynı anda gelen istekler sınırı aşamaz.
            lock (_kapi)
            {
                Temizle(simdi);
                if (_genel.Count >= GenelHak) return (BordroGirisSonucu.Kapali, null);
                if (!_sayaclar.TryGetValue(anahtar, out var s)) _sayaclar[anahtar] = s = new Sayac { Ilk = simdi };
                if (s.Kapali is not null) return (BordroGirisSonucu.Kapali, null);
                if (++s.Adet >= KisiHakki) s.Kapali = simdi + KapanmaSuresi;
                _genel.Enqueue(simdi);
            }

            // Tanınmayan ya da ayarı olmayan kişide de aynı iş yapılır: süre ve yanıt kişiyi ele vermez.
            var ozet = kisi is null ? null : _ozetler[kisi];
            var dogru = sifre is { Length: > 0 and <= 200 } && BordroSifreOzeti.Dogrula(sifre, ozet ?? _bosOzet) && ozet is not null;

            lock (_kapi)
            {
                if (!dogru)
                    return (_sayaclar.TryGetValue(anahtar, out var s) && s.Kapali is not null
                        ? BordroGirisSonucu.Kapali : BordroGirisSonucu.Yanlis, null);
                _sayaclar.Remove(anahtar);
                // Doğru giriş genel haktan yemez.
                if (_genel.Count > 0)
                {
                    var kalan = _genel.Skip(1).ToList();
                    _genel.Clear();
                    kalan.ForEach(_genel.Enqueue);
                }
            }

            var jeton = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            _oturumlar[Ozet(jeton)] = new Oturum { Kisi = kisi!, Basladi = simdi, Son = simdi };
            return (BordroGirisSonucu.Acildi, new BordroOturumu(kisi!, jeton, (int)Hareketsizlik.TotalSeconds));
        }

        /// <summary>Geçerli oturumun kişisi, yoksa null. <paramref name="uzat"/>: işlem sayılır, 10 dakika yeniden başlar.</summary>
        public string? Kim(string? jeton, bool uzat = true)
        {
            if (string.IsNullOrEmpty(jeton) || jeton.Length > 128) return null;
            var k = Ozet(jeton);
            if (!_oturumlar.TryGetValue(k, out var o)) return null;
            var simdi = _saat.GetUtcNow();
            lock (o)
            {
                if (simdi - o.Son >= Hareketsizlik || simdi - o.Basladi >= EnUzunOturum)
                {
                    _oturumlar.TryRemove(k, out _);
                    return null;
                }
                if (uzat) o.Son = simdi;
                return o.Kisi;
            }
        }

        public void Kapat(string? jeton)
        {
            if (!string.IsNullOrEmpty(jeton) && jeton.Length <= 128) _oturumlar.TryRemove(Ozet(jeton), out _);
        }

        private void Temizle(DateTimeOffset simdi)
        {
            while (_genel.Count > 0 && simdi - _genel.Peek() >= KapanmaSuresi) _genel.Dequeue();
            foreach (var (k, s) in _sayaclar.ToList())
                if (s.Kapali is { } kapali ? simdi >= kapali : simdi - s.Ilk >= KapanmaSuresi) _sayaclar.Remove(k);
            foreach (var (k, o) in _oturumlar.ToList())
                if (simdi - o.Son >= Hareketsizlik || simdi - o.Basladi >= EnUzunOturum) _oturumlar.TryRemove(k, out _);
        }

        private static string Ozet(string jeton) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jeton)));
    }
}
