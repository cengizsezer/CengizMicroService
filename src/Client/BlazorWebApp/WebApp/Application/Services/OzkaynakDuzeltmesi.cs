using WebApp.Domain.Models.FirmaKontrol;

namespace WebApp.Application.Services
{
    /// <summary>
    /// Dönem net kârının özkaynağa eklenecek tutarı — TEK KAYNAK (Raporlar → Bilanço ve Analiz).
    ///
    /// 590/591'in mizanda bakiyesi varsa kapanış kaydı atılmıştır, kâr zaten özkaynakta: düzeltme 0'dır.
    /// Bakiye yoksa kâr hâlâ 6/7 gruplarında durur; gelir tablosunun dönem kârı
    /// (<see cref="GelirTablosuCalculator.GetDonemKari"/> → 690) özkaynağa eklenecek tutardır.
    /// Bakiye kontrolü ham (işaretsiz) değer üzerindedir, sıfırdan farklı olması yeterlidir.
    /// </summary>
    public static class OzkaynakDuzeltmesi
    {
        public static decimal DonemKari(IEnumerable<MizanSatir> pasif, decimal? donemKari, Donem donem)
        {
            var kapanisAtilmis = pasif.Any(s =>
                s.Tip == SatirTipi.Account
                && (s.Kod == "590" || s.Kod == "591")
                && ((donem == Donem.Cari ? s.CariDonem : s.OncekiDonem) ?? 0m) != 0m);

            return kapanisAtilmis ? 0m : (donemKari ?? 0m);
        }
    }
}
