// Bordro hesap eşleştirmesi penceresi: Esc, kapanmadan önce pencereye sorulur.
// Radzen'in kendi Esc'i sormadan kapattığı için bu pencerede kapalıdır (CloseDialogOnEsc = false).
window.bordroEsleme = {
    _handler: null,

    bagla: function (kok, dotNetRef) {
        this.cikar();

        this._handler = function (e) {
            if (e.key !== 'Escape') return;

            // Üstte başka pencere varsa (Mizandan seç, "Kaydedilmedi" sorusu) Esc onundur.
            var pencereler = document.querySelectorAll('.rz-dialog-content');
            if (kok.closest('.rz-dialog-content') !== pencereler[pencereler.length - 1]) return;

            // Aynı tuş, açılan soruyu da kapatmasın.
            e.preventDefault();
            e.stopImmediatePropagation();
            dotNetRef.invokeMethodAsync('EscAsync');
        };

        // capture: Radzen'in document dinleyicisinden önce, pencere sırası değişmeden karar verilir.
        document.addEventListener('keydown', this._handler, true);
    },

    cikar: function () {
        if (this._handler) document.removeEventListener('keydown', this._handler, true);
        this._handler = null;
    }
};
