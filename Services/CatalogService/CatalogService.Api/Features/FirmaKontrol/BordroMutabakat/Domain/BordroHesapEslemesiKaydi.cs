using CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models;
using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Domain
{
    /// <summary>
    /// Firmanın bordro hesap eşlemesi; firma başına tek kayıt. Kod listeleri tek bir JSON
    /// alanında (<see cref="BordroHesapEslemesi"/> şekli) durur: erişim her zaman "şu firmanın
    /// eşlemesinin tamamı"dır, kod bazında sorgu yoktur. Kodlar normalize hâlde saklanır.
    /// Kayıt yoksa servis varsayılan eşlemeyi döner (kayıt açmadan).
    /// </summary>
    public class BordroHesapEslemesiKaydi
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        /// <summary>GiderHesaplari, GvHesaplari, DvHesaplari, SgkHesaplari, NetHesaplari, TesvikGelirHesaplari.</summary>
        public string EslemeJson { get; set; } = "{}";

        public TesvikKayitSekli TesvikKayitSekli { get; set; } = TesvikKayitSekli.GiderdenDusulur;

        /// <summary>UTC.</summary>
        public DateTime GuncellenmeTarihi { get; set; } = DateTime.UtcNow;
    }
}
