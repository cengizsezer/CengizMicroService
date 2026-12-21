using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.BeyanCizelgesi.Domain
{
    /// <summary>
    /// Beyan Çizelgesi hücre durumu. Sayısal değerler istemciyle ortak.
    /// Tıklama döngüsü: Bekliyor → Taslak → Verildi → Problem → BuDonemYok → Bekliyor.
    /// </summary>
    public enum BeyanDurumu : byte
    {
        /// <summary>Boş hücre. Normalde kayıt tutulmaz; yalnız hesaplanan varsayılan "BuDonemYok" iken
        /// (3 aylık muhtasarda çeyrek dışı ay) kullanıcı bunu seçerse kayıt olarak saklanır.</summary>
        Bekliyor = 0,
        Taslak = 1,
        Verildi = 2,
        Problem = 3,
        BuDonemYok = 4
    }

    /// <summary>
    /// Firma + yıl + ay + beyanname durumu. (FirmaId, Yil, Ay, BeyanKodu) tekil.
    /// Kayıt yalnız HESAPLANAN VARSAYILANDAN SAPMA olarak tutulur (varsayılan:
    /// <c>BeyanCizelgesiKurucu.VarsayilanDurum</c>); kullanıcı varsayılanı seçerse kayıt silinir.
    /// Beyan Takip, Yapılacaklar ve Kapanış Kontrolü ile veri paylaşmaz (kullanıcı kararı).
    /// </summary>
    public class BeyanDurumKaydi
    {
        public long Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }

        /// <summary>1–12.</summary>
        public int Ay { get; set; }

        /// <summary><c>BeyanKolonlari</c> kodlarından biri ("KDV1", "1003A" …).</summary>
        public string BeyanKodu { get; set; } = string.Empty;

        public BeyanDurumu Durum { get; set; }

        public string? GuncelleyenKullanici { get; set; }

        /// <summary>UTC.</summary>
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// "Bu beyanname bu firmada var mı" — yalnız VARSAYILANDAN SAPMA tutulur
    /// (varsayılan: <c>BeyanCizelgesiKurucu.VarsayilanVar</c>). (FirmaId, BeyanKodu) tekil.
    /// Firma detayındaki "Verdiği beyannameler" kartında varsayılana dönülürse kayıt silinir.
    /// </summary>
    public class BeyanFirmaAyari
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public string BeyanKodu { get; set; } = string.Empty;

        /// <summary>Açıkça seçilen değer; kayıt varken varsayılanın yerine geçer.</summary>
        public bool Var { get; set; }

        public string? GuncelleyenKullanici { get; set; }

        /// <summary>UTC.</summary>
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Firma + ay notu (çizelgenin "Not" sütunu). (FirmaId, Yil, Ay) tekil; boş metin kaydı siler.</summary>
    public class BeyanFirmaNotu
    {
        public int Id { get; set; }

        public int FirmaId { get; set; }
        public Firma? Firma { get; set; }

        public int Yil { get; set; }
        public int Ay { get; set; }

        public string Metin { get; set; } = string.Empty;

        public string? GuncelleyenKullanici { get; set; }

        /// <summary>UTC.</summary>
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Çizelgenin beyanname sütunu: kod, başlık ve "firmada var mı" varsayılanı.</summary>
    public sealed record BeyanKolonu(string Kod, string Ad, bool VarsayilanVar);

    /// <summary>
    /// Sütunların TEK tanım yeri (sıra = ekrandaki ve Excel'deki sıra). Kod veritabanında saklanır; değiştirilmez.
    /// KDV2, Gekap ve 1003B varsayılan olarak hiçbir firmada yok (yalnız birkaç firma verir); firma detayındaki "Verdiği beyannameler" kartından firma bazında açılır.
    /// E-Defter'in varsayılanı ayrıca firmanın e-defter bilgisine bağlı (<c>BeyanCizelgesiKurucu.VarsayilanVar</c>).
    /// </summary>
    public static class BeyanKolonlari
    {
        public const string Kdv1 = "KDV1";
        public const string Kdv2 = "KDV2";
        public const string B1003B = "1003B";
        public const string Muhtasar1003A = "1003A";
        public const string Damga = "DAMGA";
        public const string Gekap = "GEKAP";
        public const string EDefter = "EDEFTER";

        public static readonly IReadOnlyList<BeyanKolonu> Hepsi = new[]
        {
            new BeyanKolonu(Kdv1, "KDV1", VarsayilanVar: true),
            new BeyanKolonu(Kdv2, "KDV2", VarsayilanVar: false),
            new BeyanKolonu(B1003B, "1003B", VarsayilanVar: false),
            new BeyanKolonu(Muhtasar1003A, "1003A", VarsayilanVar: true),
            new BeyanKolonu(Damga, "Damga", VarsayilanVar: true),
            new BeyanKolonu(Gekap, "Gekap", VarsayilanVar: false),
            new BeyanKolonu(EDefter, "E-Defter", VarsayilanVar: true)
        };

        public static bool GecerliMi(string? kod) => kod is not null && Hepsi.Any(k => k.Kod == kod);
    }
}
