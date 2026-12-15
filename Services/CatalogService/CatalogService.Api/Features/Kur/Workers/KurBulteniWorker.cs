using System.Diagnostics;
using CatalogService.Api.Features.Kur.Services;

namespace CatalogService.Api.Features.Kur.Workers
{
    /// <summary>
    /// TCMB bültenini günlük çeker (InvoiceCheckWorker kalıbı: ilk gecikme, tick başına scope,
    /// RunSafely, 1 dk aralık). Saatler Europe/Istanbul'dur.
    /// <list type="bullet">
    /// <item>Açılışta bir kez: 2026 Ocak'tan bugüne eksik ay sonu bültenleri.</item>
    /// <item>Hafta içi 15:35 sonrası bugünün bülteni yoksa today.xml. Hata ya da today.xml hâlâ
    /// eski günü gösteriyorsa 15 dk sonra tekrar; 18:00'den sonra o gün için bırakılır
    /// (tatil günü today.xml önceki bülteni verir).</item>
    /// </list>
    /// <c>Kur:WorkerEnabled=false</c> ile kapatılır (yerel geliştirme).
    /// </summary>
    public sealed class KurBulteniWorker : BackgroundService
    {
        public const int BaslangicYili = 2026;
        public static readonly TimeSpan CekmeSaati = new(15, 35, 0);
        public static readonly TimeSpan BirakmaSaati = new(18, 0, 0);
        public static readonly TimeSpan TekrarAraligi = TimeSpan.FromMinutes(15);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _config;
        private readonly TimeProvider _saat;
        private readonly ILogger<KurBulteniWorker> _logger;

        private DateOnly? _tamamlananGun;
        private DateTime? _sonrakiDeneme;

        public KurBulteniWorker(IServiceScopeFactory scopeFactory, IConfiguration config, TimeProvider saat,
                                ILogger<KurBulteniWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _config = config;
            _saat = saat;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            if (!_config.GetValue("Kur:WorkerEnabled", true))
            {
                _logger.LogInformation("KurBulteniWorker kapalı (Kur:WorkerEnabled=false).");
                return;
            }

            var initialDelay = _config.GetValue("Kur:InitialDelaySeconds", 30);
            _logger.LogInformation("KurBulteniWorker başladı. InitialDelay={Delay}sn", initialDelay);

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(initialDelay), ct);
            }
            catch (OperationCanceledException) { return; }

            await RunSafelyAsync("KurAySonuDoldur", s => s.EksikAySonlariniDoldurAsync(BaslangicYili, ct));

            while (!ct.IsCancellationRequested)
            {
                await GunlukTickAsync(ct);

                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(1), ct);
                }
                catch (OperationCanceledException) { break; }
            }
        }

        private async Task GunlukTickAsync(CancellationToken ct)
        {
            var simdi = KurSaati.Simdi(_saat);
            var bugun = DateOnly.FromDateTime(simdi);

            if (KurTakvimi.HaftaSonuMu(bugun) || _tamamlananGun == bugun) return;
            if (simdi.TimeOfDay < CekmeSaati) return;
            if (_sonrakiDeneme is DateTime t && simdi < t) return;

            var sonuc = BugununBulteniSonucu.HenuzYok;
            var basarili = await RunSafelyAsync("KurBugununBulteni",
                async s => sonuc = await s.BugununBulteniniCekAsync(ct));

            if (basarili && sonuc == BugununBulteniSonucu.Var)
            {
                _tamamlananGun = bugun;
                _sonrakiDeneme = null;
                return;
            }

            if (simdi.TimeOfDay >= BirakmaSaati)
            {
                _logger.LogWarning("Kur: {Gun:dd.MM.yyyy} bülteni {Saat} itibarıyla alınamadı; bugün tekrar denenmeyecek (tatil olabilir).",
                    bugun, BirakmaSaati);
                _tamamlananGun = bugun;
                _sonrakiDeneme = null;
                return;
            }

            _sonrakiDeneme = simdi + TekrarAraligi;
            _logger.LogInformation("Kur: bugünün bülteni henüz yok; {Saat:HH:mm}'de tekrar denenecek.", _sonrakiDeneme);
        }

        private async Task<bool> RunSafelyAsync(string jobName, Func<IKurService, Task> action)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IKurService>();

                _logger.LogInformation("=== {JobName} BAŞLADI ===", jobName);
                var sw = Stopwatch.StartNew();
                await action(service);
                sw.Stop();
                _logger.LogInformation("=== {JobName} BİTTİ ({Duration}ms) ===", jobName, sw.ElapsedMilliseconds);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{JobName} hata fırlattı, döngü devam edecek", jobName);
                return false;
            }
        }
    }
}
