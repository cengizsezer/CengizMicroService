namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models
{
    /// <summary>SGK teşvikinin muhasebeye nasıl kaydedildiği.</summary>
    public enum TesvikKayitSekli
    {
        /// <summary>Teşvik, 7'li SGK işveren gideri azaltılarak kaydedilir.</summary>
        GiderdenDusulur = 0,

        /// <summary>Gider teşviksiz kaydedilir, teşvik 602'ye gelir yazılır.</summary>
        Gelir602 = 1
    }

    /// <summary>Mutabakat satırının hesap grubu; satırlar bu sırayla döner.</summary>
    public enum MutabakatHesapGrubu
    {
        PersonelGideri = 0,
        TesvikGeliri602 = 1,
        PersoneleBorclar335 = 2,
        OdenecekVergiler360 = 3,
        OdenecekSgk361 = 4
    }
}
