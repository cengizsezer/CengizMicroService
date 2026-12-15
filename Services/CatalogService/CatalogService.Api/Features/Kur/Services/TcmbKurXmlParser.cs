using System.Globalization;
using System.Xml.Linq;

namespace CatalogService.Api.Features.Kur.Services
{
    /// <summary>TCMB'den okunmuş, henüz kaydedilmemiş bülten.</summary>
    public sealed record TcmbBulten(DateOnly Tarih, string BultenNo, IReadOnlyList<TcmbKur> Kurlar, IReadOnlyList<string> Atlananlar);

    public sealed record TcmbKur(
        string DovizKodu, string DovizCinsi, int Birim,
        decimal DovizAlis, decimal DovizSatis,
        decimal? EfektifAlis, decimal? EfektifSatis);

    /// <summary>
    /// today.xml / arşiv XML'ini okur. Sayılar her zaman nokta ondalıklı gelir →
    /// InvariantCulture; boş eleman null. Döviz alış/satışı boş olan döviz (ör. XDR'nin
    /// satışı) kayda uygun olmadığı için atlanır ve <see cref="TcmbBulten.Atlananlar"/>'a yazılır.
    /// </summary>
    public static class TcmbKurXmlParser
    {
        public static TcmbBulten Parse(string xml)
        {
            XDocument doc;
            try { doc = XDocument.Parse(xml); }
            catch (System.Xml.XmlException ex) { throw new FormatException("TCMB yanıtı geçerli XML değil.", ex); }

            var kok = doc.Root ?? throw new FormatException("TCMB XML'inde kök eleman yok.");

            var tarihMetni = (string?)kok.Attribute("Tarih")
                ?? throw new FormatException("TCMB XML'inde Tarih attribute'u yok.");
            if (!DateOnly.TryParseExact(tarihMetni.Trim(), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tarih))
                throw new FormatException($"TCMB bülten tarihi okunamadı: '{tarihMetni}'.");

            var bultenNo = ((string?)kok.Attribute("Bulten_No"))?.Trim();
            if (string.IsNullOrEmpty(bultenNo))
                throw new FormatException("TCMB XML'inde Bulten_No attribute'u yok.");

            var kurlar = new List<TcmbKur>();
            var atlananlar = new List<string>();
            var gorulen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var c in kok.Elements("Currency"))
            {
                var kod = ((string?)c.Attribute("CurrencyCode") ?? (string?)c.Attribute("Kod"))?.Trim();
                if (string.IsNullOrEmpty(kod)) continue;

                var alis = Sayi(c, "ForexBuying");
                var satis = Sayi(c, "ForexSelling");
                if (alis is null || satis is null || !gorulen.Add(kod))
                {
                    atlananlar.Add(kod);
                    continue;
                }

                var birimMetni = Metin(c, "Unit");
                var birim = int.TryParse(birimMetni, NumberStyles.Integer, CultureInfo.InvariantCulture, out var b) && b > 0 ? b : 1;

                kurlar.Add(new TcmbKur(
                    kod.ToUpperInvariant(),
                    Metin(c, "Isim") ?? kod,
                    birim,
                    alis.Value,
                    satis.Value,
                    Sayi(c, "BanknoteBuying"),
                    Sayi(c, "BanknoteSelling")));
            }

            return new TcmbBulten(tarih, bultenNo, kurlar, atlananlar);
        }

        private static string? Metin(XElement c, string ad)
        {
            var deger = c.Element(ad)?.Value.Trim();
            return string.IsNullOrEmpty(deger) ? null : deger;
        }

        private static decimal? Sayi(XElement c, string ad)
        {
            var metin = Metin(c, ad);
            if (metin is null) return null;

            return decimal.TryParse(metin, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)
                ? d
                : throw new FormatException($"TCMB XML'inde {ad} sayı değil: '{metin}'.");
        }
    }
}
