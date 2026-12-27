namespace CatalogService.Api.Features.FirmaKontrol.LucaMuavin.Models
{
    /// <summary>Muavin hareketi. <paramref name="HesapKodu"/> normalizedir (<see cref="HesapKodlari.Normalize"/>).</summary>
    public sealed record MuavinSatiri(
        string HesapKodu,
        string HesapAdi,
        DateTime Tarih,
        string FisNo,
        string Aciklama,
        decimal Borc,
        decimal Alacak);

    /// <summary>Luca muavin dosyasının okuma sonucu. <see cref="Hatalar"/> doluysa <see cref="Satirlar"/> kullanılmaz.</summary>
    public sealed record MuavinOkumaSonucu(
        string Unvan,
        int HesapSayisi,
        IReadOnlyList<MuavinSatiri> Satirlar,
        IReadOnlyList<string> Hatalar)
    {
        public bool Gecerli => Hatalar.Count == 0;
    }
}
