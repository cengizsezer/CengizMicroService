using System.IdentityModel.Tokens.Jwt;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FileApiService.Api.Api.Configuration;
using FileApiService.Api.Api.Controllers;
using FileApiService.Api.Core.Abstractions;
using FileApiService.Api.Domain.Dtos;
using FileApiService.Api.Programlar;
using FileApiService.Api.ResmiGazete;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace FileApiService.UnitTests;

/// <summary>Gerçek controller ve yetki ayarı; MinIO ve Resmî Gazete yerine sahteleri. İnternete çıkılmaz.</summary>
public sealed class ProgramVeResmiGazeteTests : IAsyncLifetime
{
    private const string Anahtar = "yalniz-test-icin-uydurma-anahtar-0123456789";
    private const string Kok = "/api/file/v1/programlar", Kod = Kok + "/beyanname-indirici", Gazete = "/api/file/v1/resmi-gazete";
    private const string GecerliAdres = "https://www.resmigazete.gov.tr/eskiler/2026/12/uydurma.pdf";
    private readonly Sahte _sahte = new();
    private WebApplication _app = null!;

    public async Task InitializeAsync() => _app = await KurAsync(w => w.UseTestServer());

    private async Task<WebApplication> KurAsync(Action<Microsoft.AspNetCore.Hosting.IWebHostBuilder> sunucu)
    {
        var b = WebApplication.CreateBuilder();
        sunucu(b.WebHost);
        b.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Issuer"] = "i", ["Jwt:Audience"] = "a", ["Jwt:SigningKey"] = Anahtar });
        b.Services.AddControllers().AddApplicationPart(typeof(FileController).Assembly);
        b.Services.AddCors(o => o.AddPolicy("AllowAll", p => p.AllowAnyOrigin()));
        b.Services.AddDosyaYetkisi(b.Configuration);
        var ad = Guid.NewGuid().ToString();
        b.Services.AddDbContext<FileDbContext>(o => o.UseInMemoryDatabase(ad));
        b.Services.AddScoped<ProgramPaketServisi>();
        b.Services.AddSingleton<IFileStorage>(_sahte).AddSingleton<IPresignUrlService>(_sahte).AddSingleton<IFileCommandsRepository>(_sahte);
        b.Services.AddResmiGazete();
        b.Services.AddHttpClient(ResmiGazeteKaydi.Istemci).ConfigurePrimaryHttpMessageHandler(() => _sahte.Gazete);
        // Program.cs'teki genel form sınırı.
        b.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 20 * 1024 * 1024);
        var app = b.Build();
        app.UseDosyaYetkisi("AllowAll");
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private static string Token(bool yonetici = false, bool ajan = false)
    {
        var c = new List<Claim> { new(ClaimTypes.Name, "deneme"), new("tn", "201") };
        if (yonetici) c.Add(new("perm", "AjanYonetimi.Edit"));
        else c.Add(new("perm", "AjanYonetimi.View"));
        if (ajan) c.Add(new("ajan_id", "x"));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("i", "a", c, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddMinutes(5),
            new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Anahtar)), SecurityAlgorithms.HmacSha256)));
    }

    private async Task<HttpResponseMessage> Iste(HttpMethod yontem, string yol, string? token, HttpContent? govde = null)
    {
        var r = new HttpRequestMessage(yontem, yol) { Content = govde };
        if (token is not null) r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _app.GetTestClient().SendAsync(r);
    }

    private static byte[] Zip(params string[] adlar)
    {
        using var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var a in adlar)
            {
                using var s = z.CreateEntry(a).Open();
                s.Write("uydurma"u8);
            }
        return ms.ToArray();
    }

    private static MultipartFormDataContent Dosya(byte[] b, string ad) => new() { { new ByteArrayContent(b), "file", ad } };
    private static MultipartFormDataContent Paket(string surum) => Dosya(Zip("BeyannameIndirici.exe", "BENIOKU.txt"), $"BeyannameIndirici-{surum}.zip");

    [Fact]
    public async Task Girissiz_hicbir_sey_yapilamaz()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Get, Kok, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Get, Kod + "/indir", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Post, Kod, null, Paket("1.0.0"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Delete, Kod + "/1", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Iste(HttpMethod.Post, Gazete + "/indir", null, JsonContent.Create(new { adres = GecerliAdres }))).StatusCode);
        Assert.Empty(_sahte.Dosyalar);
    }

    [Fact]
    public async Task Yonetici_olmayan_ve_ajan_yukleyemez()
    {
        foreach (var t in new[] { Token(), Token(yonetici: true, ajan: true) })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Iste(HttpMethod.Post, Kod, t, Paket("1.0.0"))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Iste(HttpMethod.Delete, Kod + "/1", t)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Iste(HttpMethod.Post, Gazete + "/indir", t, JsonContent.Create(new { adres = GecerliAdres }))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Iste(HttpMethod.Post, Gazete + "/yukle", t, Dosya("%PDF-1.4"u8.ToArray(), "a.pdf"))).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await Iste(HttpMethod.Get, Kod + "/indir", Token(ajan: true))).StatusCode);
        Assert.Empty(_sahte.Dosyalar);
        Assert.Equal(0, _sahte.Gazete.Cagri);
    }

    [Fact]
    public async Task Yonetici_yukler_herkes_son_surumu_indirir()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Iste(HttpMethod.Get, Kod + "/indir", Token())).StatusCode);

        // 1.10.0, 1.9.0'dan yenidir: metin sıralaması değil sürüm sıralaması.
        foreach (var s in new[] { "1.10.0", "1.9.0" })
            Assert.Equal(HttpStatusCode.OK, (await Iste(HttpMethod.Post, Kod, Token(yonetici: true), Paket(s))).StatusCode);

        var p = (await (await Iste(HttpMethod.Get, Kok, Token())).Content.ReadFromJsonAsync<List<ProgramDto>>())!.Single();
        Assert.Equal(new[] { "1.10.0", "1.9.0" }, p.Paketler.Select(x => x.Surum));
        var (anahtar, icerik) = _sahte.Dosyalar.Single(d => d.Key.EndsWith("BeyannameIndirici-1.10.0.zip"));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(icerik)).ToLowerInvariant(), p.Paketler[0].Sha256);
        Assert.Equal(icerik.Length, p.Paketler[0].Boyut);
        Assert.Equal("deneme", p.Paketler[0].Yukleyen);

        var i = await (await Iste(HttpMethod.Get, Kod + "/indir", Token())).Content.ReadFromJsonAsync<ProgramIndirDto>();
        Assert.Equal("https://depo/" + anahtar, i!.Url);
        Assert.True(_sahte.Sure <= TimeSpan.FromMinutes(5));

        Assert.Equal(HttpStatusCode.Conflict, (await Iste(HttpMethod.Post, Kod, Token(yonetici: true), Paket("1.9.0"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Iste(HttpMethod.Delete, $"{Kod}/{p.Paketler[0].Id}", Token(yonetici: true))).StatusCode);
        Assert.EndsWith("BeyannameIndirici-1.9.0.zip", Assert.Single(_sahte.Dosyalar).Key);
    }

    [Fact]
    public async Task Yirmi_MB_siniri_yalniz_paket_yuklemede_yukselir()
    {
        // Boyut sınırını Kestrel uygular; bu yüzden gerçek sunucu, Program.cs'teki 20 MB ayarıyla.
        await using var app = await KurAsync(w => Microsoft.AspNetCore.Hosting.WebHostBuilderKestrelExtensions.UseKestrel(w, k =>
        {
            k.Listen(IPAddress.Loopback, 0);
            k.Limits.MaxRequestBodySize = 20 * 1024 * 1024;
        }));
        using var c = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        c.DefaultRequestHeaders.Authorization = new("Bearer", Token(yonetici: true));

        using var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            using var s = z.CreateEntry("BeyannameIndirici.exe", CompressionLevel.NoCompression).Open();
            s.Write(new byte[30 * 1024 * 1024]);
        }
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync(Kod, Dosya(ms.ToArray(), "BeyannameIndirici-1.0.0.zip"))).StatusCode);
        Assert.Equal(30, Assert.Single(_sahte.Dosyalar).Value.Length / 1024 / 1024);

        // Başka uçta sınır durur: ya 4xx/5xx döner ya da sunucu bağlantıyı keser.
        var kabul = false;
        try { kabul = (await c.PostAsync(Gazete + "/yukle", Dosya(new byte[30 * 1024 * 1024], "a.pdf"))).IsSuccessStatusCode; }
        catch (HttpRequestException) { }
        Assert.False(kabul);
        Assert.Single(_sahte.Dosyalar);
    }

    public static TheoryData<string, byte[]> BozukPaketler => new()
    {
        { "BeyannameIndirici-1.0.0.zip", "zip degil"u8.ToArray() },
        { "BeyannameIndirici-1.0.0.zip", Zip("baska.exe") },
        { "BeyannameIndirici-1.0.0.zip", Zip("BeyannameIndirici.exe", "ornek/uydurma.pdf") },
        { "BeyannameIndirici-1.0.0.zip", Zip("BeyannameIndirici.exe", "_log/a.log") },
        { "BeyannameIndirici.zip", Zip("BeyannameIndirici.exe") },
        { "Baska-1.0.0.zip", Zip("BeyannameIndirici.exe") }
    };

    [Theory, MemberData(nameof(BozukPaketler))]
    public async Task Bozuk_ya_da_veri_tasiyan_paket_reddedilir(string ad, byte[] icerik)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Iste(HttpMethod.Post, Kod, Token(yonetici: true), Dosya(icerik, ad))).StatusCode);
        Assert.Empty(_sahte.Dosyalar);
    }

    [Theory]
    [InlineData("http://www.resmigazete.gov.tr/a.pdf")]
    [InlineData("https://ornek.com/a.pdf")]
    [InlineData("https://www.resmigazete.gov.tr.ornek.com/a.pdf")]
    [InlineData("https://www.resmigazete.gov.tr@ornek.com/a.pdf")]
    [InlineData("https://www.resmigazete.gov.tr:8443/a.pdf")]
    [InlineData("https://localhost/a.pdf")]
    [InlineData("https://www.resmigazete.gov.tr/eskiler/a.htm")]
    [InlineData("file:///c:/a.pdf")]
    [InlineData("")]
    public async Task Yabanci_adrese_istek_gonderilmez(string adres)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Iste(HttpMethod.Post, Gazete + "/indir", Token(yonetici: true), JsonContent.Create(new { adres }))).StatusCode);
        Assert.Equal(0, _sahte.Gazete.Cagri);
        Assert.Empty(_sahte.Dosyalar);
    }

    [Fact]
    public async Task Gazeteden_yalniz_gercek_pdf_saklanir()
    {
        Task<HttpResponseMessage> Indir() => Iste(HttpMethod.Post, Gazete + "/indir", Token(yonetici: true), JsonContent.Create(new { adres = GecerliAdres }));

        _sahte.Gazete.Yanit = () => new(HttpStatusCode.OK) { Content = new StringContent("<html>bulunamadı</html>") };
        Assert.Equal(HttpStatusCode.BadRequest, (await Indir()).StatusCode);
        _sahte.Gazete.Yanit = () => new(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://ornek.com/a.pdf") } };
        Assert.Equal(HttpStatusCode.BadGateway, (await Indir()).StatusCode);
        _sahte.Gazete.Yanit = () => throw new HttpRequestException("kapalı");
        Assert.Equal(HttpStatusCode.BadGateway, (await Indir()).StatusCode);
        Assert.Empty(_sahte.Dosyalar);

        _sahte.Gazete.Yanit = () => new(HttpStatusCode.OK) { Content = new ByteArrayContent("%PDF-1.7 uydurma"u8.ToArray()) };
        var y = await Indir();
        Assert.Equal(HttpStatusCode.OK, y.StatusCode);
        Assert.Equal(7, (await y.Content.ReadFromJsonAsync<ResmiGazeteSonuc>())!.Id);
        Assert.Equal(DosyaYetkisi.ResmiGazeteSahibi, _sahte.Kayit!.CompanyId);
        Assert.Single(_sahte.Dosyalar);

        Assert.Equal(HttpStatusCode.OK, (await Iste(HttpMethod.Post, Gazete + "/yukle", Token(yonetici: true), Dosya("%PDF-1.4"u8.ToArray(), "elle.pdf"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Iste(HttpMethod.Post, Gazete + "/yukle", Token(yonetici: true), Dosya("metin"u8.ToArray(), "elle.pdf"))).StatusCode);
    }

    private sealed class Sahte : IFileStorage, IPresignUrlService, IFileCommandsRepository
    {
        public readonly Dictionary<string, byte[]> Dosyalar = new();
        public readonly SahteGazete Gazete = new();
        public TimeSpan Sure;
        public FileMetaDto? Kayit;

        public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct)
        {
            using var ms = new MemoryStream();
            await content.CopyToAsync(ms, ct);
            Dosyalar[key] = ms.ToArray();
        }
        public Task<Stream> OpenReadAsync(string key, CancellationToken ct) => Task.FromResult<Stream>(new MemoryStream(Dosyalar[key]));
        public Task DeleteAsync(string key, CancellationToken ct) { Dosyalar.Remove(key); return Task.CompletedTask; }
        public Task<string> GetReadUrlAsync(string key, TimeSpan ttl, CancellationToken ct) { Sure = ttl; return Task.FromResult("https://depo/" + key); }
        public Task<int> AddFileMetaAsync(FileMetaDto dto, CancellationToken ct) { Kayit = dto; return Task.FromResult(7); }
        public Task UpsertCompanyDocMetaAsync(FileMetaDto dto, CancellationToken ct) => throw new NotSupportedException();
        public Task DeleteFileMetaAsync(int id, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class SahteGazete : HttpMessageHandler
    {
        public int Cagri;
        public Func<HttpResponseMessage> Yanit = () => throw new InvalidOperationException("istek beklenmiyordu");
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) { Cagri++; return Task.FromResult(Yanit()); }
        protected override void Dispose(bool disposing) { }
    }
}
