using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler
{
    public sealed class SayfaSiniriAsildiException(int sayfa) : Exception($"PDF {sayfa} sayfa; en çok {PdfMetni.EnFazlaSayfa} sayfa okunabilir. Eksik okumamak için hiç okunmadı.");

    /// <summary>PDF'teki metin, göründüğü satırlarla. Taranmış (resim) PDF boş liste verir.</summary>
    public static class PdfMetni
    {
        /// <summary>MUHSGK'da prim toplamları çalışan listesinden sonradır; kısa sınır onları keserdi.</summary>
        public const int EnFazlaSayfa = 1000;

        /// <summary>Aynı satırdaki sözcüklerin taban çizgisi arasındaki en büyük fark (punto).</summary>
        private const double SatirPayi = 3;

        /// <summary>PDF açılamazsa kütüphanenin istisnası çıkar (bozuk, şifreli). Sayfa sınırı aşılırsa hiç okunmaz.</summary>
        /// <exception cref="SayfaSiniriAsildiException"/>
        public static List<string> Satirlar(byte[] pdf)
        {
            using var belge = PdfDocument.Open(pdf);
            if (belge.NumberOfPages > EnFazlaSayfa) throw new SayfaSiniriAsildiException(belge.NumberOfPages);
            var sonuc = new List<string>();
            foreach (var sayfa in belge.GetPages())
            {
                var satirlar = new List<List<Word>>();
                foreach (var w in sayfa.GetWords().OrderByDescending(w => w.BoundingBox.Bottom))
                {
                    if (satirlar.LastOrDefault() is { } son && Math.Abs(son[0].BoundingBox.Bottom - w.BoundingBox.Bottom) < SatirPayi) son.Add(w);
                    else satirlar.Add([w]);
                }
                sonuc.AddRange(satirlar.Select(s => string.Join(' ', s.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text)).Normalize(NormalizationForm.FormKC)));   // "ﬂ" gibi bitişik harfler ayrılır
            }
            return sonuc;
        }
    }
}
