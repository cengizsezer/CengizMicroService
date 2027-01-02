using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FileApiService.Api.Api.Configuration;
using FileApiService.Api.Api.Controllers;
using FileApiService.Api.Core.Abstractions;
using FileApiService.Api.Core.Queries;
using FileApiService.Api.Domain.Commands;
using FileApiService.Api.Domain.Dtos;
using FileApiService.Api.Domain.Queries;
using FluentResults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SmallApiToolkit.Core.Extensions;
using SmallApiToolkit.Core.Response;

namespace FileApiService.UnitTests;

/// <summary>Gerçek controller ve gerçek yetki ayarı; depo ve MinIO yerine sahteleri.</summary>
public sealed class FileControllerYetkiTests : IAsyncLifetime
{
    private const string Anahtar = "yalniz-test-icin-uydurma-anahtar-0123456789";
    private const int Kayit201 = 1, Kayit105 = 2, KayitGenel = 3, KayitGazete = 4;
    private readonly Sahte _sahte = new();
    private WebApplication _app = null!;

    public async Task InitializeAsync()
    {
        var b = WebApplication.CreateBuilder();
        b.WebHost.UseTestServer();
        b.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Issuer"] = "i", ["Jwt:Audience"] = "a", ["Jwt:SigningKey"] = Anahtar });
        b.Services.AddControllers().AddApplicationPart(typeof(FileController).Assembly);
        b.Services.AddCors(o => o.AddPolicy("AllowAll", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
        b.Services.AddDosyaYetkisi(b.Configuration);
        foreach (var t in typeof(Sahte).GetInterfaces()) b.Services.AddSingleton(t, _sahte);
        _app = b.Build();
        _app.UseDosyaYetkisi("AllowAll");
        _app.MapControllers();
        _app.MapGet("/yetkisi-yazilmamis", () => "x");
        await _app.StartAsync();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    public static TheoryData<string, string> Uclar => new()
    {
        { "POST", "upload" }, { "POST", "company-docs/upload" }, { "POST", "uploads" }, { "GET", "company-docs/list?companyId=201" },
        { "GET", "download?id=1" }, { "GET", "download?id=3" }, { "GET", "files-info?companyId=201" }, { "GET", "files-info" }, { "DELETE", "delete?id=1" }
    };

    private static string Token(string? kiraci = "201", bool ajan = false, string anahtar = Anahtar, int dakika = 5, string? tur = null)
    {
        var c = new List<Claim> { new("sub", "1") };
        if (kiraci is not null) c.Add(new("tn", kiraci));
        if (ajan) c.Add(new("ajan_id", "x"));
        if (tur is not null) c.Add(new("ajan_turu", tur));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("i", "a", c, DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddMinutes(dakika),
            new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(anahtar)), SecurityAlgorithms.HmacSha256)));
    }

    private async Task<HttpStatusCode> Iste(string yontem, string yol, string? token, string companyId = "201")
    {
        var r = new HttpRequestMessage(new(yontem), yol.StartsWith('/') ? yol : "/api/file/v1/" + yol);
        if (token is not null) r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (yontem == "POST")
            r.Content = new MultipartFormDataContent
            {
                { new ByteArrayContent([1, 2]), "file", "a.pdf" }, { new StringContent(companyId), "companyId" }, { new StringContent("2026"), "year" }, { new StringContent("11"), "month" },
                { new StringContent("KDV1"), "declType" }, { new StringContent("Beyanname"), "docType" }, { new StringContent("VERGILEVHASI"), "docCategory" }, { new StringContent("genel"), "folder" }
            };
        return (await _app.GetTestClient().SendAsync(r)).StatusCode;
    }

    [Theory, MemberData(nameof(Uclar))]
    public async Task Girissiz_istek_401(string yontem, string yol)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await Iste(yontem, yol, null));
        Assert.Equal(HttpStatusCode.Unauthorized, await Iste(yontem, yol, Token(anahtar: "baska-bir-anahtar-0123456789-0123456789")));
        Assert.Equal(HttpStatusCode.Unauthorized, await Iste(yontem, yol, Token(dakika: -30)));
        Assert.Equal(0, _sahte.Cagri);
    }

    [Theory]
    [InlineData("POST", "upload")]
    [InlineData("POST", "company-docs/upload")]
    [InlineData("POST", "uploads")]
    [InlineData("GET", "company-docs/list?companyId=201")]
    [InlineData("GET", "files-info?companyId=201")]
    [InlineData("GET", "download?id=1")]
    [InlineData("GET", "download?id=3")]
    [InlineData("DELETE", "delete?id=1")]
    [InlineData("DELETE", "delete?id=3")]
    public async Task Kendi_kiracisinda_calisir(string yontem, string yol)
    {
        Assert.Equal(HttpStatusCode.OK, await Iste(yontem, yol, Token()));
        Assert.Equal(1, _sahte.Cagri);
    }

    [Theory]
    [InlineData("POST", "upload", HttpStatusCode.Forbidden)]
    [InlineData("POST", "company-docs/upload", HttpStatusCode.Forbidden)]
    [InlineData("GET", "company-docs/list?companyId=105", HttpStatusCode.Forbidden)]
    [InlineData("GET", "files-info?companyId=105", HttpStatusCode.Forbidden)]
    [InlineData("GET", "files-info?companyId=GENERIC", HttpStatusCode.Forbidden)]
    [InlineData("GET", "files-info", HttpStatusCode.Forbidden)]
    [InlineData("GET", "download?id=2", HttpStatusCode.NotFound)]
    [InlineData("DELETE", "delete?id=2", HttpStatusCode.NotFound)]
    [InlineData("GET", "download?id=99", HttpStatusCode.NotFound)]
    public async Task Baska_kiracinin_dosyasi_kapali(string yontem, string yol, HttpStatusCode beklenen)
    {
        Assert.Equal(beklenen, await Iste(yontem, yol, Token(), companyId: "105"));
        Assert.Equal(0, _sahte.Cagri);
    }

    [Fact]
    public async Task Resmi_gazete_belgesini_herkes_acar_kimse_bu_uctan_silemez()
    {
        Assert.Equal(HttpStatusCode.OK, await Iste("GET", "download?id=4", Token()));
        Assert.Equal(HttpStatusCode.NotFound, await Iste("DELETE", "delete?id=4", Token()));
    }

    [Fact]
    public async Task Kiracisiz_token_kiraci_kaydini_acamaz() => Assert.Equal(HttpStatusCode.NotFound, await Iste("GET", "download?id=1", Token(kiraci: null)));

    [Theory, MemberData(nameof(Uclar))]
    public async Task Ajan_yalniz_genel_yukleme_yapar(string yontem, string yol) =>
        Assert.Equal(yol == "uploads" ? HttpStatusCode.OK : HttpStatusCode.Forbidden, await Iste(yontem, yol, Token(ajan: true)));

    [Theory, MemberData(nameof(Uclar))]
    public async Task Beyanname_programi_hicbir_uca_giremez(string yontem, string yol) =>
        Assert.Equal(HttpStatusCode.Forbidden, await Iste(yontem, yol, Token(ajan: true, tur: "Beyanname")));

    [Fact]
    public async Task Orka_ajani_genel_yuklemeye_devam_eder() => Assert.Equal(HttpStatusCode.OK, await Iste("POST", "uploads", Token(ajan: true, tur: "Orka")));

    [Fact]
    public async Task Yetkisi_yazilmamis_uc_da_kapali() => Assert.Equal(HttpStatusCode.Unauthorized, await Iste("GET", "/yetkisi-yazilmamis", null));

    [Fact]
    public async Task Tarayici_on_istegi_tokensiz_gecer()
    {
        var r = new HttpRequestMessage(HttpMethod.Options, "/api/file/v1/download?id=1");
        r.Headers.Add("Origin", "http://localhost:2000");
        r.Headers.Add("Access-Control-Request-Method", "GET");
        r.Headers.Add("Access-Control-Request-Headers", "authorization");
        var y = await _app.GetTestClient().SendAsync(r);
        Assert.True(y.IsSuccessStatusCode);
        Assert.True(y.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public void Anahtarsiz_acilmaz() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddDosyaYetkisi(new ConfigurationBuilder().Build()));

    [Theory]
    [InlineData("ocelot.json")]
    [InlineData("ocelot.Docker.json")]
    [InlineData("ocelot.Development.json")]
    public void Gateway_dosya_rotasi_token_ister(string dosya)
    {
        var yol = Path.Combine(Depo(), "src", "AppGateways", "WebAppGateway", "Web.ApiGateway", "Configurations", dosya);
        using var j = JsonDocument.Parse(File.ReadAllText(yol), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var rotalar = j.RootElement.GetProperty("Routes").EnumerateArray().Where(r => r.GetProperty("DownstreamPathTemplate").GetString()!.StartsWith("/api/file/")).ToList();
        Assert.NotEmpty(rotalar);
        Assert.All(rotalar, r => Assert.Equal("Bearer", r.GetProperty("AuthenticationOptions").GetProperty("AuthenticationProviderKey").GetString()));
    }

    private static string Depo([CallerFilePath] string bu = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(bu)!, "..", "..", ".."));

    private sealed class Sahte : IAddFilesCommandHandler, IAddCompanyDocCommandHandler, IAddGenericFileCommandHandler, IGetCompanyDocsInfoQueryHandler, IDownloadFileQueryHandler,
        IGetFilesInfoQueryHandler, IDeleteFileCommandHandler, IFileQueriesRepository
    {
        public int Cagri;
        private Task<HttpDataResponse<T>> Say<T>(T v) { Cagri++; return Task.FromResult(HttpDataResponses.AsOK(v)); }
        public Task<HttpDataResponse<bool>> HandleAsync(AddFilesCommand c, CancellationToken ct) => Say(true);
        public Task<HttpDataResponse<bool>> HandleAsync(AddCompanyDocCommand c, CancellationToken ct) => Say(true);
        public Task<HttpDataResponse<GenericUploadResultDto>> HandleAsync(AddGenericFileCommand c, CancellationToken ct) => Say(new GenericUploadResultDto());
        public Task<HttpDataResponse<IEnumerable<CompanyDocInfoDto>>> HandleAsync(GetCompanyDocsInfoQuery q, CancellationToken ct) => Say(Enumerable.Empty<CompanyDocInfoDto>());
        public Task<HttpDataResponse<FileDto>> HandleAsync(DownloadFileQuery q, CancellationToken ct) => Say(new FileDto());
        public Task<HttpDataResponse<IEnumerable<FileInfoDto>>> HandleAsync(GetFilesInfoQuery q, CancellationToken ct) => Say(Enumerable.Empty<FileInfoDto>());
        public Task<HttpDataResponse<bool>> HandleAsync(DeleteFileCommand c, CancellationToken ct) => Say(true);

        public Task<Result<FileMetaDto>> GetMetaByIdAsync(int id, CancellationToken ct) => Task.FromResult(id switch
        {
            Kayit201 => Result.Ok(new FileMetaDto { CompanyId = "201" }),
            Kayit105 => Result.Ok(new FileMetaDto { CompanyId = "105" }),
            KayitGenel => Result.Ok(new FileMetaDto { CompanyId = "GENERIC" }),
            KayitGazete => Result.Ok(new FileMetaDto { CompanyId = DosyaYetkisi.ResmiGazeteSahibi }),
            _ => Result.Fail<FileMetaDto>("yok")
        });
        public Task<IEnumerable<FileInfoDto>> GetFilesInfo(string? a, string? b, string? c, string? d, string? e, CancellationToken ct) => throw new NotSupportedException();
        public Task<IEnumerable<FileInfoDto>> GetFilesInfo(CancellationToken ct) => throw new NotSupportedException();
        public Task<int> CountFiles(string? a, string? b, string? c, CancellationToken ct) => throw new NotSupportedException();
    }
}
