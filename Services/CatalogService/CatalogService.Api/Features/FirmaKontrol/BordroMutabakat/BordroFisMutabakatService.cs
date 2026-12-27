using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;

namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat
{
    public interface IBordroFisMutabakatService
    {
        /// <summary>Muavin yüklü değilse <c>Muavin</c> null döner; ekran mizan karşılaştırmasını kullanır.</summary>
        Task<BordroAyAyDto> HesaplaAsync(int firmaId, int yil, CancellationToken ct = default);
    }

    /// <summary>Muavin + icmal + eşleştirmeyi okur; hesap <see cref="BordroFisMutabakati"/>'nda.</summary>
    public class BordroFisMutabakatService : IBordroFisMutabakatService
    {
        private readonly ILucaMuaviniService _muavin;
        private readonly IBordroMutabakatService _bordro;

        public BordroFisMutabakatService(ILucaMuaviniService muavin, IBordroMutabakatService bordro)
        {
            _muavin = muavin;
            _bordro = bordro;
        }

        public async Task<BordroAyAyDto> HesaplaAsync(int firmaId, int yil, CancellationToken ct = default)
        {
            var defter = await _muavin.DefterAsync(firmaId, yil, ct);
            if (defter is null) return new BordroAyAyDto { Yil = yil };

            var icmal = await _bordro.IcmalGetirAsync(firmaId, yil, ct);
            var esleme = await _bordro.EslemeGetirAsync(firmaId, ct);
            var sonuc = BordroFisMutabakati.Hesapla(defter, icmal.Aylar, esleme);
            sonuc.Muavin = await _muavin.OzetAsync(firmaId, yil, ct);
            return sonuc;
        }
    }
}
