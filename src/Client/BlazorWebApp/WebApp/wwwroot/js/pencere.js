// Radzen pencerelerinin iki davranışını düzeltir. Radzen.Blazor.js'ten sonra yüklenmelidir.
(function () {
    // Pencere açılınca ilk odaklanabilir öğeye odaklanılır; öğe aşağıdaysa tarayıcı içeriği ona kaydırır ve uzun pencere
    // ortadan açılmış görünür. Odak yerinde kalır, yalnız kaydırma konumu geri alınır.
    var odakla = Radzen.focusFirstFocusableElement;
    Radzen.focusFirstFocusableElement = function (el) {
        var konum = el.scrollTop;
        odakla.call(Radzen, el);
        el.scrollTop = konum;
    };

    // Penceredeki bir alanın listesi/takvimi ne alta ne üste sığıyorsa Radzen onu ekranın altından taşırır; taşma
    // arkadaki belgeyi kaydırılır yapar ve liste alanından kayar. Taşan kısım kadar yukarı alınır.
    var ac = Radzen.openPopup;
    Radzen.openPopup = function (parent, id) {
        ac.apply(Radzen, arguments);
        if (!parent || !parent.closest || !parent.closest('.rz-dialog')) return;
        var popup = document.getElementById(id);
        if (!popup) return;
        var kaydirma = document.documentElement.scrollTop;
        var enAlt = Math.max(0, window.innerHeight - popup.offsetHeight) + kaydirma;
        if (parseFloat(popup.style.top) > enAlt) popup.style.top = enAlt + 'px';
    };
})();
