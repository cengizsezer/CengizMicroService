using CatalogService.Api.Features.Payroll.Configuration;
using CatalogService.Api.Features.Payroll.Dtos.Shared;
using MediatR;

using CatalogService.Api.Features.Payroll.Parametreler;
using CatalogService.Api.Features.Payroll.Services;

namespace CatalogService.Api.Features.Payroll.Queries.GetPayrollLawTypes
{
    public class GetPayrollLawTypesQueryHandler : IRequestHandler<GetPayrollLawTypesQuery, List<PayrollLawTypeDto>>
    {
        private readonly IBordroParametreKaynagi _parametreler;

        public GetPayrollLawTypesQueryHandler(IBordroParametreKaynagi? parametreler = null) =>
            _parametreler = parametreler ?? KodBordroParametreKaynagi.Ornek;

        public Task<List<PayrollLawTypeDto>> Handle(GetPayrollLawTypesQuery request, CancellationToken cancellationToken)
        {
            if (_parametreler.Bul(request.Year) is not { BordroVar: true } set)
                throw new PayrollGirdiHatasi(BordroYilMesaji.HesapYok(request.Year));

            // 2026 öncesi yıllar dondurulmuş: liste aynı tablodan, ama ek girdi sorulmaz.
            var yeni = request.Year >= PayrollTesvikKurallari.YeniKurallarYili;

            var lawTypes = PayrollTesvikKurallari.YilIcin(set)
                .Select(k => new PayrollLawTypeDto
                {
                    Code = k.Anahtar,
                    Label = k.Etiket,
                    Name = k.Ad,
                    SgkKodu = k.SgkKodu,
                    AltSecimBasligi = yeni ? k.AltSecimBasligi : null,
                    AltSecimler = yeni
                        ? k.Varyantlar.Select(v => new PayrollLawTypeAltSecimDto { Deger = v.Deger, Ad = v.Ad }).ToList()
                        : new(),
                    EgitimDurumuSorulur = yeni && k.Gv == GvTesvikTuru.EgitimeGore,
                    EngelZorunlu = yeni && k.EngelZorunlu,
                    EmekliyeUygulanmaz = yeni && k.EmekliyeUygulanmaz,
                    AyriSatirDestek = k.AyriSatirDestek,
                    OnayMetni = k.Hesap == TesvikHesapTuru.GunlukUcretDestegi ? k.OnayMetni : null,
                    AylikTutarSorulur = k.Hesap == TesvikHesapTuru.AylikTutarDestegi,
                    ManuelSorulur = k.Hesap == TesvikHesapTuru.Manuel,
                })
                .ToList();

            return Task.FromResult(lawTypes);
        }
    }
}
