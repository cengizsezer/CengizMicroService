// Dönem Klasörleri (Pages/FirmaKlasorleri): kullanıcının seçtiği kök klasörde tarama ve klasör oluşturma
// (File System Access API; yalnız masaüstü Chrome/Edge, https ya da localhost).
//
// Kurallar:
//  - Kök klasör LİSTELENMEZ; yalnız sayfanın verdiği firma yollarına gidilir.
//  - Tarama salt okuma izniyle; yazma izni yalnız olustur()'da istenir.
//  - Silme, taşıma, yeniden adlandırma yok. Dosya içeriği okunmaz: yalnız ad ve değişiklik tarihi.
//  - Firma klasörünün kendisi (yolun ilk parçası) hiç oluşturulmaz: yazım hatası kökte yeni klasör açmasın.
//
// Beklenen hatalar istisna değil { hata, mesaj } olarak döner.
// hata: 'kokYok' | 'izin' | 'firmaYok' | 'baglanti' | 'dosyaVar' | 'diger'
window.firmaKlasorleri = (() => {
    const VT = 'donemKlasorleri', DEPO = 'ayar', ANAHTAR = 'kok';
    let kok = null;

    // ---- IndexedDB: klasör tutamacı tarayıcı profilinde kalır, sunucuya gitmez ----

    const istek = r => new Promise((tamam, ret) => {
        r.onsuccess = () => tamam(r.result);
        r.onerror = () => ret(r.error);
    });

    async function depo(mod, is_) {
        const ac = indexedDB.open(VT, 1);
        ac.onupgradeneeded = () => ac.result.createObjectStore(DEPO);
        const vt = await istek(ac);
        try {
            return await istek(is_(vt.transaction(DEPO, mod).objectStore(DEPO)));
        } finally {
            vt.close();
        }
    }

    // ---- ortak ----

    const destekVar = () => window.isSecureContext && 'showDirectoryPicker' in window;

    function hataya(e) {
        switch (e?.name) {
            case 'NotAllowedError': return { hata: 'izin', mesaj: 'Tarayıcı klasöre erişim izni vermedi.' };
            case 'NotFoundError': return { hata: 'baglanti', mesaj: 'Klasöre ulaşılamadı. Sürücü bağlı mı?' };
            case 'TypeMismatchError': return { hata: 'dosyaVar', mesaj: 'Klasör beklenen yerde aynı adda bir dosya var.' };
            default: return { hata: 'diger', mesaj: e?.message || String(e) };
        }
    }

    async function guvenli(is_) {
        try { return await is_(); } catch (e) { return hataya(e); }
    }

    async function kokOku() {
        kok ??= await depo('readonly', d => d.get(ANAHTAR)) ?? null;
        return kok;
    }

    /** Okuma izni olan kök; yoksa hata nesnesi. */
    async function hazirKok() {
        const k = await kokOku();
        if (!k) return { hata: 'kokYok', mesaj: 'Önce kök klasörü seçin.' };
        if (await k.queryPermission({ mode: 'read' }) !== 'granted')
            return { hata: 'izin', mesaj: 'Klasör izni yok; "Klasöre yeniden bağlan" düğmesine basın.' };
        return { kok: k };
    }

    /** Alt klasör; yoksa null. Hiçbir şey oluşturmaz. */
    async function alt(ust, ad) {
        try {
            return await ust.getDirectoryHandle(ad);
        } catch (e) {
            if (e.name === 'NotFoundError') return null;
            throw e;
        }
    }

    const firmaYok = ad => ({
        hata: 'firmaYok',
        mesaj: `"${ad}" klasörü kökte bulunamadı. Klasör adı yanlış ya da sürücü bağlı değil.`
    });

    // ---- tarama ----

    async function dosyalar(klasor, sayilmaz) {
        let adet = 0, enYeni = 0;
        for await (const [ad, oge] of klasor.entries()) {
            if (oge.kind === 'directory') {
                const a = await dosyalar(oge, sayilmaz);
                adet += a.adet;
                enYeni = Math.max(enYeni, a.enYeni);
            } else if (!sayilmaz(ad)) {
                adet++;
                // getFile() yalnız üst bilgiyi verir; içerik açılmaz. Tarihi okunamayan dosya yine sayılır.
                try { enYeni = Math.max(enYeni, (await oge.getFile()).lastModified); } catch { }
            }
        }
        return { adet, enYeni };
    }

    // ---- klasör planı ----

    /** "1-) Geçmiş Yıl" ile "1-)geçmiş yıl" aynı sayılsın diye: harf/aksan/boşluk/noktalama farkı atılır. */
    const sade = ad => ad.toLocaleLowerCase('tr').replace(/ı/g, 'i').normalize('NFD').replace(/[^\p{L}\p{N}]/gu, '');

    async function benzeri(ust, ad) {
        for await (const [diger, oge] of ust.entries())
            if (oge.kind === 'directory' && sade(diger) === sade(ad)) return diger;
        return null;
    }

    return {
        /** Bilgi alanını sayfanın en üst katmanına çıkarır; popover bilmeyen tarayıcıda alan sayfada kalır. */
        usteCikar: el => el.showPopover?.(),

        /** Sayfa açılışı: destek var mı, kayıtlı kök ve izni. İzin İSTEMEZ (tarayıcı tıklama şartı koyar). */
        durum: () => guvenli(async () => {
            if (!destekVar()) return { destek: false };
            const k = await kokOku();
            return { destek: true, kokAdi: k?.name ?? null, izin: !!k && await k.queryPermission({ mode: 'read' }) === 'granted' };
        }),

        kokSec: () => guvenli(async () => {
            try {
                const secilen = await window.showDirectoryPicker({ id: 'donem-klasorleri', mode: 'read' });
                await depo('readwrite', d => d.put(secilen, ANAHTAR));
                kok = secilen;
                return {};
            } catch (e) {
                if (e.name === 'AbortError') return {};   // vazgeçildi; eski kök durur
                throw e;
            }
        }),

        yenidenBaglan: () => guvenli(async () => {
            const k = await kokOku();
            if (!k) return { hata: 'kokYok', mesaj: 'Önce kök klasörü seçin.' };
            return await k.requestPermission({ mode: 'read' }) === 'granted'
                ? {}
                : { hata: 'izin', mesaj: 'İzin verilmedi. Tekrar deneyin ya da klasörü yeniden seçin.' };
        }),

        /** Bir firmanın dönem klasörü: her alt klasör için var mı, kaç dosya, en yeni tarih. Firma klasörü yoksa sonuç üretmez. */
        tara: (goreliYol, altKlasorler, sayilmayanDosyalar, sayilmayanOnEkler) => guvenli(async () => {
            const h = await hazirKok();
            if (h.hata) return h;

            const adlar = new Set(sayilmayanDosyalar.map(a => a.toLowerCase()));
            const sayilmaz = ad => adlar.has(ad.toLowerCase()) || sayilmayanOnEkler.some(o => ad.startsWith(o));

            const [firma, ...ara] = goreliYol.split('\\');
            const firmaKlasoru = await alt(h.kok, firma);
            if (!firmaKlasoru) return firmaYok(firma);

            let donem = firmaKlasoru;
            for (const ad of ara) donem = donem && await alt(donem, ad);

            const klasorler = [];
            for (const ad of altKlasorler) {
                const k = donem && await alt(donem, ad);
                const s = k ? await dosyalar(k, sayilmaz) : { adet: 0, enYeni: 0 };
                klasorler.push({
                    ad, var: !!k, dosyaSayisi: s.adet,
                    enYeniDosyaTarihi: s.enYeni ? new Date(s.enYeni).toISOString() : null
                });
            }

            // Sürücü tarama sırasında koptuysa her şey "yok" görünür; öyle bir sonuç kaydedilmesin.
            if (!await alt(h.kok, firma)) return firmaYok(firma);
            return { klasorler };
        }),

        /** Eksik klasörlerin köke göreli yolları, oluşturma sırasıyla. Yalnız okur. */
        planla: (goreliYol, altKlasorler) => guvenli(async () => {
            const h = await hazirKok();
            if (h.hata) return h;

            const [firma, ...ara] = goreliYol.split('\\');
            let ust = await alt(h.kok, firma);
            if (!ust) return firmaYok(firma);

            const olusacak = [], benzerler = [];
            const bak = async (ustKlasor, ustYol, ad) => {
                const k = ustKlasor && await alt(ustKlasor, ad);
                if (!k) {
                    olusacak.push(`${ustYol}\\${ad}`);
                    const benzer = ustKlasor && await benzeri(ustKlasor, ad);
                    if (benzer) benzerler.push({ yol: `${ustYol}\\${ad}`, mevcut: benzer });
                }
                return k;
            };

            let yol = firma;
            for (const ad of ara) {
                ust = await bak(ust, yol, ad);
                yol += `\\${ad}`;
            }
            for (const ad of altKlasorler) await bak(ust, yol, ad);
            return { olusacak, benzerler };
        }),

        /** Yalnız kullanıcının onayladığı yolları oluşturur. Yarıda kalırsa o ana kadar oluşanlar yine döner. */
        olustur: yollar => guvenli(async () => {
            const k = await kokOku();
            if (!k) return { hata: 'kokYok', mesaj: 'Önce kök klasörü seçin.' };
            if (await k.requestPermission({ mode: 'readwrite' }) !== 'granted')
                return { hata: 'izin', mesaj: 'Yazma izni verilmedi; hiçbir klasör oluşturulmadı.' };

            const olusan = [];
            try {
                for (const yol of yollar) {
                    const parcalar = yol.split('\\');
                    const ad = parcalar.pop();
                    if (!parcalar.length) throw new Error('Kök düzeyinde klasör oluşturulmaz.');

                    let ust = k;
                    for (const p of parcalar) ust = await ust.getDirectoryHandle(p);
                    if (await alt(ust, ad)) continue;   // bu arada açılmış; dokunma
                    await ust.getDirectoryHandle(ad, { create: true });
                    olusan.push(yol);
                }
                return { olusan };
            } catch (e) {
                return { ...hataya(e), olusan };
            }
        })
    };
})();
