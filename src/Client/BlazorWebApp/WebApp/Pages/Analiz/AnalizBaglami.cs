using WebApp.Application.Services.Analiz;

namespace WebApp.Pages.Analiz
{
    /// <summary><see cref="AnalizSayfasi"/>'nın yükleyip üç analiz paneline verdiği veri.</summary>
    /// <param name="Onceki">Önceki dönem mizanı yüklü değilse null.</param>
    public sealed record AnalizBaglami(int FirmaId, AnalizVerisi Veri, DonemKalemleri Cari, DonemKalemleri? Onceki);
}
