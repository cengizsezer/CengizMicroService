using System.Globalization;
using CatalogService.Api.Features.BeyanCizelgesi.Domain;
using CatalogService.Api.Features.BeyanCizelgesi.Dtos;
using CatalogService.Api.Features.BeyannameIndirme;
using CatalogService.Api.Features.Firmalar.Domain;

namespace CatalogService.Api.Features.BeyanCizelgesi.Services
{
    /// <summary>
    /// Beyan Çizelgesi kurallarının TEK yeri. <b>Saf</b>: veritabanı bilmez, listeleri alır çizelgeyi verir.
    /// <list type="bullet">
    /// <item>Firmada var mı: <see cref="FirmadaVarMi"/> (ayar kaydı yoksa <see cref="VarsayilanVar"/>).</item>
    /// <item>Hücrenin kayıtsız durumu: <see cref="VarsayilanDurum"/> (3 aylık muhtasar → çeyrek dışı 1003A BuDonemYok).</item>
    /// <item>Sayaçlar ve yüzde: yalnız firmada VAR olan hücreler sayılır; BuDonemYok paydaya girmez.</item>
    /// </list>
    /// Muhtasar dönemi ve e-defter bilgisi Firma kaydından okunur, burada kopyalanmaz.
    /// </summary>
    public static class BeyanCizelgesiKurucu
    {
        /// <summary>Çizelgenin bir firma satırı için ihtiyaç duyduğu Firma bilgileri.</summary>
        public sealed record FirmaBilgi(int Id, string Unvan, MuhtasarDonemi MuhtasarDonemi, bool? EDefter);

        /// <summary>
        /// Ayar kaydı yokken "bu firmada var mı". KDV2, Gekap ve 1003B hiçbir firmada varsayılan değil;
        /// E-Defter yalnız firma sicilinde e-defter açıkça "hayır" ise yok (girilmemişse var sayılır).
        /// </summary>
        public static bool VarsayilanVar(string beyanKodu, bool? eDefter)
        {
            if (beyanKodu == BeyanKolonlari.EDefter) return eDefter != false;
            return BeyanKolonlari.Hepsi.First(k => k.Kod == beyanKodu).VarsayilanVar;
        }

        /// <param name="ayar">Firmanın bu kod için ayar kaydı (sapma); yoksa <c>null</c>.</param>
        /// <param name="gibde">Bu dönemin beyannamesi GİB'den indiyse, elle "yok" denmemiş hücre açılır.</param>
        public static bool FirmadaVarMi(string beyanKodu, bool? eDefter, bool? ayar, bool gibde = false)
            => ayar ?? (gibde || VarsayilanVar(beyanKodu, eDefter));

        /// <summary>GİB'in tür yazısından sütun kodu; çizelgede karşılığı yoksa null.</summary>
        public static string? GibKolonu(string tur) => TakipBaglayici.AnaKod(tur) switch
        {
            "0015" => BeyanKolonlari.Kdv1,
            "4017" => BeyanKolonlari.Kdv2,
            "0003" => BeyanKolonlari.Muhtasar1003A,
            "0040" => BeyanKolonlari.Damga,
            _ => null
        };

        /// <summary>
        /// Kayıt yokken hücrenin durumu. Muhtasarı 3 aylık firmada 1003A yalnız çeyrek sonu aylarında
        /// (Mart, Haziran, Eylül, Aralık) beklenir; diğer aylarda "Bu dönem yok" hesaplanır (saklanmaz).
        /// Muhtasar dönemi seçilmemişse aylık sayılır.
        /// </summary>
        /// <param name="gibde">Bu firma, dönem ve tür için GİB'den onaylı beyanname inmiş: varsayılan Verildi olur.</param>
        public static BeyanDurumu VarsayilanDurum(string beyanKodu, MuhtasarDonemi muhtasar, int ay, bool gibde = false)
            => gibde ? BeyanDurumu.Verildi
                : beyanKodu == BeyanKolonlari.Muhtasar1003A && muhtasar == MuhtasarDonemi.UcAylik && ay % 3 != 0
                ? BeyanDurumu.BuDonemYok
                : BeyanDurumu.Bekliyor;

        /// <summary>Tıklama döngüsü: Bekliyor → Taslak → Verildi → Problem → BuDonemYok → Bekliyor.</summary>
        public static BeyanDurumu Sonraki(BeyanDurumu durum) => durum switch
        {
            BeyanDurumu.Bekliyor => BeyanDurumu.Taslak,
            BeyanDurumu.Taslak => BeyanDurumu.Verildi,
            BeyanDurumu.Verildi => BeyanDurumu.Problem,
            BeyanDurumu.Problem => BeyanDurumu.BuDonemYok,
            _ => BeyanDurumu.Bekliyor
        };

        public static string MuhtasarAdi(MuhtasarDonemi m) => m switch
        {
            MuhtasarDonemi.Aylik => "Aylık",
            MuhtasarDonemi.UcAylik => "3 Aylık",
            _ => string.Empty
        };

        public static CizelgeDto Kur(
            int yil,
            int ay,
            IReadOnlyList<FirmaBilgi> firmalar,
            IReadOnlyDictionary<(int FirmaId, string Kod), bool> ayarlar,
            IReadOnlyList<BeyanDurumKaydi> kayitlar,
            IReadOnlyDictionary<int, string> notlar,
            IReadOnlyDictionary<(int FirmaId, string Kod), DateTime>? gib = null)
        {
            var kayit = kayitlar.Where(k => k.Yil == yil && k.Ay == ay)
                                .GroupBy(k => (k.FirmaId, k.BeyanKodu))
                                .ToDictionary(g => g.Key, g => g.First().Durum);

            var cizelge = new CizelgeDto { Yil = yil, Ay = ay };
            var kolonSayaclari = BeyanKolonlari.Hepsi.ToDictionary(k => k.Kod, _ => new SayacDto());
            var genel = new SayacDto();

            var tr = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true);
            foreach (var firma in firmalar.OrderBy(f => f.Unvan, tr).ThenBy(f => f.Id))
            {
                var satir = new SatirDto
                {
                    FirmaId = firma.Id,
                    Unvan = firma.Unvan,
                    Muhtasar = MuhtasarAdi(firma.MuhtasarDonemi),
                    EDefter = firma.EDefter,
                    Not = notlar.TryGetValue(firma.Id, out var not) ? not : null
                };

                foreach (var kolon in BeyanKolonlari.Hepsi)
                {
                    DateTime? gibYukleme = gib is not null && gib.TryGetValue((firma.Id, kolon.Kod), out var z) ? z : null;
                    var var_ = FirmadaVarMi(kolon.Kod, firma.EDefter,
                        ayarlar.TryGetValue((firma.Id, kolon.Kod), out var a) ? a : null, gibYukleme is not null);
                    var kayitli = kayit.TryGetValue((firma.Id, kolon.Kod), out var d);
                    var hucre = new HucreDto
                    {
                        Kod = kolon.Kod,
                        Var = var_,
                        Durum = kayitli ? d : VarsayilanDurum(kolon.Kod, firma.MuhtasarDonemi, ay, gibYukleme is not null),
                        Otomatik = !kayitli,
                        GibYukleme = gibYukleme,
                        GibFarki = gibYukleme is not null && (!var_ || (kayitli && d != BeyanDurumu.Verildi))
                    };
                    satir.Hucreler.Add(hucre);

                    // Firmada olmayan beyanname hiçbir sayaca girmez (geçmiş kaydı olsa da).
                    if (!hucre.Var) continue;
                    Say(kolonSayaclari[kolon.Kod], hucre.Durum);
                    Say(genel, hucre.Durum);
                    if (hucre.Durum is BeyanDurumu.Bekliyor or BeyanDurumu.Taslak or BeyanDurumu.Problem) satir.EksikVar = true;
                    if (hucre.Durum == BeyanDurumu.Problem) satir.ProblemVar = true;
                }

                cizelge.Satirlar.Add(satir);
            }

            foreach (var kolon in BeyanKolonlari.Hepsi)
                cizelge.Kolonlar.Add(new KolonDto { Kod = kolon.Kod, Ad = kolon.Ad, Sayac = Tamamla(kolonSayaclari[kolon.Kod]) });
            cizelge.Ozet = Tamamla(genel);
            return cizelge;
        }

        private static void Say(SayacDto s, BeyanDurumu durum)
        {
            switch (durum)
            {
                case BeyanDurumu.Verildi: s.Verildi++; break;
                case BeyanDurumu.Taslak: s.Taslak++; break;
                case BeyanDurumu.Problem: s.Problem++; break;
                case BeyanDurumu.BuDonemYok: s.BuDonemYok++; break;
                default: s.Bekliyor++; break;
            }
        }

        /// <summary>Payda = Verildi + Taslak + Problem + Bekliyor (BuDonemYok hariç); yüzde en yakın tam sayıya.</summary>
        private static SayacDto Tamamla(SayacDto s)
        {
            s.Payda = s.Verildi + s.Taslak + s.Problem + s.Bekliyor;
            s.Yuzde = s.Payda == 0 ? 0 : (int)Math.Round(100.0 * s.Verildi / s.Payda, MidpointRounding.AwayFromZero);
            return s;
        }
    }
}
