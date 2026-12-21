// Takvim › yırtılan sayfa animasyonu + takvim sayfasının küçük klavye/odak yardımcıları.
//
// Yırtma: CalendarPage kendi "›" butonunda önce tearSheet.tear(host) çağırır (await), sonra ayı ileri alır.
// tear() mevcut sayfanın (.takvim-kagit) klonunu üste koyar; Blazor alttaki ayı hemen değiştirir; klon
// requestAnimationFrame ile düşer ve bitince DOM'dan silinir. Blazor her karede render ETMEZ.
// "‹" ve "Bugün" tear() çağırmaz. Herhangi bir hata olursa animasyon sessizce atlanır, ay geçişi sürer.
//
// Ayrıca: Radzen gün hücrelerinde Enter/Space → tıklama, gün kartı açıkken Tab tuzağı, kart kapanınca
// odağın güne dönmesi (focusDay).
window.tearSheet = {
    // Klonlanan "sayfa": yeşil bant + ay ızgarası. Klon bunun ebeveynine (position:relative) eklenir.
    SHEET_SELECTOR: '.takvim-kagit',
    // Animasyon süresince sayfanın ebeveynine eklenen sınıf (overflow:hidden). Klon silinince kalkar.
    TEARING_CLASS: 'yirtiliyor',
    DURATION_MS: 850,
    // Gün hücreleri (CalendarPage SlotRender'da role="button" verir). SlotRender keydown dinleyemediği
    // için Enter/Space burada tıklamaya çevrilir.
    DAY_CELL_SELECTOR: '.rz-slot[role="button"]',
    // Gün kartı (role="dialog"): açıkken Tab/Shift+Tab kartın içinde döner.
    CARD_SELECTOR: '.gun-kart-alan',
    FOCUSABLE_SELECTOR: 'button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',

    _hosts: new Map(), // host -> { animating, onKey }

    register: function (host) {
        if (!host) return;
        this.unregister(host);

        var state = { animating: false, onKey: null };

        state.onKey = function (e) {
            if (e.key === 'Tab') {
                window.tearSheet._trapTab(host, e);
                return;
            }
            if (e.key !== 'Enter' && e.key !== ' ' && e.key !== 'Spacebar') return;
            var t = e.target;
            // Yalnız odak doğrudan gün hücresindeyse (kart içindeki alanlar/düğmeler etkilenmez).
            if (!t || !t.matches || !t.matches(window.tearSheet.DAY_CELL_SELECTOR) || !host.contains(t)) return;
            e.preventDefault();   // Space sayfayı kaydırmasın
            e.stopPropagation();  // Radzen'in kendi klavye işleyicisi ikinci kez tetiklemesin
            t.click();
        };
        host.addEventListener('keydown', state.onKey);

        this._hosts.set(host, state);
    },

    unregister: function (host) {
        var state = this._hosts.get(host);
        if (!state) return;
        host.removeEventListener('keydown', state.onKey);
        this._hosts.delete(host);
    },

    // "›" butonundan çağrılır. true: ay ilerlesin (klon kondu ya da animasyon atlandı);
    // false: önceki animasyon sürüyor, bu basışı yok say.
    tear: function (host) {
        var state = host ? this._hosts.get(host) : null;
        if (!state) return true;
        if (state.animating) return false;
        try {
            this._tear(host, state);
        } catch (e) {
            state.animating = false;
        }
        return true;
    },

    // Kart açıksa Tab'ı kartın odaklanabilir elemanları arasında döndür.
    _trapTab: function (host, e) {
        var card = host.querySelector(this.CARD_SELECTOR);
        if (!card) return;
        var items = Array.prototype.filter.call(card.querySelectorAll(this.FOCUSABLE_SELECTOR), function (el) {
            return el.offsetParent !== null; // görünür olanlar
        });
        if (items.length === 0) return;
        var first = items[0], last = items[items.length - 1];
        var active = document.activeElement;
        var inside = card.contains(active) && items.indexOf(active) >= 0;

        if (e.shiftKey && (!inside || active === first)) {
            e.preventDefault();
            last.focus();
        } else if (!e.shiftKey && (!inside || active === last)) {
            e.preventDefault();
            first.focus();
        }
    },

    // Kart kapanınca odağı açıldığı güne geri ver. Takvim hücresi, Hafta satırı ve Pano notu
    // data-gun="yyyy-MM-dd" taşır.
    focusDay: function (host, isoDate) {
        try {
            if (!host || !isoDate) return;
            var el = host.querySelector('[data-gun="' + isoDate + '"]');
            if (el) el.focus();
        } catch (e) { /* odak iadesi opsiyonel */ }
    },

    _reducedMotion: function () {
        try {
            return window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        } catch (e) {
            return false;
        }
    },

    _tear: function (host, state) {
        if (this._reducedMotion()) return;

        var clone = null, box = null;
        var tearingClass = this.TEARING_CLASS;
        try {
            var sheet = host.querySelector(this.SHEET_SELECTOR);
            if (!sheet || !sheet.parentNode) return;
            box = sheet.parentNode;

            clone = sheet.cloneNode(true);
            clone.removeAttribute('id');
            var withId = clone.querySelectorAll('[id]');
            for (var i = 0; i < withId.length; i++) withId[i].removeAttribute('id');
            // Klondaki gün hücreleri odaklanamasın / focusDay onları bulmasın.
            var withDay = clone.querySelectorAll('[data-gun],[tabindex]');
            for (var j = 0; j < withDay.length; j++) {
                withDay[j].removeAttribute('data-gun');
                withDay[j].removeAttribute('tabindex');
            }

            var bg = getComputedStyle(sheet).backgroundColor;
            if (!bg || bg === 'transparent' || bg === 'rgba(0, 0, 0, 0)') bg = '#FBF8F2';

            clone.setAttribute('aria-hidden', 'true');
            clone.setAttribute('inert', '');
            var s = clone.style;
            s.position = 'absolute';
            s.left = sheet.offsetLeft + 'px';
            s.top = sheet.offsetTop + 'px';
            s.width = sheet.offsetWidth + 'px';
            s.height = sheet.offsetHeight + 'px';
            s.margin = '0';
            s.zIndex = '5';
            s.pointerEvents = 'none';
            s.background = bg;
            s.boxShadow = '0 10px 24px rgba(30, 42, 36, .18)';
            s.transformOrigin = '50% 0';
            s.willChange = 'transform, opacity';

            box.classList.add(tearingClass);
            box.appendChild(clone);
        } catch (e) {
            if (clone && clone.parentNode) clone.parentNode.removeChild(clone);
            if (box) box.classList.remove(tearingClass);
            return;
        }

        state.animating = true;
        var dir = Math.random() < 0.5 ? -1 : 1;
        var dur = this.DURATION_MS;
        var t0 = null;

        var finish = function () {
            if (clone && clone.parentNode) clone.parentNode.removeChild(clone);
            box.classList.remove(tearingClass);
            state.animating = false;
        };

        var frame = function (now) {
            try {
                if (t0 === null) t0 = now;
                var p = Math.min(1, (now - t0) / dur);
                var e = p * p * (3 - 2 * p); // smoothstep
                var angle = dir * (6 + 18 * e) * Math.min(1, p * 4);
                var ty = e * 560;
                var tx = dir * e * 70;
                var opacity = p > 0.85 ? Math.max(0, 1 - (p - 0.85) / 0.15) : 1;

                clone.style.transform = 'translate(' + tx + 'px,' + ty + 'px) rotate(' + angle + 'deg)';
                clone.style.opacity = String(opacity);

                if (p < 1) requestAnimationFrame(frame);
                else finish();
            } catch (err) {
                finish();
            }
        };
        requestAnimationFrame(frame);
    }
};
