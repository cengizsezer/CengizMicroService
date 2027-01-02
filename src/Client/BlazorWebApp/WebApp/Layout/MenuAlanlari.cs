namespace WebApp.Layout
{
    /// <summary>
    /// Sol menünün bir satırı. <paramref name="Alt"/> doluysa satır yalnız açılan bir gruptur, adresi yoktur.
    /// </summary>
    /// <param name="Yol">Sayfa adresi (sorgusuz).</param>
    /// <param name="Izin">Satırı görmek için gereken izin (<c>perm</c> claim'i).</param>
    /// <param name="Rol">Satırı görmek için gereken rol.</param>
    /// <param name="EkOnekler">Menüde satırı olmayan ama bu satıra ait adresler (detay ve onay ekranları).</param>
    public sealed record MenuSatiri(string Ad, string Ikon, string? Yol = null, string? Izin = null, string? Rol = null,
        IReadOnlyList<MenuSatiri>? Alt = null, params string[] EkOnekler)
    {
        /// <summary>Grup, altında görünen en az bir satır varsa görünür.</summary>
        public bool Gorunur(Func<string, bool> izinVar, Func<string, bool> rolVar)
            => Alt is not null
                ? Alt.Any(a => a.Gorunur(izinVar, rolVar))
                : (Izin is null || izinVar(Izin)) && (Rol is null || rolVar(Rol));

        /// <summary>Satırın kendisi ya da (grupsa) altındaki sayfa satırları.</summary>
        public IEnumerable<MenuSatiri> Sayfalar => Alt is null ? new[] { this } : Alt.SelectMany(a => a.Sayfalar);
    }

    /// <summary>Üst banttaki bir alan sekmesi; sol menü yalnız seçili alanın satırlarını gösterir.</summary>
    /// <param name="EkOnekler">Hiçbir satıra ait olmayan ama alanı belirleyen adresler.</param>
    public sealed record MenuAlani(string Ad, IReadOnlyList<MenuSatiri> Satirlar, params string[] EkOnekler)
    {
        public IEnumerable<MenuSatiri> Sayfalar => Satirlar.SelectMany(s => s.Sayfalar);

        /// <summary>Sekmeye tıklanınca açılan sayfa: ilk görünen. Hepsi gizliyse <c>null</c>, sekme de gösterilmez.</summary>
        public string? IlkGorunenYol(Func<string, bool> izinVar, Func<string, bool> rolVar)
            => Sayfalar.FirstOrDefault(s => s.Gorunur(izinVar, rolVar))?.Yol;

        /// <summary>
        /// Alanın sol menüsü hiç yok: alan seçiliyken menü (ve telefondaki ☰) çizilmez, sayfa tüm genişliği kullanır.
        /// Tek sayfalı ama kendi içinde sekmeleri olan, geniş ekran isteyen sayfalar için (Takvim).
        /// </summary>
        public bool YanMenuYok { get; init; }

        /// <summary>Alanın sayfaları aynı seçimi adreste taşır (Analiz, Mutabakat: firma ve yıl); menüden geçişte sorgu korunur.</summary>
        public bool SorguyuTasir { get; init; }

        /// <summary>Satırın menü bağlantısı. <paramref name="suankiAdres"/> bu alandaysa ve alan sorguyu taşıyorsa sorgusu eklenir.</summary>
        public string? Baglanti(MenuSatiri satir, string suankiAdres)
        {
            var soru = suankiAdres.IndexOf('?');
            return SorguyuTasir && satir.Yol is not null && soru >= 0 && MenuAlanlari.Bul(suankiAdres)?.Alan == this
                ? satir.Yol + suankiAdres[soru..].Split('#')[0]
                : satir.Yol;
        }

        /// <summary>Kullanıcının göreceği tek sayfa varsa sol menü kendiliğinden daralır: seçilecek bir şey yok.</summary>
        public bool TekSayfali(Func<string, bool> izinVar, Func<string, bool> rolVar)
            => Sayfalar.Count(s => s.Gorunur(izinVar, rolVar)) == 1;
    }

    /// <summary>
    /// Menünün tek kaynağı: alanlar, satırlar, gizleme koşulları ve adresten alan bulma.
    /// Yeni sayfa eklemek için <see cref="Hepsi"/> listesine satır eklemek yeterli; MainLayout değişmez.
    /// Adresler burada TANIMLANMAZ, sayfaların @page adreslerine işaret eder.
    /// </summary>
    public static class MenuAlanlari
    {
        private const string Admin = "Admin";

        public static readonly IReadOnlyList<MenuAlani> Hepsi = new[]
        {
            // Kur Masası ve Firmalar bu sayfanın iç sekmeleri; ayrı adresleri yok.
            new MenuAlani("Anasayfa", new MenuSatiri[]
            {
                new("Anasayfa", "dashboard", "/anasayfa")
            }),

            // Takvim kendi iç sekmeleriyle (Takvim | Hafta | Pano | Odak) tam genişlik kullanır; sol menüsü yok.
            new MenuAlani("Takvim", new MenuSatiri[]
            {
                new("Takvim", "event", "/calendarpage", Izin: "Calendarpage.View")
            }) { YanMenuYok = true },

            // Bölüm satırları veritabanındaki bölüm kodlarıyla (musavir-hadleri.json) aynı; seçili yıl adreste taşınır.
            new MenuAlani("Müşavir", new MenuSatiri[]
            {
                // Kendi adresi var: "/musavir" olsaydı Radzen onu bütün bölümlerde de seçili gösterirdi.
                new("Genel bakış", "dashboard", "/musavir/genel", EkOnekler: "/musavir"),
                new("Gelir vergisi", "payments", "/musavir/gv"),
                new("Vergi usul (VUK)", "gavel", "/musavir/vuk"),
                new("KDV ve e-Belge", "receipt_long", "/musavir/kdv"),
                new("YMM tasdik sınırları", "verified", "/musavir/ymm"),
                new("Kurumlar vergisi istisnaları", "business", "/musavir/kv"),
                new("Ar-Ge ve teknopark", "science", "/musavir/arge"),
                new("Ücret ve SGK", "badge", "/musavir/ucret"),
                new("Damga vergisi", "approval", "/musavir/dv"),
                new("Harçlar", "account_balance", "/musavir/harc"),
                new("Emlak ve değerli konut", "home", "/musavir/emlak"),
                new("Veraset ve intikal", "family_restroom", "/musavir/viv"),
                new("Motorlu taşıtlar", "directions_car", "/musavir/mtv"),
                new("Çevre temizlik vergisi", "recycling", "/musavir/ctv"),
                new("Mali müşavirlik ücretleri", "request_quote", "/musavir/tarife"),
                new("Tebliğ PDF arşivi", "picture_as_pdf", "/musavir/arsiv")
            }) { SorguyuTasir = true },

            new MenuAlani("Firma Panosu", new MenuSatiri[]
            {
                new("İş Takip", "grid_on", "/is-takip-panosu"),
                new("Yapılacaklar", "checklist", "/yapilacaklar"),
                new("Kapanış Kontrolü", "fact_check", "/kapanis-kontrol"),
                new("Portföy", "query_stats", "/firma-portfoyu"),
                new("Dönem Klasörleri", "folder_open", "/donem-klasorleri"),
                new("Görevlerim", "assignment_ind", "/AssignedTaskPage", Izin: "Calendarpage.View")
            }),

            new MenuAlani("Beyanname", new MenuSatiri[]
            {
                new("Beyannameler", "description", Alt: new MenuSatiri[]
                {
                    new("Takip", "receipt_long", "/beyannameler/takip", Izin: "BeyannameTakip.View"),
                    new("Özet", "grid_on", "/beyannameler/ozet"),
                    new("Tanımlar", "tune", "/beyannameler/tanimlar")
                }),
                new("Beyan Çizelgesi", "table_view", "/beyannameler/cizelge"),
                new("Toplu Beyanname İndir", "download", "/beyannameler/toplu-indir"),
                new("Beyanname Arşivi", "inventory_2", "/declarationpage", Rol: Admin)
            }, "/beyannameler"),

            new MenuAlani("Mutabakat", new MenuSatiri[]
            {
                new("Aylık Mutabakat", "calendar_view_month", "/aylik-mutabakat"),
                new("Bordro Mutabakatı", "rule", "/bordro-mutabakati")
            }) { SorguyuTasir = true },

            new MenuAlani("Raporlar", new MenuSatiri[]
            {
                new("Firma Kontrol", "fact_check", "/firmakontrol", EkOnekler: "/firma-kontrol")
            }),

            // Raporlar'da yüklü mizanı okur; kendi yüklemesi yoktur.
            new MenuAlani("Analiz", new MenuSatiri[]
            {
                new("Dikey Yüzdeler", "percent", "/analiz/dikey-yuzdeler"),
                new("Yatay Yüzdeler", "compare_arrows", "/analiz/yatay-yuzdeler"),
                new("Finansal Oranlar", "water_drop", "/analiz/finansal-oranlar")
            }) { SorguyuTasir = true },

            new MenuAlani("Finans", new MenuSatiri[]
            {
                new("Banka Otomasyon", "account_balance_wallet", Alt: new MenuSatiri[]
                {
                    new("Aktar", "upload_file", "/banka-otomasyon/aktar", EkOnekler: "/banka-otomasyon/onay"),
                    new("Tanımlar", "settings", "/banka-otomasyon/tanimlar")
                }),
                new("Banka Takibi", "fact_check", "/finans/banka-takibi"),
                new("Banka Tanımları", "account_balance", "/finans/banka-tanimlari")
            }, "/banka-otomasyon"),

            // Hesaplayıcılar; sıra HesaplamaSekmesi.Hepsi ile aynı.
            new MenuAlani("Hesaplamalar", new MenuSatiri[]
            {
                new("Bordro Hesaplaması", "payments", "/hesaplamalar/bordro"),
                new("Finansman Gider Kısıtlaması", "percent", "/hesaplamalar/finansman-gider-kisitlamasi"),
                new("Örtülü Sermaye", "account_balance", "/hesaplamalar/ortulu-sermaye")
            }, "/hesaplamalar"),

            new MenuAlani("Bilgi", new MenuSatiri[]
            {
                new("Mevzuat Grafiği", "hub", "/mevzuat-grafigi"),
                new("Ticaret Sicil İşlemleri", "gavel", "/ticaret-sicil")
            }),

            new MenuAlani("Ayarlar", new MenuSatiri[]
            {
                new("Yönetim", "admin_panel_settings", Alt: new MenuSatiri[]
                {
                    new("Firmalarım", "business", "/yonetim/firmalar"),
                    new("Mükellefler", "groups", "/yonetim/mukellefler"),
                    new("Personel Mailleri", "mail", "/yonetim/personel-mailleri"),
                    new("Vergi Takvimi", "event_note", "/yonetim/vergi-takvimi"),
                    new("Sistemler", "apps", "/yonetim/sistemler"),
                    new("İş Kategorileri", "category", "/yonetim/is-kategorileri"),
                    new("Checklist Şablonları", "playlist_add_check", "/yonetim/checklist-sablonlari"),
                    new("Parolalar", "key", "/yonetim/parolalar"),
                    // Ajan yönetimi rolde değil izinde (KARARLAR §131); sayfa aynı izni kendi de sorguluyor.
                    new("Ajanlar", "smart_toy", "/yonetim/ajanlar", Izin: "AjanYonetimi.View"),
                    new("Gerekli Programlar", "install_desktop", "/yonetim/gerekli-programlar"),
                    new("Admin", "manage_accounts", "/admin/users", Rol: Admin)
                }),
                new("Şirket", "business_center", Alt: new MenuSatiri[]
                {
                    new("Şirket Evrakları", "book", "/companydocspage", Rol: Admin),
                    new("Personel (eski)", "group", "/personel", Rol: Admin)
                }),
                new("Muhasebe", "account_tree", Alt: new MenuSatiri[]
                {
                    new("Hesap Planı", "account_tree", "/muhasebe/hesap-plani")
                })
            })
        };

        /// <summary>Menüde kullanılan bütün izinler.</summary>
        public static readonly IReadOnlyList<string> Izinler =
            Hepsi.SelectMany(a => a.Sayfalar).Select(s => s.Izin).OfType<string>().Distinct().ToList();

        /// <summary>
        /// Adresin ait olduğu alan ve satır. En uzun eşleşen adres kazanır, adresteki sorgu
        /// dikkate alınmaz. Menüde karşılığı olmayan adreste (eski sayfalar, 404) <c>null</c> döner, seçili alan değişmez.
        /// </summary>
        /// <param name="adres">Kökten başlayan adres: <c>/firmakontrol/5?sekme=vergi</c>.</param>
        public static (MenuAlani Alan, MenuSatiri? Satir)? Bul(string adres)
        {
            var yol = adres.Split('#', '?')[0].TrimEnd('/');

            (MenuAlani, MenuSatiri?)? en = null;
            var enPuan = 0;

            void Dene(string aday, MenuAlani alan, MenuSatiri? satir)
            {
                if (!Altinda(yol, aday)) return;
                if (aday.Length <= enPuan) return;
                enPuan = aday.Length;
                en = (alan, satir);
            }

            foreach (var alan in Hepsi)
            {
                foreach (var satir in alan.Sayfalar)
                {
                    Dene(satir.Yol!, alan, satir);
                    foreach (var onek in satir.EkOnekler) Dene(onek, alan, satir);
                }
                foreach (var onek in alan.EkOnekler) Dene(onek, alan, null);
            }
            return en;
        }

        /// <summary>Yalnız tam adres parçası sayılır: <c>/firmakontrol</c>, <c>/firmakontrolx</c>'i kapsamaz.</summary>
        private static bool Altinda(string yol, string onek)
            => yol.StartsWith(onek, StringComparison.OrdinalIgnoreCase)
               && (yol.Length == onek.Length || yol[onek.Length] == '/');
    }
}
