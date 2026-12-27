using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Beyannameler;
using CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.Domain;
using CatalogService.Api.Features.FirmaKontrol.Dtos;
using CatalogService.Api.Features.FirmaKontrol.LucaMuavin;
using static CatalogService.Api.Features.FirmaKontrol.AylikMutabakat.MutabakatMetni;

namespace CatalogService.Api.Features.FirmaKontrol.AylikMutabakat
{
    // Muhtasar hücresinin MUHSGK okunmuş hali: tür kodu × 360 alt hesabı, sabit damga, bordro. Belge yoksa Odeme() geçerlidir.
    public static partial class AylikMutabakatHesaplayici
    {
        private sealed partial class Hesap
        {
            private MuhtasarBeyani? Muhsgk(int ay) => _g.Muhtasarlar?.FirstOrDefault(b => b.Ay == ay);

            /// <summary>Aynı 360 hesabını paylaşan tür kodları; defterde ayrılamadıkları için birlikte karşılaştırılır.</summary>
            private sealed class KodGrubu
            {
                public required List<MuhtasarBeyanSatiri> Kodlar { get; init; }

                /// <summary>Eşleştirmede yazan ya da önerilen kodlar; muavinde bulunmayabilir.</summary>
                public required List<string> Secilen { get; init; }

                /// <summary>Eşleştirmesi kaydedilmiş; değilse öneridir ve farkı kırmızı yapmaz.</summary>
                public required bool Kayitli { get; set; }

                public decimal Beyan => Kodlar.Sum(k => k.Kesinti);
                public string Adi => string.Join(" + ", Kodlar.Select(k => k.TurKodu));
                public bool Kapsar(string hesap) => HesapKodlari.Kapsar(Secilen, hesap);
            }

            private List<KodGrubu> KodGruplari(MuhtasarBeyani b)
            {
                var gruplar = new List<KodGrubu>();
                foreach (var satir in b.Satirlar.OrderBy(s => s.TurKodu, StringComparer.Ordinal))
                {
                    var kayitli = HesapKodlari.Temizle(_g.Esleme.MuhtasarTurKodlari?.FirstOrDefault(t => t.Kod == satir.TurKodu)?.Hesaplar);
                    var g = new KodGrubu
                    {
                        Kodlar = [satir], Kayitli = kayitli.Count > 0,
                        Secilen = kayitli.Count > 0 ? kayitli : [.. VergiHesaplari.TurKoduOnerisi(_d!, _g.Esleme, satir.TurKodu)],
                    };
                    foreach (var o in gruplar.Where(o => o.Secilen.Any(g.Kapsar) || g.Secilen.Any(o.Kapsar)).ToList())
                    {
                        gruplar.Remove(o);
                        g.Kodlar.InsertRange(0, o.Kodlar);
                        g.Secilen.InsertRange(0, o.Secilen.Except(g.Secilen).ToList());
                        g.Kayitli &= o.Kayitli;
                    }
                    gruplar.Add(g);
                }
                return gruplar;
            }

            private MutabakatHucresiDto MuhsgkHucresi(int ay, int basAy, MuhtasarBeyani b, GirisAlaniDto giris)
            {
                var h = new MutabakatHucresiDto { Tur = MutabakatTuru.Muhtasar, Girisler = [giris] };
                h.Notlar.Add($"MUHSGK PDF'ten okundu: onay {Zaman(b.OnayZamani)}, dönem tipi {b.DonemTipi}.");
                if (b.PrimeEsasKazanc is { } kazanc)
                    h.Notlar.Add($"Bilgi: prime esas kazanç toplamı {Para(kazanc)} (içinde ikramiye {Para(b.Ikramiye ?? 0m)}), çalışan sayısı {b.CalisanSayisi}. SGK tahakkukunun yerine geçmez.");
                var bordroFarki = BordroKarsilastir(h, basAy, ay, b);
                if (MuavinYok(h, ay)) return h;
                var d = _d!;

                var gruplar = KodGruplari(b);
                var hesaplar = _muhtasar.Union(d.AltHesaplar([.. gruplar.SelectMany(g => g.Secilen)])).ToList();
                var o = OdemeHesaplayici.Hesapla(d, hesaplar, _bordroFisiMi, basAy, ay, MuhtasarVadeGunu);
                var ertesiVar = d.AyVar(ay + 1);
                var ayTamam = d.AyTamam(ay);

                decimal Tahakkuk(KodGrubu g) => o.Hesaplar.Where(x => g.Kapsar(x.Kod)).Sum(x => x.Tahakkuk);
                decimal? Odenen(Func<string, bool> hesapMi) => ertesiVar ? o.Hesaplar.Where(x => hesapMi(x.Kod)).Sum(x => x.Odenen) : null;
                var beyandaOlmayan = o.Hesaplar.Where(x => !gruplar.Any(g => g.Kapsar(x.Kod)) && !MuavinDefteri.Tutar(x.Tahakkuk)).ToList();

                // Beyannamenin kendi damgası belgede yazmaz. Defterde ya bir hesaba tahakkuk etmiştir ya da borçsuz ödenmiştir.
                var sabit = BeyannameDamgasi.Tutar(b.OnayZamani, b.PrimBolumuVar);
                bool DamgaOlabilir(decimal fazla) => sabit is { } s ? MuavinDefteri.Tutar(fazla - s)
                    : fazla >= MuavinDefteri.Tolerans && fazla <= BeyannameDamgasi.TanimsizYilSiniri;
                var damgaHesabi = beyandaOlmayan.FirstOrDefault(x => DamgaOlabilir(x.Tahakkuk));
                var damgaGrubu = damgaHesabi is not null ? null
                    : gruplar.OrderByDescending(g => g.Kodlar.Any(k => k.TurKodu == MuhsgkOkuyucu.DamgaKodu)).FirstOrDefault(g => DamgaOlabilir(Tahakkuk(g) - g.Beyan));
                var damgaTahakkuku = damgaHesabi?.Tahakkuk ?? (damgaGrubu is null ? 0m : Tahakkuk(damgaGrubu) - damgaGrubu.Beyan);
                var damgaOdendi = o.Durum == OdemeDurumu.Fazla && DamgaOlabilir(o.Fazla);
                // Terkin, mahsup ve tecil edilen vergi ödenmez; o kadar açık ödeme hatası sayılmaz.
                var indirimAcigi = b.Incelenmeli && o.Durum == OdemeDurumu.Acik && o.Acik < b.Terkin + b.Mahsup + b.Tecil + MuavinDefteri.Tolerans;
                var odemeMazur = damgaOdendi || indirimAcigi;

                // ── Tablo ──
                var ayrilan = sabit is null ? 0m : damgaTahakkuku;   // tutarı tanımsız yılda fark satırında görünmeye devam eder
                var t = h.BeyanTablosu = new DetayTablosuDto { Kolonlar = ["Beyan", "Defter tahakkuk", "Ödenen", "Fark"] };
                foreach (var g in gruplar)
                {
                    if (g.Secilen.Count == 0)
                    {
                        t.Satirlar.Add(new() { Etiket = $"{g.Adi} · hesap eşleştirilmedi", Tutarlar = [g.Beyan, null, null, null] });
                        continue;
                    }
                    var tahakkuk = Tahakkuk(g) - (g == damgaGrubu ? ayrilan : 0m);
                    var fark = tahakkuk - g.Beyan;
                    t.Satirlar.Add(new()
                    {
                        Etiket = $"{g.Adi} · {string.Join(", ", g.Secilen.Select(HesapMetni))}{(g.Kayitli ? null : " (öneri)")}",
                        Tutarlar = [g.Beyan, tahakkuk, Odenen(g.Kapsar), fark],
                        Sorunlu = g.Kayitli && ayTamam && !b.Incelenmeli && g != damgaGrubu && !MuavinDefteri.Tutar(fark),
                    });
                }
                var eslesmeyen = gruplar.Where(g => !g.Kayitli).ToList();
                foreach (var x in beyandaOlmayan.Where(x => sabit is null || x != damgaHesabi))
                    t.Satirlar.Add(new()
                    {
                        Etiket = $"Beyanda yok · {HesapMetni(x.Kod)}", Tutarlar = [null, x.Tahakkuk, ertesiVar ? x.Odenen : null, x.Tahakkuk],
                        Sorunlu = eslesmeyen.Count == 0 && ayTamam && !b.Incelenmeli && x != damgaHesabi,
                    });
                foreach (var (ad, tutar) in new[] { ("− Terkin", b.Terkin), ("− Mahsup", b.Mahsup), ("− Tecil", b.Tecil), ("+ İade", b.Iade) })
                    if (tutar != 0m) t.Satirlar.Add(new() { Etiket = $"{ad} (incelenmeli)", Tutarlar = [tutar, null, null, null] });
                t.Satirlar.Add(new()
                {
                    Etiket = "Ödenecek toplam (vergi + damga)", Kalin = true,
                    Tutarlar = [b.OdenecekToplam, o.Tahakkuk - ayrilan, Odenen(_ => true) - (damgaOdendi && sabit is not null ? o.Fazla : 0m), o.Tahakkuk - ayrilan - b.OdenecekToplam],
                });
                var yil = b.OnayZamani.Year;
                t.Satirlar.Add(new()
                {
                    Etiket = sabit is null ? $"Beyannamenin sabit damga vergisi: {yil} için tanımlı değil"
                        : $"Beyannamenin sabit damga vergisi (PDF'te yazmaz{(damgaHesabi is null ? null : $", {HesapMetni(damgaHesabi.Kod)}")})",
                    Tutarlar = [sabit, sabit is not null && damgaTahakkuku != 0m ? damgaTahakkuku : null, sabit is not null && damgaOdendi ? o.Fazla : null, null],
                });

                // Elle tutar varsa toplam onunla karşılaştırılır.
                var toplamFarki = o.Tahakkuk - damgaTahakkuku - (giris.Tutar ?? 0m);
                OdemeTablosu(h, o, ay, giris.Tutar, o.Tahakkuk - ayrilan - giris.Tutar, odemeMazur || b.Incelenmeli || MuavinDefteri.Tutar(toplamFarki));
                if (odemeMazur)
                    foreach (var s in h.Tablo!.Satirlar) s.Sorunlu = false;
                if (damgaOdendi && sabit is not null) h.Notlar.Add($"{FisListesi(o.FazlaFisler)}: borçtan fazla ödenen {Para(o.Fazla)} beyannamenin sabit damga vergisidir; fark sayılmaz.");
                if (damgaGrubu is not null && sabit is not null) h.Notlar.Add($"{damgaGrubu.Adi} hesabındaki {Para(damgaTahakkuku)} fazlalık beyannamenin sabit damga vergisidir; ayrı satıra alındı.");

                // ── Kırmızı ──
                bool HareketVar(KodGrubu g) => Enumerable.Range(basAy, ay - basAy + 1).Any(a => d.AyFisleri(a).Any(f => f.Satirlar.Any(s => g.Kapsar(s.HesapKodu))));
                if (ayTamam && gruplar.Where(g => g.Kayitli && g.Beyan != 0m && !HareketVar(g)).ToList() is { Count: > 0 } yok)
                {
                    var metin = string.Join(" ", yok.Select(g => $"{g.Adi} kodunun ({Para(g.Beyan)}) bağlı olduğu {string.Join(", ", g.Secilen.Select(HesapKodlari.Goster))} hesabında bu dönem hiç hareket yok."));
                    Konu(ay, h.Tur, $"{AyAdi(ay)} muhtasar tahakkuku defterde yok", metin);
                    return Yaz(h, HucreTonu.Bakilacak, "Defterde yok", metin);
                }
                if (!odemeMazur && OdemeSorunu(h, o, ay, "muhtasar", sabit) is { } sorunlu) return sorunlu;
                if (ayTamam && !b.Incelenmeli)
                {
                    var farklar = gruplar.Where(g => g != damgaGrubu).Select(g => (Ad: g.Adi, Fark: Tahakkuk(g) - g.Beyan))
                        .Concat(beyandaOlmayan.Where(x => x != damgaHesabi).Select(x => (Ad: HesapKodlari.Goster(x.Kod), Fark: x.Tahakkuk)))
                        .Where(f => !MuavinDefteri.Tutar(f.Fark)).ToList();
                    if (eslesmeyen.Count == 0 && farklar.Count > 0)
                    {
                        var (ad, fark) = farklar.MaxBy(f => Math.Abs(f.Fark));
                        return BeyanFarki(h, ay, $"muhtasar ({ad})", fark);
                    }
                    if (!MuavinDefteri.Tutar(toplamFarki)) return BeyanFarki(h, ay, "muhtasar", toplamFarki);
                }
                if (bordroFarki is { } bf)
                {
                    var metin = $"{bf.Ad}: bordro, beyandan {Para(Math.Abs(bf.Fark))} {(bf.Fark > 0m ? "fazla" : "eksik")}.";
                    Konu(ay, h.Tur, $"{AyAdi(ay)} MUHSGK'yı bordroyla karşılaştır", metin);
                    return Yaz(h, HucreTonu.Bakilacak, $"Bordro farkı {Para(bf.Fark)}", metin);
                }
                if (!ayTamam) return Yaz(h, HucreTonu.Belirsiz, "Ay tamamlanmadı", $"Muavin {d.SonFisTarihi:dd.MM.yyyy} tarihinde bitiyor.");

                // ── Turuncu ──
                var uyarilar = new List<(string Metin, string Aciklama)>();
                if (b.Incelenmeli)
                    uyarilar.Add(("İncelenmeli", b.Terkin != 0m ? $"Terkin var ({Para(b.Terkin)}), incelenmeli; tür kodlarına dağılımı belgede yazmaz." : "Belgede mahsup, iade ya da tecil var, incelenmeli."));
                if (eslesmeyen.Count > 0)
                {
                    var kodlar = string.Join(", ", eslesmeyen.Select(g => g.Adi));
                    uyarilar.Add(eslesmeyen.Any(g => g.Secilen.Count == 0)
                        ? ("Eşleştirme eksik", $"{kodlar} kodunun 360 hesabını Hesap eşleştirmesi'nden seçin.")
                        : ("Eşleştirmeyi onayla", $"{kodlar} için hesap önerildi; Hesap eşleştirmesi'nde kontrol edip bir kez kaydedin."));
                }
                if (sabit is null)
                    uyarilar.Add(("Damga tanımlı değil", $"Beyanname damgası tanımlı değil ({yil})."
                        + (damgaTahakkuku != 0m || damgaOdendi ? $" {Para(damgaTahakkuku != 0m ? damgaTahakkuku : o.Fazla)} fazlalık bu damga olabilir." : null)));
                if (uyarilar.Count > 0) return Yaz(h, HucreTonu.Uyari, uyarilar[0].Metin, string.Join(" ", uyarilar.Select(u => u.Aciklama)));

                return damgaOdendi ? DefterYaDaBeyan(h, true) : OdemeSonucuYaz(h, o, ay, true);

                string HesapMetni(string kod) => d.Hesaplar.TryGetValue(kod, out var ad) ? $"{HesapKodlari.Goster(kod)} {ad}" : HesapKodlari.Goster(kod);
            }

            /// <summary>012 ve 302 ile bordro toplamları. Dönen: kırmızı yapacak en büyük fark (bordro − beyan); yoksa null.</summary>
            private (string Ad, decimal Fark)? BordroKarsilastir(MutabakatHucresiDto h, int basAy, int ay, MuhtasarBeyani b)
            {
                (decimal Gayrisafi, decimal Kesinti) Kod(string kod) => b.Satirlar.FirstOrDefault(s => s.TurKodu == kod) is { } s ? (s.Gayrisafi, s.Kesinti) : (0m, 0m);
                var (ucret, damga) = (Kod(MuhsgkOkuyucu.UcretKodu), Kod(MuhsgkOkuyucu.DamgaKodu));
                var bordro = Enumerable.Range(basAy, ay - basAy + 1).Select(a => _g.Icmal.FirstOrDefault(i => i.Ay == a)).ToList();
                var bordroVar = bordro.All(i => i is not null);
                if (ucret.Gayrisafi == 0m && damga.Gayrisafi == 0m && (!bordroVar || bordro.All(i => i!.Brut == 0m))) return null;

                // 302'nin matrahı bütün ücret kodlarını kapsar; 012'den büyükse belgede başka ücret kodu da vardır (ör. 014).
                var baskaUcret = damga.Gayrisafi - ucret.Gayrisafi >= MuavinDefteri.Tolerans;
                var terkin = b.Terkin != 0m;
                (string Ad, decimal? Beyan, decimal? Bordro, bool Kirmizi)[] satirlar =
                [
                    (baskaUcret ? "Brüt ücret (302 gayrisafisi)" : "Brüt ücret (012 gayrisafisi)", baskaUcret ? damga.Gayrisafi : ucret.Gayrisafi, bordroVar ? bordro.Sum(i => i!.Brut) : null, !terkin),
                    ("Gelir vergisi (012)", ucret.Kesinti, bordroVar ? bordro.Sum(i => i!.OdenecekGv) : null, !terkin && !baskaUcret),
                    ("Damga vergisi (302)", damga.Kesinti, bordroVar ? bordro.Sum(i => i!.OdenecekDv) : null, !terkin),
                ];
                h.BordroTablosu = new DetayTablosuDto { Kolonlar = ["Beyan", "Bordro", "Fark"] };
                foreach (var s in satirlar)
                {
                    var fark = s.Bordro - s.Beyan;
                    h.BordroTablosu.Satirlar.Add(new()
                    {
                        Etiket = bordroVar ? s.Ad : $"{s.Ad} · bordro yok", Tutarlar = [s.Beyan, s.Bordro, fark],
                        Sorunlu = s.Kirmizi && fark is { } f && !MuavinDefteri.Tutar(f),
                    });
                }
                if (terkin) h.Notlar.Add("Bordro karşılaştırması: terkin var, incelenmeli.");
                if (baskaUcret) h.Notlar.Add("Belgede 012'den başka ücret kodu var; gelir vergisi bordroyla yalnız bilgi için karşılaştırıldı.");

                return satirlar.Where(s => s.Kirmizi && s.Bordro - s.Beyan is { } f && !MuavinDefteri.Tutar(f))
                    .Select(s => ((string Ad, decimal Fark)?)(s.Ad, s.Bordro!.Value - s.Beyan!.Value)).MaxBy(s => Math.Abs(s!.Value.Fark));
            }
        }
    }
}
