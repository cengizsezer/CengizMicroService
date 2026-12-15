using System.Collections.Concurrent;

namespace CatalogService.Api.Features.Kur.Services
{
    /// <summary>
    /// Bülteni olmadığı (arşivde 404) bilinen GEÇMİŞ günler; süreç belleğinde, Singleton.
    /// Bugün ve gelecek kaydedilmez: 15:30'dan önce bugünün bülteni henüz yoktur ama
    /// birazdan olacaktır. Bu kuralın tek uygulandığı yer <see cref="KurService"/>'tir.
    /// </summary>
    public sealed class KurBulteniYokKaydi
    {
        private readonly ConcurrentDictionary<DateOnly, byte> _gunler = new();

        public bool Iceriyor(DateOnly gun) => _gunler.ContainsKey(gun);

        public void Ekle(DateOnly gun) => _gunler.TryAdd(gun, 0);

        public int Sayi => _gunler.Count;
    }
}
