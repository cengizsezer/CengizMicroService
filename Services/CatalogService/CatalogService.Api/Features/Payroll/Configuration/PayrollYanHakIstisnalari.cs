using CatalogService.Api.Features.Payroll.Enums;
using CatalogService.Api.Features.Payroll.Parametreler;

namespace CatalogService.Api.Features.Payroll.Configuration
{
    public enum YanHakKalemi
    {
        Yemek,
        Yol
    }

    /// <summary>Günlük istisnalar. GV ve DV aynı istisnayı kullanır.</summary>
    public sealed record YanHakIstisnasi(decimal GvDvGunluk, decimal SgkGunluk);

    /// <summary>
    /// Yol / yemek günlük istisnaları; değerler <see cref="BordroParametreSeti"/>'nden.
    /// Yol/yemek yalnız 2026+ hesaplanır (<see cref="IlkYil"/>); 2024/2025 dondurulmuş.
    /// </summary>
    public static class PayrollYanHakIstisnalari
    {
        public const int IlkYil = 2026;

        /// <summary>Yılın setinde tanımlı değilse null.</summary>
        public static YanHakIstisnasi? Bul(YanHakKalemi kalem, PayrollYanHakOdemeSekli odeme, BordroParametreSeti? set)
        {
            var on = (kalem == YanHakKalemi.Yemek ? "y" : "l") + (odeme == PayrollYanHakOdemeSekli.Nakit ? "n" : "k");
            return set?.Bul(on + "g") is { } vergi && set.Bul(on + "s") is { } sgk ? new(vergi, sgk) : null;
        }
    }
}
