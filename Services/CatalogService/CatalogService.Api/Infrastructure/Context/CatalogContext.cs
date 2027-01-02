using CatalogService.Api.Features.AccountPlan;
using CatalogService.Api.Features.Banka.Domain;
using CatalogService.Api.Features.Declarations.Entities;
using CatalogService.Api.Features.Education.Domain;
using CatalogService.Api.Features.Expenses.Domain;
using CatalogService.Api.Features.Firmalar.Domain;
using CatalogService.Api.Features.Jobs.Domain;
using CatalogService.Api.Features.KdvBeyanname.Domain;
using CatalogService.Api.Features.Mukellefler.Domain;
using CatalogService.Api.Features.Payment.Entities;
using CatalogService.Api.Features.PersonnelEmails.Domain;
using CatalogService.Api.Features.Payroll.Entities;
using CatalogService.Api.Features.Payroll.Persistence.Configurations;
using CatalogService.Api.Features.Vehicles.Domain;
using CatalogService.Api.Infrastructure.Accessor;
using CatalogService.Api.Infrastructure.Domain;
using CatalogService.Api.Infrastructure.EntityConfigurations;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Threading.Tasks;

namespace CatalogService.Api.Infrastructure.Context
{
    public class CatalogContext : DbContext
    {
        public const string DEFAULT_SCHEMA = "catalog";
        private readonly IHttpCurrentTenant _tenant;
        public CatalogContext(DbContextOptions<CatalogContext> options, IHttpCurrentTenant tenant): base(options) => _tenant = tenant;
       

        public DbSet<Expense> Expenses { get; set; }
        public DbSet<ReceiptItem> ReceiptItems { get; set; }
        public DbSet<ProductDetail> ProductDetails { get; set; }
        public DbSet<AccountingCode> AccountingCodes { get; set; }
        public DbSet<Personnel> Personnels { get; set; }
        public DbSet<Vehicle> Vehicles { get; set; }
        public DbSet<EducationItem> EducationItems { get; set; } = default!;
        public DbSet<Job> Jobs { get; set; } = default!;
        public DbSet<JobAssignment> JobAssignments { get; set; } = default!;
        public DbSet<JobAttachment> JobAttachments { get; set; } = default!;

        // Personel mail eşlemesi (global; tenant'a bağlı değil)
        public DbSet<PersonnelEmail> PersonnelEmails => Set<PersonnelEmail>();
        public DbSet<Declaration> Declarations { get; set; }
        public DbSet<CustomerCompany> CustomerCompanies => Set<CustomerCompany>();

        /// <summary>Beyanname türü tanımları (global): özet matrisinin kolonları buradan gelir.</summary>
        public DbSet<BeyannameTuru> BeyannameTurleri => Set<BeyannameTuru>();

        /// <summary>Beyanname belgeleri (tahakkuk/beyanname/dekont); dosyanın kendisi FileApiService'te.</summary>
        public DbSet<BeyannameEk> BeyannameEkleri => Set<BeyannameEk>();

        /// <summary>Takip kaydı ↔ programın GİB'den indirdiği belge.</summary>
        public DbSet<TakipBelgesi> TakipBelgeleri => Set<TakipBelgesi>();

        // Firma Bilgileri: kapsam catalog.Firmalar.Id, global query filter yok
        // (kapsam her sorguda görünür yazılıyor — Banka Otomasyon'daki karar).
        public DbSet<Features.FirmaBilgileri.Domain.FirmaSicilBilgisi> FirmaSicilBilgileri
            => Set<Features.FirmaBilgileri.Domain.FirmaSicilBilgisi>();

        public DbSet<Features.FirmaBilgileri.Domain.FirmaOrtak> FirmaOrtaklari
            => Set<Features.FirmaBilgileri.Domain.FirmaOrtak>();

        public DbSet<Features.FirmaBilgileri.Domain.FirmaImzaYetkilisi> FirmaImzaYetkilileri
            => Set<Features.FirmaBilgileri.Domain.FirmaImzaYetkilisi>();

        public DbSet<Features.FirmaBilgileri.Domain.FirmaBelgesi> FirmaBelgeleri
            => Set<Features.FirmaBilgileri.Domain.FirmaBelgesi>();

        // Anasayfa Takip kartı: notlar ve olay kaydı (yalnız yazma işlemleri).
        public DbSet<Features.Anasayfa.Domain.FirmaNotu> FirmaNotlari
            => Set<Features.Anasayfa.Domain.FirmaNotu>();

        public DbSet<Features.Anasayfa.Domain.FirmaOlayKaydi> FirmaOlayKayitlari
            => Set<Features.Anasayfa.Domain.FirmaOlayKaydi>();

        // Firma işleri + Yapılacaklar: özel işler, yasal takvim, tek tamamlama tablosu.
        public DbSet<Features.Yapilacaklar.Domain.FirmaIsi> FirmaIsleri
            => Set<Features.Yapilacaklar.Domain.FirmaIsi>();

        public DbSet<Features.Yapilacaklar.Domain.VergiTakvimi> VergiTakvimi
            => Set<Features.Yapilacaklar.Domain.VergiTakvimi>();

        public DbSet<Features.Yapilacaklar.Domain.IsTamamlama> IsTamamlamalari
            => Set<Features.Yapilacaklar.Domain.IsTamamlama>();

        // İş prosedürü (Prompt 8): alıcılar ve işe ait ekler.
        public DbSet<Features.Yapilacaklar.Domain.FirmaIsiAlicisi> FirmaIsiAlicilari
            => Set<Features.Yapilacaklar.Domain.FirmaIsiAlicisi>();

        public DbSet<Features.Yapilacaklar.Domain.FirmaIsiEki> FirmaIsiEkleri
            => Set<Features.Yapilacaklar.Domain.FirmaIsiEki>();

        // Dönem panosu (Prompt 10): tamamlamanın dönem ekleri.
        public DbSet<Features.Yapilacaklar.Domain.IsTamamlamaEki> IsTamamlamaEkleri
            => Set<Features.Yapilacaklar.Domain.IsTamamlamaEki>();

        // Takip panosu (Prompt 14): iş bazında tarif ve tarifin (prosedür türü) ekleri.
        public DbSet<Features.Yapilacaklar.Domain.IsTarifi> IsTarifleri
            => Set<Features.Yapilacaklar.Domain.IsTarifi>();

        public DbSet<Features.Yapilacaklar.Domain.IsTarifiEki> IsTarifiEkleri
            => Set<Features.Yapilacaklar.Domain.IsTarifiEki>();

        // Firma Panosu Aşama 2: iş kategorileri (global) ve yasal işler için mükellefiyet kodu eşlemesi.
        public DbSet<Features.Yapilacaklar.Domain.IsKategorisi> IsKategorileri
            => Set<Features.Yapilacaklar.Domain.IsKategorisi>();

        public DbSet<Features.Yapilacaklar.Domain.MukellefiyetKategorisi> MukellefiyetKategorileri
            => Set<Features.Yapilacaklar.Domain.MukellefiyetKategorisi>();

        // Firma Panosu Aşama 3: checklist şablonları (global iş tanımı paketleri).
        public DbSet<Features.Yapilacaklar.Domain.ChecklistSablonu> ChecklistSablonlari
            => Set<Features.Yapilacaklar.Domain.ChecklistSablonu>();

        public DbSet<Features.Yapilacaklar.Domain.ChecklistSablonMaddesi> ChecklistSablonMaddeleri
            => Set<Features.Yapilacaklar.Domain.ChecklistSablonMaddesi>();

        // Firma Portföyü: firmanın aylık mizanları (Firma Kontrol'ün yıllık mizanlarından ayrı).
        public DbSet<Features.FirmaPortfoyu.Domain.AylikMizan> AylikMizanlar
            => Set<Features.FirmaPortfoyu.Domain.AylikMizan>();

        public DbSet<Features.FirmaPortfoyu.Domain.AylikMizanSatiri> AylikMizanSatirlari
            => Set<Features.FirmaPortfoyu.Domain.AylikMizanSatiri>();

        // Firma Panosu → Dönem Klasörleri: her tarama yeni kayıt
        public DbSet<Features.FirmaKlasorleri.Domain.FirmaKlasorTarama> FirmaKlasorTaramalari
            => Set<Features.FirmaKlasorleri.Domain.FirmaKlasorTarama>();

        // Yönetim › Parolalar: Entegratör / Dijital VD / SGK girişleri (şifreler şifreli) + erişim kaydı.
        public DbSet<Features.Parolalar.Domain.Parola> Parolalar
            => Set<Features.Parolalar.Domain.Parola>();

        public DbSet<Features.Parolalar.Domain.ParolaErisimKaydi> ParolaErisimKayitlari
            => Set<Features.Parolalar.Domain.ParolaErisimKaydi>();

        // Takip panosu (Prompt 14): firmanın kişileri — alıcılar KisiId ile bağlanır.
        public DbSet<Features.Yapilacaklar.Domain.Kisi> Kisiler
            => Set<Features.Yapilacaklar.Domain.Kisi>();

        // Kullanılan sistemler (Prompt 9): ortak sistem listesi + firma atamaları.
        public DbSet<Features.Sistemler.Domain.Sistem> Sistemler
            => Set<Features.Sistemler.Domain.Sistem>();

        public DbSet<Features.Sistemler.Domain.FirmaSistemi> FirmaSistemleri
            => Set<Features.Sistemler.Domain.FirmaSistemi>();

        // Müşavir: yıllık hadler, kural notları, tebliğler ve düzeltme geçmişi (global).
        public DbSet<Features.Musavir.MusavirYil> MusavirYillari => Set<Features.Musavir.MusavirYil>();
        public DbSet<Features.Musavir.MusavirBolum> MusavirBolumleri => Set<Features.Musavir.MusavirBolum>();
        public DbSet<Features.Musavir.MusavirBelge> MusavirBelgeleri => Set<Features.Musavir.MusavirBelge>();
        public DbSet<Features.Musavir.MusavirKart> MusavirKartlari => Set<Features.Musavir.MusavirKart>();
        public DbSet<Features.Musavir.MusavirIcerik> MusavirIcerikleri => Set<Features.Musavir.MusavirIcerik>();
        public DbSet<Features.Musavir.MusavirKalem> MusavirKalemleri => Set<Features.Musavir.MusavirKalem>();
        public DbSet<Features.Musavir.MusavirDeger> MusavirDegerleri => Set<Features.Musavir.MusavirDeger>();
        public DbSet<Features.Musavir.MusavirGecmis> MusavirGecmisi => Set<Features.Musavir.MusavirGecmis>();

        // Bordro parametre ekranı: yalnız taslak değerler. Hesap buradan okumaz.
        public DbSet<Features.Payroll.Parametreler.BordroParametreDegeri> BordroParametreDegerleri => Set<Features.Payroll.Parametreler.BordroParametreDegeri>();
        public DbSet<Features.Payroll.Parametreler.BordroParametreGecmisi> BordroParametreGecmisi => Set<Features.Payroll.Parametreler.BordroParametreGecmisi>();

        public DbSet<AccountNode> AccountNodes => Set<AccountNode>();

        public DbSet<PayrollParameter> PayrollParameters => Set<PayrollParameter>();
        public DbSet<PayrollTaxBracket> PayrollTaxBrackets => Set<PayrollTaxBracket>();
        public DbSet<PayrollDisabilityExemption> PayrollDisabilityExemptions => Set<PayrollDisabilityExemption>();
        public DbSet<SeedHistory> SeedHistories => Set<SeedHistory>();
        public DbSet<TaxPaymentEntity> TaxPayments { get; set; }
        public DbSet<PayrollLawType> PayrollLawTypes { get; set; }

        public DbSet<Firma> Firmalar => Set<Firma>();
        public DbSet<Mukellef> Mukellefler => Set<Mukellef>();

        // Banka modülü (Banka Tanımları + Banka Takibi)
        public DbSet<Hesap> Hesaplar => Set<Hesap>();
        public DbSet<IslemKaydi> IslemKayitlari => Set<IslemKaydi>();
        public DbSet<Not> HesapNotlari => Set<Not>();

        // KDV Beyannamesi modülü
        public DbSet<KdvBeyannameTarama> KdvBeyannameTaramalar => Set<KdvBeyannameTarama>();
        public DbSet<GelenFatura> GelenFaturalar => Set<GelenFatura>();
        public DbSet<KdvBeyannameYevmiye> KdvBeyannameYevmiye => Set<KdvBeyannameYevmiye>();
        public DbSet<KdvBeyannameMizan> KdvBeyannameMizan => Set<KdvBeyannameMizan>();
        public DbSet<GelenFaturaPdf> GelenFaturaPdfleri => Set<GelenFaturaPdf>();
        public DbSet<AppSetting> AppSettings => Set<AppSetting>();
        public DbSet<Duzenleyen> Duzenleyenler => Set<Duzenleyen>();

        // Firma Kontrol / Raporlar modülü — kontrol maddelerinin firma-bazlı durumu + özel maddeler
        public DbSet<Features.FirmaKontrol.Domain.FirmaKontrolMadde> FirmaKontrolMaddeler => Set<Features.FirmaKontrol.Domain.FirmaKontrolMadde>();

        // Firma Kontrol / Raporlar modülü — ham mizan satırları (firma + dönem + yıl bazında)
        public DbSet<Features.FirmaKontrol.Domain.FirmaKontrolMizanSatir> FirmaKontrolMizanSatirlari => Set<Features.FirmaKontrol.Domain.FirmaKontrolMizanSatir>();

        // Firma Kontrol / Raporlar modülü — mizan hesap kırılım ağacı (firma + dönem + yıl;
        // düğümler tek JSON listesi hâlinde, ham satırların yanında). Hiçbir toplama girmez.
        public DbSet<Features.FirmaKontrol.Domain.FirmaKontrolMizanAgac> FirmaKontrolMizanAgaclari => Set<Features.FirmaKontrol.Domain.FirmaKontrolMizanAgac>();

        // Firma Kontrol / Bordro Mutabakatı — yüklenen bordro icmali (firma + yıl + ay) ve
        // firma başına hesap eşlemesi. Mutabakat sonucu saklanmaz, istekte hesaplanır.
        public DbSet<Features.FirmaKontrol.BordroMutabakat.Domain.BordroIcmalAy> BordroIcmalAylari => Set<Features.FirmaKontrol.BordroMutabakat.Domain.BordroIcmalAy>();
        public DbSet<Features.FirmaKontrol.BordroMutabakat.Domain.BordroHesapEslemesiKaydi> BordroHesapEslemeleri => Set<Features.FirmaKontrol.BordroMutabakat.Domain.BordroHesapEslemesiKaydi>();

        // Mutabakat — firma ve yılın ortak Luca muavini; bütün mutabakatlar bunu okur.
        public DbSet<Features.FirmaKontrol.LucaMuavin.Domain.LucaMuavini> LucaMuavinleri => Set<Features.FirmaKontrol.LucaMuavin.Domain.LucaMuavini>();
        public DbSet<Features.FirmaKontrol.LucaMuavin.Domain.LucaMuavinSatiri> LucaMuavinSatirlari => Set<Features.FirmaKontrol.LucaMuavin.Domain.LucaMuavinSatiri>();

        // Mutabakat / Aylık Mutabakat — elle girilen beyan tutarları ve ekstre bakiyeleri.
        public DbSet<Features.FirmaKontrol.AylikMutabakat.Domain.AylikBeyanTutari> AylikBeyanTutarlari => Set<Features.FirmaKontrol.AylikMutabakat.Domain.AylikBeyanTutari>();
        public DbSet<Features.FirmaKontrol.AylikMutabakat.Domain.MuhtasarBeyani> MuhtasarBeyanlari => Set<Features.FirmaKontrol.AylikMutabakat.Domain.MuhtasarBeyani>();
        public DbSet<Features.FirmaKontrol.AylikMutabakat.Domain.AylikEkstreBakiyesi> AylikEkstreBakiyeleri => Set<Features.FirmaKontrol.AylikMutabakat.Domain.AylikEkstreBakiyesi>();

        // Firma Kontrol / Etiket sistemi — boyut / değer / kural TANIMLARI.
        // Dönemden bağımsızdır (Yil kolonu yok) ve türetilmiş veri saklanmaz:
        // hangi düğüme hangi etiketin düştüğü çalışma zamanında hesaplanır.
        public DbSet<Features.FirmaKontrol.Domain.EtiketBoyutu> EtiketBoyutlari => Set<Features.FirmaKontrol.Domain.EtiketBoyutu>();
        public DbSet<Features.FirmaKontrol.Domain.EtiketDegeri> EtiketDegerleri => Set<Features.FirmaKontrol.Domain.EtiketDegeri>();
        public DbSet<Features.FirmaKontrol.Domain.EtiketKurali> EtiketKurallari => Set<Features.FirmaKontrol.Domain.EtiketKurali>();

        // Firma Kontrol / Raporlar modülü — mizan hesap satırlarına yazılan gerekçe notları
        public DbSet<Features.FirmaKontrol.Domain.MizanNotu> MizanNotlari => Set<Features.FirmaKontrol.Domain.MizanNotu>();

        // Firma Panosu → Kapanış Kontrolü: kalem tanımı, firmaya atama, firma + ay durumu.
        public DbSet<Features.KapanisKontrol.Domain.KontrolKalemi> KontrolKalemleri => Set<Features.KapanisKontrol.Domain.KontrolKalemi>();
        public DbSet<Features.KapanisKontrol.Domain.FirmaKontrolKalemi> FirmaKontrolKalemleri => Set<Features.KapanisKontrol.Domain.FirmaKontrolKalemi>();
        public DbSet<Features.KapanisKontrol.Domain.AylikKapanisKontrol> AylikKapanisKontrolleri => Set<Features.KapanisKontrol.Domain.AylikKapanisKontrol>();

        // Firma Kontrol / Raporlar modülü — vergi paneli girdileri (firma + dönem + yıl bazında)
        public DbSet<Features.FirmaKontrol.Domain.FirmaKontrolVergi> FirmaKontrolVergiler => Set<Features.FirmaKontrol.Domain.FirmaKontrolVergi>();

        // Firma Kontrol / Kurumlar vergisi beyannamesi — kalem katalogu (firmadan bağımsız)
        public DbSet<Features.FirmaKontrol.Domain.VergiKalemi> VergiKalemleri => Set<Features.FirmaKontrol.Domain.VergiKalemi>();

        // Firma Kontrol / Kurumlar vergisi beyannamesi — firma + dönem bazında girdiler
        public DbSet<Features.FirmaKontrol.Domain.VergiHesaplama> VergiHesaplamalar => Set<Features.FirmaKontrol.Domain.VergiHesaplama>();
        public DbSet<Features.FirmaKontrol.Domain.VergiHesaplamaSatir> VergiHesaplamaSatirlari => Set<Features.FirmaKontrol.Domain.VergiHesaplamaSatir>();
        public DbSet<Features.FirmaKontrol.Domain.GecmisYilZarari> GecmisYilZararlari => Set<Features.FirmaKontrol.Domain.GecmisYilZarari>();

        // Ticaret Sicil İşlemleri modülü (ortak referans içerik; tenant'a bağlı değil)
        public DbSet<Features.TicaretSicil.Domain.TicaretSicilIslem> TicaretSicilIslemler => Set<Features.TicaretSicil.Domain.TicaretSicilIslem>();
        public DbSet<Features.TicaretSicil.Domain.TicaretSicilAdim> TicaretSicilAdimlar => Set<Features.TicaretSicil.Domain.TicaretSicilAdim>();
        public DbSet<Features.TicaretSicil.Domain.TicaretSicilEk> TicaretSicilEkler => Set<Features.TicaretSicil.Domain.TicaretSicilEk>();

        // Mevzuat Notları modülü (ortak referans içerik; tenant'a bağlı değil)
        public DbSet<Features.MevzuatNotlari.Domain.MevzuatNotu> MevzuatNotlari => Set<Features.MevzuatNotlari.Domain.MevzuatNotu>();

        // Mevzuat Grafiği modülü (ortak referans içerik; tenant'a bağlı değil)
        public DbSet<Features.MevzuatGrafigi.Domain.MevzuatKart> MevzuatKartlar => Set<Features.MevzuatGrafigi.Domain.MevzuatKart>();
        public DbSet<Features.MevzuatGrafigi.Domain.MevzuatBaglanti> MevzuatBaglantilar => Set<Features.MevzuatGrafigi.Domain.MevzuatBaglanti>();
        public DbSet<Features.MevzuatGrafigi.Domain.MevzuatDislama> MevzuatDislamalar => Set<Features.MevzuatGrafigi.Domain.MevzuatDislama>();
        public DbSet<Features.MevzuatGrafigi.Domain.MevzuatTuval> MevzuatTuvaller => Set<Features.MevzuatGrafigi.Domain.MevzuatTuval>();
        public DbSet<Features.MevzuatGrafigi.Domain.MevzuatTuvalKarti> MevzuatTuvalKartlari => Set<Features.MevzuatGrafigi.Domain.MevzuatTuvalKarti>();
        public DbSet<Features.MevzuatGrafigi.Domain.MevzuatSartTakip> MevzuatSartTakipleri => Set<Features.MevzuatGrafigi.Domain.MevzuatSartTakip>();

        // SMMM Takip modülü (ortak referans içerik; tenant'a bağlı değil)
        public DbSet<Features.SmmmTakip.Domain.SmmmKonu> SmmmKonular => Set<Features.SmmmTakip.Domain.SmmmKonu>();
        public DbSet<Features.SmmmTakip.Domain.SmmmHad> SmmmHadler => Set<Features.SmmmTakip.Domain.SmmmHad>();
        public DbSet<Features.SmmmTakip.Domain.SmmmHadDegeri> SmmmHadDegerleri => Set<Features.SmmmTakip.Domain.SmmmHadDegeri>();

        // Finansman gider kısıtlaması — yıl bazlı kısıtlama oranı (ortak referans; tenant'a bağlı değil)
        public DbSet<Features.FinansmanGiderKisitlamasi.Domain.FinansmanKisitlamaOrani> FinansmanKisitlamaOranlari
            => Set<Features.FinansmanGiderKisitlamasi.Domain.FinansmanKisitlamaOrani>();

        // Muhasebe modülü (Hesap Planı + Fiş/Yevmiye) — firma (tenant) bazlı
        public DbSet<Features.Muhasebe.Domain.KodMaskesi> KodMaskeleri => Set<Features.Muhasebe.Domain.KodMaskesi>();
        public DbSet<Features.Muhasebe.Domain.HesapPlani> HesapPlanlari => Set<Features.Muhasebe.Domain.HesapPlani>();
        public DbSet<Features.Muhasebe.Domain.MasrafMerkezi> MasrafMerkezleri => Set<Features.Muhasebe.Domain.MasrafMerkezi>();
        public DbSet<Features.Muhasebe.Domain.Fis> Fisler => Set<Features.Muhasebe.Domain.Fis>();
        public DbSet<Features.Muhasebe.Domain.FisSatir> FisSatirlar => Set<Features.Muhasebe.Domain.FisSatir>();

        // Banka Ekstresi İşleme modülü — firma bazlı tablolar (catalog.Firmalar.Id)
        public DbSet<Features.BankaEkstre.Domain.BankaHesabi> EkstreBankaHesaplari => Set<Features.BankaEkstre.Domain.BankaHesabi>();
        public DbSet<Features.BankaEkstre.Domain.EkstreYukleme> EkstreYuklemeler => Set<Features.BankaEkstre.Domain.EkstreYukleme>();
        public DbSet<Features.BankaEkstre.Domain.EkstreSatiri> EkstreSatirlari => Set<Features.BankaEkstre.Domain.EkstreSatiri>();
        public DbSet<Features.BankaEkstre.Domain.HesapEslesmesi> EkstreHesapEslesmeleri => Set<Features.BankaEkstre.Domain.HesapEslesmesi>();
        public DbSet<Features.BankaEkstre.Domain.HesapPlaniKaydi> EkstreHesapPlani => Set<Features.BankaEkstre.Domain.HesapPlaniKaydi>();

        /// <summary>Kişi → hesap yönlendirmeleri; kimin ortak, kimin personel olduğu firmaya özeldir.</summary>
        public DbSet<Features.BankaEkstre.Domain.KisiYonlendirme> EkstreKisiYonlendirmeleri => Set<Features.BankaEkstre.Domain.KisiYonlendirme>();

        // Banka Ekstresi İşleme modülü — global (firma bağımsız) içerik.
        // Bir unvanın kim olduğu her firmada aynıdır; hangi koda gittiği firmaya özeldir.
        public DbSet<Features.BankaEkstre.Domain.KimlikKaydi> EkstreKimlikKayitlari => Set<Features.BankaEkstre.Domain.KimlikKaydi>();

        // Banka Ekstresi İşleme modülü — banka bazlı yapılandırma (tenant'tan bağımsız referans içerik)
        public DbSet<Features.BankaEkstre.Domain.AciklamaSablonu> EkstreAciklamaSablonlari => Set<Features.BankaEkstre.Domain.AciklamaSablonu>();
        public DbSet<Features.BankaEkstre.Domain.UnvanDeseni> EkstreUnvanDesenleri => Set<Features.BankaEkstre.Domain.UnvanDeseni>();
        public DbSet<Features.BankaEkstre.Domain.SabitKural> EkstreSabitKurallar => Set<Features.BankaEkstre.Domain.SabitKural>();

        /// <summary>Vergi kodu / anahtar kelime → hesap eşlemesi; vergi kodları firmadan firmaya değişmez.</summary>
        public DbSet<Features.BankaEkstre.Domain.VergiKoduEslemesi> EkstreVergiKodlari => Set<Features.BankaEkstre.Domain.VergiKoduEslemesi>();

        /// <summary>
        /// İşlem kategorileri (global). Kuralların muhasebe sınıflandırması; eşleştirme
        /// kararına girmez, yalnız etiket ve görünüm.
        /// </summary>
        public DbSet<Features.BankaEkstre.Domain.IslemKategorisi> EkstreIslemKategorileri => Set<Features.BankaEkstre.Domain.IslemKategorisi>();

        // Ajan isleri: bagli ajan listesi bellekte, ISLER veritabaninda (bkz. KARARLAR).
        public DbSet<Features.Ajanlar.Domain.AjanIsi> AjanIsleri => Set<Features.Ajanlar.Domain.AjanIsi>();

        // Beyanname › Toplu Beyanname İndir: iş kuyruğu, belgeler ve erişim kaydı.
        public DbSet<Features.BeyannameIndirme.IndirmeIsi> IndirmeIsleri => Set<Features.BeyannameIndirme.IndirmeIsi>();
        public DbSet<Features.BeyannameIndirme.IndirilenBelge> IndirilenBelgeler => Set<Features.BeyannameIndirme.IndirilenBelge>();
        public DbSet<Features.BeyannameIndirme.BelgeIcerigi> BelgeIcerikleri => Set<Features.BeyannameIndirme.BelgeIcerigi>();
        public DbSet<Features.BeyannameIndirme.BelgeErisimi> BelgeErisimleri => Set<Features.BeyannameIndirme.BelgeErisimi>();

        // TCMB kur bültenleri (ortak referans veri; tenant'a bağlı değil)
        public DbSet<Features.Kur.Domain.KurBulteni> KurBultenleri => Set<Features.Kur.Domain.KurBulteni>();
        public DbSet<Features.Kur.Domain.KurSatiri> KurSatirlari => Set<Features.Kur.Domain.KurSatiri>();

        // Takvim › gün notları (kişisel: TenantNo + KullaniciId + Tarih).
        public DbSet<Features.GunNotu.Domain.GunNotuKaydi> GunNotlari => Set<Features.GunNotu.Domain.GunNotuKaydi>();

        // Beyanname › Beyan Çizelgesi (global, FirmaId kapsamlı; kayıtlar yalnız varsayılandan sapma).
        public DbSet<Features.BeyanCizelgesi.Domain.BeyanDurumKaydi> BeyanDurumlari => Set<Features.BeyanCizelgesi.Domain.BeyanDurumKaydi>();
        public DbSet<Features.BeyanCizelgesi.Domain.BeyanFirmaAyari> BeyanFirmaAyarlari => Set<Features.BeyanCizelgesi.Domain.BeyanFirmaAyari>();
        public DbSet<Features.BeyanCizelgesi.Domain.BeyanFirmaNotu> BeyanFirmaNotlari => Set<Features.BeyanCizelgesi.Domain.BeyanFirmaNotu>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.ApplyConfiguration(new ExpenseEntityTypeConfiguration());
            builder.ApplyConfiguration(new ReceiptItemEntityTypeConfiguration());
            builder.ApplyConfiguration(new ProductDetailEntityTypeConfiguration());
            builder.ApplyConfiguration(new AccountingCodeEntityTypeConfiguration());
            builder.ApplyConfiguration(new PersonnelEntityTypeConfiguration());
            builder.ApplyConfiguration(new VehicleEntityTypeConfiguration());
            builder.ApplyConfiguration(new EducationItemEntityTypeConfiguration());
            builder.ApplyConfiguration(new JobEntityTypeConfiguration());
            builder.ApplyConfiguration(new JobAssignmentEntityTypeConfiguration());
            builder.ApplyConfiguration(new JobAttachmentEntityTypeConfiguration());
            builder.ApplyConfiguration(new PersonnelEmailEntityTypeConfiguration());
            builder.ApplyConfiguration(new AccountNodesEntityTypeConfiguration());
            builder.ApplyConfiguration(new DeclarationEntityTypeConfiguration());
            builder.ApplyConfiguration(new CustomerCompanyTypeConfiguration());
            builder.ApplyConfiguration(new BeyannameTuruEntityTypeConfiguration());
            builder.ApplyConfiguration(new BeyannameEkEntityTypeConfiguration());
            builder.ApplyConfiguration(new TakipBelgesiEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaSicilBilgisiEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaOrtakEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaImzaYetkilisiEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaBelgesiEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaNotuEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaOlayKaydiEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaIsiEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaIsiAlicisiEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaIsiEkiEntityTypeConfiguration());
            builder.ApplyConfiguration(new IsTamamlamaEkiEntityTypeConfiguration());
            builder.ApplyConfiguration(new IsTarifiEntityTypeConfiguration());
            builder.ApplyConfiguration(new IsTarifiEkiEntityTypeConfiguration());
            builder.ApplyConfiguration(new KisiEntityTypeConfiguration());
            builder.ApplyConfiguration(new IsKategorisiEntityTypeConfiguration());
            builder.ApplyConfiguration(new MukellefiyetKategorisiEntityTypeConfiguration());
            builder.ApplyConfiguration(new ChecklistSablonuEntityTypeConfiguration());
            builder.ApplyConfiguration(new ChecklistSablonMaddesiEntityTypeConfiguration());
            builder.ApplyConfiguration(new AylikMizanEntityTypeConfiguration());
            builder.ApplyConfiguration(new AylikMizanSatiriEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaKlasorTaramaEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaKlasorDurumuEntityTypeConfiguration());
            builder.ApplyConfiguration(new ParolaEntityTypeConfiguration());
            builder.ApplyConfiguration(new ParolaErisimKaydiEntityTypeConfiguration());
            builder.ApplyConfiguration(new SistemEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaSistemiEntityTypeConfiguration());

            var musavir = new MusavirEntityTypeConfigurations();
            builder.ApplyConfiguration<Features.Musavir.MusavirYil>(musavir);
            builder.ApplyConfiguration<Features.Musavir.MusavirBolum>(musavir);
            builder.ApplyConfiguration<Features.Musavir.MusavirBelge>(musavir);
            builder.ApplyConfiguration<Features.Musavir.MusavirKart>(musavir);
            builder.ApplyConfiguration<Features.Musavir.MusavirIcerik>(musavir);
            builder.ApplyConfiguration<Features.Musavir.MusavirKalem>(musavir);
            builder.ApplyConfiguration<Features.Musavir.MusavirDeger>(musavir);
            builder.ApplyConfiguration<Features.Musavir.MusavirGecmis>(musavir);

            var bordroParametre = new Features.Payroll.Parametreler.BordroParametreConfigurations();
            builder.ApplyConfiguration<Features.Payroll.Parametreler.BordroParametreDegeri>(bordroParametre);
            builder.ApplyConfiguration<Features.Payroll.Parametreler.BordroParametreGecmisi>(bordroParametre);
            builder.ApplyConfiguration(new VergiTakvimiEntityTypeConfiguration());
            builder.ApplyConfiguration(new IsTamamlamaEntityTypeConfiguration());
            builder.ApplyConfiguration(new TaxPaymentConfiguration());
            builder.ApplyConfiguration(new FirmaEntityTypeConfiguration());
            builder.ApplyConfiguration(new MukellefEntityTypeConfiguration());

            // Banka modülü
            builder.ApplyConfiguration(new HesapEntityTypeConfiguration());
            builder.ApplyConfiguration(new IslemKaydiEntityTypeConfiguration());
            builder.ApplyConfiguration(new NotEntityTypeConfiguration());

            // KDV Beyannamesi modülü
            builder.ApplyConfiguration(new KdvBeyannameTaramaConfiguration());
            builder.ApplyConfiguration(new GelenFaturaConfiguration());
            builder.ApplyConfiguration(new KdvBeyannameYevmiyeConfiguration());
            builder.ApplyConfiguration(new KdvBeyannameMizanConfiguration());
            builder.ApplyConfiguration(new GelenFaturaPdfConfiguration());
            builder.ApplyConfiguration(new AppSettingConfiguration());
            builder.ApplyConfiguration(new DuzenleyenConfiguration());

            // Firma Kontrol / Raporlar modülü
            builder.ApplyConfiguration(new FirmaKontrolMaddeEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaKontrolMizanSatirEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaKontrolMizanAgacEntityTypeConfiguration());
            builder.ApplyConfiguration(new BordroIcmalAyEntityTypeConfiguration());
            builder.ApplyConfiguration(new BordroHesapEslemesiKaydiEntityTypeConfiguration());
            builder.ApplyConfiguration(new LucaMuaviniEntityTypeConfiguration());
            builder.ApplyConfiguration(new LucaMuavinSatiriEntityTypeConfiguration());
            builder.ApplyConfiguration(new AylikBeyanTutariEntityTypeConfiguration());
            builder.ApplyConfiguration(new MuhtasarBeyaniEntityTypeConfiguration());
            builder.ApplyConfiguration(new MuhtasarBeyanSatiriEntityTypeConfiguration());
            builder.ApplyConfiguration(new AylikEkstreBakiyesiEntityTypeConfiguration());
            builder.ApplyConfiguration(new EtiketBoyutuEntityTypeConfiguration());
            builder.ApplyConfiguration(new EtiketDegeriEntityTypeConfiguration());
            builder.ApplyConfiguration(new EtiketKuraliEntityTypeConfiguration());
            builder.ApplyConfiguration(new MizanNotuEntityTypeConfiguration());
            builder.ApplyConfiguration(new KontrolKalemiEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaKontrolKalemiEntityTypeConfiguration());
            builder.ApplyConfiguration(new AylikKapanisKontrolEntityTypeConfiguration());
            builder.ApplyConfiguration(new BeyanDurumKaydiEntityTypeConfiguration());
            builder.ApplyConfiguration(new BeyanFirmaAyariEntityTypeConfiguration());
            builder.ApplyConfiguration(new BeyanFirmaNotuEntityTypeConfiguration());
            builder.ApplyConfiguration(new FirmaKontrolVergiEntityTypeConfiguration());
            builder.ApplyConfiguration(new VergiKalemiEntityTypeConfiguration());
            builder.ApplyConfiguration(new VergiHesaplamaEntityTypeConfiguration());
            builder.ApplyConfiguration(new VergiHesaplamaSatirEntityTypeConfiguration());
            builder.ApplyConfiguration(new GecmisYilZarariEntityTypeConfiguration());

            // Ticaret Sicil İşlemleri modülü
            builder.ApplyConfiguration(new TicaretSicilIslemEntityTypeConfiguration());
            builder.ApplyConfiguration(new TicaretSicilAdimEntityTypeConfiguration());
            builder.ApplyConfiguration(new TicaretSicilEkEntityTypeConfiguration());

            // Mevzuat Notları modülü
            builder.ApplyConfiguration(new MevzuatNotuEntityTypeConfiguration());

            // Mevzuat Grafiği modülü
            builder.ApplyConfiguration(new MevzuatKartEntityTypeConfiguration());
            builder.ApplyConfiguration(new MevzuatBaglantiEntityTypeConfiguration());
            builder.ApplyConfiguration(new MevzuatDislamaEntityTypeConfiguration());
            builder.ApplyConfiguration(new MevzuatTuvalEntityTypeConfiguration());
            builder.ApplyConfiguration(new MevzuatTuvalKartiEntityTypeConfiguration());
            builder.ApplyConfiguration(new MevzuatSartTakipEntityTypeConfiguration());

            // SMMM Takip modülü
            builder.ApplyConfiguration(new SmmmKonuEntityTypeConfiguration());
            builder.ApplyConfiguration(new SmmmHadEntityTypeConfiguration());
            builder.ApplyConfiguration(new SmmmHadDegeriEntityTypeConfiguration());

            // Finansman gider kısıtlaması modülü
            builder.ApplyConfiguration(new FinansmanKisitlamaOraniEntityTypeConfiguration());

            // Muhasebe modülü (Hesap Planı + Fiş)
            builder.ApplyConfiguration(new KodMaskesiEntityTypeConfiguration());
            builder.ApplyConfiguration(new HesapPlaniEntityTypeConfiguration());
            builder.ApplyConfiguration(new MasrafMerkeziEntityTypeConfiguration());
            builder.ApplyConfiguration(new FisEntityTypeConfiguration());
            builder.ApplyConfiguration(new FisSatirEntityTypeConfiguration());

            // Banka Ekstresi İşleme modülü
            builder.ApplyConfiguration(new BankaHesabiEntityTypeConfiguration());
            builder.ApplyConfiguration(new EkstreYuklemeEntityTypeConfiguration());
            builder.ApplyConfiguration(new EkstreSatiriEntityTypeConfiguration());
            builder.ApplyConfiguration(new HesapEslesmesiEntityTypeConfiguration());
            builder.ApplyConfiguration(new KimlikKaydiEntityTypeConfiguration());
            builder.ApplyConfiguration(new HesapPlaniKaydiEntityTypeConfiguration());
            builder.ApplyConfiguration(new AciklamaSablonuEntityTypeConfiguration());
            builder.ApplyConfiguration(new UnvanDeseniEntityTypeConfiguration());
            builder.ApplyConfiguration(new SabitKuralEntityTypeConfiguration());
            builder.ApplyConfiguration(new VergiKoduEslemesiEntityTypeConfiguration());
            builder.ApplyConfiguration(new KisiYonlendirmeEntityTypeConfiguration());
            builder.ApplyConfiguration(new IslemKategorisiEntityTypeConfiguration());

            // Ajan isleri
            builder.ApplyConfiguration(new AjanIsiEntityTypeConfiguration());
            Features.BeyannameIndirme.IndirmeTablolari.Kur(builder);

            // TCMB kur bültenleri
            builder.ApplyConfiguration(new KurBulteniEntityTypeConfiguration());
            builder.ApplyConfiguration(new KurSatiriEntityTypeConfiguration());

            // Takvim › gün notları
            builder.ApplyConfiguration(new GunNotuEntityTypeConfiguration());


            SetBuilderPKFConfiguration(builder);


            //AccountPlanSeed.Seed(builder);
            builder.Entity<Expense>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<ReceiptItem>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<ProductDetail>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<AccountingCode>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<Personnel>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<Job>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<CustomerCompany>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);

            // Muhasebe modülü tenant filtreleri (FisSatir, bağlı olduğu Fis üzerinden izole olur)
            builder.Entity<Features.Muhasebe.Domain.KodMaskesi>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<Features.Muhasebe.Domain.HesapPlani>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<Features.Muhasebe.Domain.MasrafMerkezi>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            builder.Entity<Features.Muhasebe.Domain.Fis>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);
            // Gün notları: servis ayrıca KullaniciId + TenantNo ile açıkça süzer; bu filtre ikinci kat.
            builder.Entity<Features.GunNotu.Domain.GunNotuKaydi>().HasQueryFilter(x => x.TenantNo == _tenant.CurrentTenantNo);

            // Banka Ekstresi modülünün KAPSAMI TENANT DEĞİL FİRMADIR ve global query filter
            // kurulmaz — sorgular kapsamı görünür biçimde yazar (bkz. IBankaFirmaKapsami,
            // KARARLAR §69). Görünmez filtre iki sorun üretiyordu: (1) tek oturumla sekiz
            // firmayı yöneten kullanıcıda token'daki tek tenant tüm firmaları aynı kovaya
            // yazıyordu, (2) firma seçim ekranının sayaçları gibi meşru çoklu-firma
            // sorguları IgnoreQueryFilters() baypasına mecbur kalıyordu.
            // EkstreSatiri'nin kendi FirmaId'si yok; kapsamı bağlı olduğu EkstreYukleme
            // üzerinden alır (Muhasebe'deki FisSatir ile aynı yaklaşım).
        }


        public void SetBuilderPKFConfiguration(ModelBuilder builder)
        {
            builder.ApplyConfiguration(new PayrollDisabilityExemptionConfiguration());
            builder.ApplyConfiguration(new PayrollParameterConfiguration());
            builder.ApplyConfiguration(new PayrollTaxBracketConfiguration());
            builder.ApplyConfiguration(new SeedHistoryConfiguration());
            builder.ApplyConfiguration(new PayrollLawTypeConfiguration());
        }

        public override Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            if (ChangeTracker.Entries<Features.Payroll.Parametreler.BordroParametreGecmisi>()
                             .Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Bordro parametre geçmişi değiştirilemez ve silinemez.");

            // Firma kapsamlı kayıtlarda FirmaId'nin sessiz varsayılanı YOKTUR. Tenant'ta
            // olduğu gibi "boşsa istekten doldur" davranışı buraya konmadı: kapsamı yazan
            // yer servis katmanıdır ve unutulursa kayıt yanlış firmaya değil, hiçbir yere
            // gitmemeli. Modül bu hatayı bir kez tenant tarafında yaptı (KARARLAR §68).
            foreach (var e in ChangeTracker.Entries<FirmaKapsamliEntity>()
                                           .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified))
            {
                if (e.Entity.FirmaId <= 0)
                    throw new InvalidOperationException(
                        $"FirmaId boş; {e.Entity.GetType().Name} kaydı engellendi. " +
                        "Banka otomasyon kayıtları firma kapsamı olmadan yazılamaz.");
            }

            foreach (var e in ChangeTracker.Entries<TenantEntity>()
                                           .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified))
            {
                // Trimle
                e.Entity.TenantNo = e.Entity.TenantNo?.Trim();

                if (string.IsNullOrWhiteSpace(e.Entity.TenantNo))
                {
                    var current = _tenant.CurrentTenantNo?.Trim();
                    if (!string.IsNullOrWhiteSpace(current))
                    {
                        e.Entity.TenantNo = current;         // HTTP isteği varsa doldur
                    }
                    else
                    {
                        // Seed veya başka yoldan dolu verilmediyse, engelle:
                        throw new InvalidOperationException("TenantNo boş; kayıt engellendi.");
                    }
                }
            }
            return base.SaveChangesAsync(ct);
        }





    }
}