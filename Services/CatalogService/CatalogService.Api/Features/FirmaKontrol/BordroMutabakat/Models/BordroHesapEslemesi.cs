namespace CatalogService.Api.Features.FirmaKontrol.BordroMutabakat.Models
{
    /// <summary>
    /// Firmanın bordro hesaplarının mizan kodları. Kodlar "360.01", "360 01" ya da
    /// "360-01" biçiminde yazılabilir (<see cref="MizanBakiyeOkuyucu.Normalize"/>).
    /// Bir grupta birden çok kod varsa mizan bakiyeleri toplanır; ana hesap ile alt
    /// hesabı birlikteyse yalnız ana hesap sayılır.
    /// </summary>
    public sealed record BordroHesapEslemesi
    {
        /// <summary>7'li personel gider hesapları (ör. 770.01 ücret, 770.02 SGK işveren payı).</summary>
        public IReadOnlyList<string> GiderHesaplari { get; init; } = [];

        /// <summary>Ödenecek gelir vergisi hesapları (ör. 360.01).</summary>
        public IReadOnlyList<string> GvHesaplari { get; init; } = [];

        /// <summary>Ödenecek damga vergisi hesapları (ör. 360.02).</summary>
        public IReadOnlyList<string> DvHesaplari { get; init; } = [];

        public IReadOnlyList<string> SgkHesaplari { get; init; } = ["361"];

        public IReadOnlyList<string> NetHesaplari { get; init; } = ["335"];

        /// <summary>
        /// Teşvik gelir olarak kaydediliyorsa (<see cref="TesvikKayitSekli.Gelir602"/>) teşvik
        /// geliri hesapları. Yalnız o kayıt şeklinde kullanılır.
        /// </summary>
        public IReadOnlyList<string> TesvikGelirHesaplari { get; init; } = ["602"];

        // Aşağıdakiler yalnız Luca muaviniyle yapılan mutabakatlarda kullanılır; mizan karşılaştırmasını değiştirmez.
        // Bu alanlar eklenmeden önce kaydedilmiş eşlemelerde yoktur, boş okunur.

        /// <summary>Eşleştirilen hesapların altında olsa da sayılmayan hesaplar (ör. 335.01.001 özel sağlık sigortası).</summary>
        public IReadOnlyList<string> HaricHesaplar { get; init; } = [];

        /// <summary>Muhtasarla ödenen 360 alt hesapları. Boşsa varsayılan kural (<c>VergiHesaplari.Muhtasar</c>).</summary>
        public IReadOnlyList<string> MuhtasarHesaplari { get; init; } = [];

        /// <summary>Ödenecek KDV hesabı. Boşsa varsayılan kural (<c>VergiHesaplari.OdenecekKdv</c>).</summary>
        public IReadOnlyList<string> OdenecekKdvHesaplari { get; init; } = [];

        /// <summary>MUHSGK ödeme türü kodlarının 360 alt hesapları. Hesabı seçilmemiş kod listede yoktur.</summary>
        public IReadOnlyList<TurKoduEslemesi> MuhtasarTurKodlari { get; init; } = [];
    }

    /// <param name="Kod">3 haneli ödeme türü ("012").</param>
    public sealed record TurKoduEslemesi(string Kod, IReadOnlyList<string> Hesaplar);
}
