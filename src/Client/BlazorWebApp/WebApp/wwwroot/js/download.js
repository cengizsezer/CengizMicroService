window.downloadFileFromBytes = (fileName, bytes) => {
    const blob = new Blob([new Uint8Array(bytes)], { type: 'application/octet-stream' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url; a.download = fileName; a.click();
    URL.revokeObjectURL(url);
};

// Yetkili uçtan alınan PDF'i pencerede göstermek için geçici adres; pencere kapanınca bırakılır.
window.pdfAdresi = (bytes) => URL.createObjectURL(new Blob([new Uint8Array(bytes)], { type: 'application/pdf' }));
window.pdfAdresiBirak = (url) => URL.revokeObjectURL(url);

// Genel yardımcı: sayfa bazlı viewport değiştirme (bordro açık sayfası)
window.setViewport = (content) => {
    const meta = document.querySelector('meta[name=viewport]');
    if (meta) meta.setAttribute('content', content);
};

// Bordro parametre ekranı: açık sayfa telefonda 1280 px çiziliyor; ekran açıkken cihaz genişliğine dönülür.
window.bordroEkranAc = () => {
    const eski = document.querySelector('meta[name=viewport]')?.getAttribute('content') ?? null;
    window.setViewport('width=device-width, initial-scale=1.0');
    return eski;
};
window.bordroEkranKapat = (eski) => { if (eski) window.setViewport(eski); };
