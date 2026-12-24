using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniSales.Data;
using Xunit;

namespace MiniSales.Tests;

public sealed class ExportWebApplicationFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly SqliteConnection _conn;

    public ExportWebApplicationFactory()
    {
        _conn = new SqliteConnection("DataSource=:memory:");
        _conn.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(_conn));

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                options.DefaultScheme = TestAuthHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });
    }

    public HttpClient CreateAuthenticatedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.HeaderName, "1");
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _conn.Dispose();
    }
}

public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "TestScheme";
    public const string HeaderName = "X-Test-Auth";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var val) || val != "1")
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new[]
        {
            new Claim("sub", "test-user-1"),
            new Claim("name", "Test User"),
            new Claim("email", "test@minisales.local"),
            new Claim("role", "admin")
        };
        var identity = new ClaimsIdentity(claims, SchemeName, "name", "role");
        var principal = new ClaimsPrincipal(identity);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}

public class ExportEndpointTests : IClassFixture<ExportWebApplicationFactory>
{
    private readonly ExportWebApplicationFactory _factory;

    public ExportEndpointTests(ExportWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("https://minisales-v2.onrender.com", true)]
    [InlineData("https://ke-la.onrender.com", false)]
    [InlineData("http://minisales-v2.onrender.com", false)]
    public async Task Cors_ChiNhanHostCuaApp(string origin, bool allowed)
    {
        using var client = _factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/healthz");
        req.Headers.Add("Origin", origin);
        using var res = await client.SendAsync(req);
        Assert.Equal(allowed, res.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task ExportSalesWorkbook_Returns200_MimeType_ZipSignature_AndValidXLWorkbook()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var resp = await client.GetAsync("/api/v1/export/sales.xlsx");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            resp.Content.Headers.ContentType?.MediaType);

        var bytes = await resp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 4);
        Assert.Equal((byte)'P', bytes[0]);
        Assert.Equal((byte)'K', bytes[1]);
        Assert.Equal(0x03, bytes[2]);
        Assert.Equal(0x04, bytes[3]);

        using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);

        Assert.True(wb.Worksheets.Contains("HopDongBan"));
        Assert.True(wb.Worksheets.Contains("PhieuThuDatCoc"));
        Assert.True(wb.Worksheets.Contains("LenhGiaoXe"));
        Assert.True(wb.Worksheets.Contains("DonDaiLy_PheDuyet"));
        Assert.True(wb.Worksheets.Contains("ChiTietDonDaiLy"));

        var ordersSheet = wb.Worksheet("HopDongBan");
        Assert.Equal(1, ordersSheet.SheetView.SplitRow);
        Assert.Equal(XLColor.FromHtml("#0F766E"), ordersSheet.Cell(1, 1).Style.Fill.BackgroundColor);
        Assert.True((ordersSheet.LastRowUsed()?.RowNumber() ?? 0) >= 20);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("SO2603010001")]
    public async Task ExportOrderContractPdf_Returns200_PdfMime_AndPdfHeader(string idOrCode)
    {
        using var client = _factory.CreateAuthenticatedClient();
        var resp = await client.GetAsync($"/api/v1/export/orders/{idOrCode}/contract.pdf");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/pdf", resp.Content.Headers.ContentType?.MediaType);

        var bytes = await resp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("SO2603010001")]
    public async Task ExportOrderDeliveryPdf_Returns200_PdfMime_AndPdfHeader(string idOrCode)
    {
        using var client = _factory.CreateAuthenticatedClient();
        var resp = await client.GetAsync($"/api/v1/export/orders/{idOrCode}/delivery.pdf");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/pdf", resp.Content.Headers.ContentType?.MediaType);

        var bytes = await resp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Theory]
    [InlineData("/api/v1/export/orders/999999/contract.pdf")]
    [InlineData("/api/v1/export/orders/SO_NOT_FOUND_999/contract.pdf")]
    [InlineData("/api/v1/export/orders/999999/delivery.pdf")]
    [InlineData("/api/v1/export/orders/SO_NOT_FOUND_999/delivery.pdf")]
    public async Task ExportOrderPdf_InvalidId_Returns404(string path)
    {
        using var client = _factory.CreateAuthenticatedClient();
        var resp = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task ExportEndpoints_RequireAuthorization()
    {
        using var client = _factory.CreateClient();
        var resp = await client.GetAsync("/api/v1/export/sales.xlsx");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task ExportSalesSummaryPdf_Returns200_PdfMime_AndPdfHeader()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var resp = await client.GetAsync("/api/v1/export/sales.pdf");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/pdf", resp.Content.Headers.ContentType?.MediaType);

        var bytes = await resp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    [Fact]
    public async Task ExportTable_ExcelAndPdf_ReturnValidFiles_AndSsoEndpointsWork()
    {
        using var client = _factory.CreateAuthenticatedClient();
        var req = new
        {
            title = "Báo giá Bán xe",
            columns = new[] { "Số BG", "Khách hàng", "Giá trị" },
            rows = new object[][] { ["BG001", "Nguyễn Văn An", 939000000] }
        };

        var xlsxResp = await client.PostAsJsonAsync("/api/v1/export/table.xlsx", req);
        Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
        var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', xlsxBytes[0]);
        Assert.Equal((byte)'K', xlsxBytes[1]);

        var pdfResp = await client.PostAsJsonAsync("/api/v1/export/table.pdf", req);
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        using var anon = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var ssoLogin = await anon.GetAsync("/api/auth/sso/login?returnTo=/orders");
        Assert.Equal(HttpStatusCode.OK, ssoLogin.StatusCode);
        Assert.Equal("text/html", ssoLogin.Content.Headers.ContentType?.MediaType);
        var ssoHtml = await ssoLogin.Content.ReadAsStringAsync();
        Assert.Contains("VinaCore Cloud SSO", ssoHtml);
        Assert.Contains("/api/auth/sso/direct-login", ssoHtml);
        Assert.Contains("\"/orders\"", ssoHtml);

        var sess = await anon.GetFromJsonAsync<JsonElement>("/api/auth/session");
        Assert.False(sess.GetProperty("authenticated").GetBoolean());
        Assert.Equal("/sso-signin", sess.GetProperty("ssoLoginUrl").GetString());

        var emptyLogin = await anon.PostAsJsonAsync("/api/auth/login", new { email = "", password = "" });
        Assert.True(emptyLogin.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.MethodNotAllowed);
    }
}
