using System.Reflection;
using WebApp.Application.RuleEngine;
using WebApp.Application.Services;
using WebApp.Application.Services.FirmaKontrol;
using WebApp.Application.Services.Interfaces;
using WebApp.Application.Services.Yonetim;
using WebApp.Domain.Models.FirmaKontrol;
using WebApp.Shared.Dto.FirmaKontrol;
using WebApp.Shared.Dto.Yonetim;

namespace WebApp.UnitTests.FirmaKontrol;

/// <summary>"Hesap seç" penceresinin okuduğu ağaç her zaman aktif dönemin olmalı.</summary>
public class HesapAgaciDonemTests
{
    /// <summary>Yalnız testte kullanılan üyeleri cevaplayan arayüz vekili.</summary>
    public class Vekil : DispatchProxy
    {
        public Func<string, object?[], object?> Cevap = null!;
        protected override object? Invoke(MethodInfo? m, object?[]? a) => Cevap(m!.Name, a!);
    }

    private static T Kur<T>(Func<string, object?[], object?> cevap) where T : class
    {
        var v = DispatchProxy.Create<T, Vekil>();
        ((Vekil)(object)v).Cevap = cevap;
        return v;
    }

    private sealed class Loader : IHesapPlaniLoader
    {
        public Task<HesapPlani> LoadAsync() => Task.FromResult(new HesapPlani());
    }

    [Fact]
    public async Task Yuklenirken_yil_degisirse_eski_yilin_hesaplari_gosterilmez()
    {
        var eski = DateTime.Now.Year;
        var yeni = eski - 1;
        var eskiYanit = new TaskCompletionSource<List<FirmaKontrolMizanAgacDto>>();

        static List<FirmaKontrolMizanAgacDto> Agac(int yil) => new()
        {
            new() { Donem = (int)Donem.Cari, Yil = yil, Dugumler = { new() { Kod = "770", Ad = $"Yıl {yil}", Bakiye = 1 } } }
        };

        var api = Kur<IFirmaKontrolApiClient>((ad, a) => ad switch
        {
            "GetMizanAsync" => Task.FromResult(new List<FirmaKontrolMizanSatirDto>()),
            "GetMizanAgacAsync" => (int)a[1]! == eski ? eskiYanit.Task : Task.FromResult(Agac((int)a[1]!)),
            _ => throw new NotSupportedException(ad)
        });
        var firmalar = Kur<IFirmaApiClient>((ad, _) => ad == "GetAllAsync"
            ? Task.FromResult(new List<FirmaDto> { new() { Id = 5, Unvan = "A" } })
            : throw new NotSupportedException(ad));

        var servis = new MockFirmaKontrolService(new Loader(), new MizanRuleEngine(Array.Empty<IMizanRule>()), firmalar, api);

        var acikPencere = servis.GetHesapAgaciAsync(5, Donem.Cari);
        servis.SetDonemYili(yeni);
        eskiYanit.SetResult(Agac(eski));

        Assert.Equal($"Yıl {yeni}", Assert.Single(await acikPencere).Ad);
        Assert.Equal($"Yıl {yeni}", Assert.Single(await servis.GetHesapAgaciAsync(5, Donem.Cari)).Ad);
    }
}
