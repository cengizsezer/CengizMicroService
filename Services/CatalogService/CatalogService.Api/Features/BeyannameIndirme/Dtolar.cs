namespace CatalogService.Api.Features.BeyannameIndirme
{
    // ── Site ──
    public record EkranDto(bool ProgramBagli, string? Makine, bool Yetkili, List<FirmaSatiriDto> Firmalar, List<BelgeDto> Belgeler, IsDto? Is, int Sirada);
    /// <param name="VknVar">Geçerli VKN'si ya da (şahıs firmasında) TC kimlik numarası var. Numaranın kendisi ekrana gitmez.</param>
    public record FirmaSatiriDto(int Id, string KisaAd, string Unvan, bool VknVar);
    public record BelgeDto(Guid Id, int FirmaId, string Tur, string Donem, bool Tahakkuk, DateTime YuklemeZamani, string? Not);
    public record IsDto(Guid Id, DateOnly Baslangic, DateOnly Bitis, IndirmeDurumu Durum, string? Mesaj, string BaslatanAd, DateTime OlusturmaZamani, DateTime? BitisZamani, List<IsFirmasiDto> Firmalar);
    public record IsFirmasiDto(int FirmaId, IndirmeFirmaDurumu Durum, string? Not, int Indi, int Atlandi, int Hatali);
    public record YeniIsDto(DateOnly Baslangic, DateOnly Bitis, List<int> FirmaIdler);
    public record ZipIstegi(List<Guid> BelgeIdler);

    // ── Program ──
    /// <param name="CalisanIsId">Program bir işin ortasındaysa onun kimliği; boşsa yeni iş istiyor.</param>
    public record YoklamaDto(string? Makine, string? Surum, Guid? CalisanIsId, string? Mesaj);
    /// <param name="Birak">Çalışan iş iptal edilmiş ya da artık bu programın değil.</param>
    public record YoklamaYaniti(bool Birak, IsPaketi? Is);
    public record IsPaketi(Guid IsId, DateOnly Baslangic, DateOnly Bitis, List<PaketFirmasi> Firmalar);
    public record PaketFirmasi(int FirmaId, string KisaAd, string Vkn);
    public record FirmaBildirimi(IndirmeFirmaDurumu Durum, string? Not, int Indi, int Atlandi, int Hatali);
    public record BitisBildirimi(bool Basarili, string? Mesaj);
    public record BelgeBilgisi(string Anahtar, string Tur, string Donem, bool Tahakkuk, DateTime YuklemeZamani, string? Not);

    public class IndirmeKuralHatasi : Exception
    {
        public int Kod { get; }
        public IndirmeKuralHatasi(string mesaj, int kod = 400) : base(mesaj) => Kod = kod;
    }
}
