window.downloadFileFromBytes = (fileName, bytes) => {
    const blob = new Blob([new Uint8Array(bytes)], { type: 'application/octet-stream' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url; a.download = fileName; a.click();
    URL.revokeObjectURL(url);
};

// Genel yardımcı: sayfa bazlı viewport değiştirme (bordro açık sayfası)
window.setViewport = (content) => {
    const meta = document.querySelector('meta[name=viewport]');
    if (meta) meta.setAttribute('content', content);
};
