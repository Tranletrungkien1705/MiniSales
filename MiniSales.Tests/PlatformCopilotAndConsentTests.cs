using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniSales.Data;
using Xunit;

namespace MiniSales.Tests;

public sealed class SalesPlatformWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"minisales_plat_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = SalesRoleAuthHandler.SchemeName;
                options.DefaultChallengeScheme = SalesRoleAuthHandler.SchemeName;
                options.DefaultScheme = SalesRoleAuthHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, SalesRoleAuthHandler>(SalesRoleAuthHandler.SchemeName, _ => { });
        });
    }

    public HttpClient CreateRoleClient(params string[] roles)
    {
        var client = CreateClient();
        if (roles.Length > 0)
        {
            client.DefaultRequestHeaders.Add(SalesRoleAuthHandler.HeaderName, string.Join(",", roles));
        }
        return client;
    }

    public new void Dispose()
    {
        base.Dispose();
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { }
        }
    }
}

public sealed class SalesRoleAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "SalesRoleTest";
    public const string HeaderName = "X-Test-Roles";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var rawRoles) || string.IsNullOrWhiteSpace(rawRoles))
            return Task.FromResult(AuthenticateResult.NoResult());

        var roles = rawRoles.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var claims = new List<Claim>
        {
            new("sub", $"user-{string.Join("-", roles)}"),
            new("name", "Sales Test Operator"),
            new("email", "operator@minisales.local")
        };
        foreach (var r in roles) claims.Add(new Claim("role", r));

        var identity = new ClaimsIdentity(claims, SchemeName, "name", "role");
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}

public sealed class PlatformCopilotAndConsentTests : IClassFixture<SalesPlatformWebFactory>
{
    private readonly SalesPlatformWebFactory _factory;

    public PlatformCopilotAndConsentTests(SalesPlatformWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ConsentEndpoints_EnforceTier1_AndPersistExportRevoke()
    {
        using var client = _factory.CreateRoleClient("TVBH");

        var policyResp = await client.GetAsync("/api/v1/consent/policy");
        Assert.Equal(HttpStatusCode.OK, policyResp.StatusCode);
        var policyJson = await policyResp.Content.ReadAsStringAsync();
        Assert.Contains("2026.1", policyJson);

        var badResp = await client.PostAsJsonAsync("/api/v1/consent/accept", new
        {
            userId = "user-TVBH",
            email = "operator@minisales.local",
            fullName = "Nguyễn TVBH",
            consentProfileAndLogin = false,
            consentPreferencesAndAiHistory = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);

        var okResp = await client.PostAsJsonAsync("/api/v1/consent/accept", new
        {
            userId = "user-TVBH",
            email = "operator@minisales.local",
            fullName = "Nguyễn TVBH",
            role = "TVBH",
            systemCode = "MiniSales",
            consentProfileAndLogin = true,
            consentPreferencesAndAiHistory = true
        });
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);

        var exportResp = await client.GetAsync("/api/v1/consent/export?userId=user-TVBH");
        Assert.Equal(HttpStatusCode.OK, exportResp.StatusCode);
        Assert.Contains("operator@minisales.local", await exportResp.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SalesCopilot_EnforcesRbac_ReadOnlyTools_AndConfirmBeforeWriteOrder()
    {
        using var tvbhClient = _factory.CreateRoleClient("TVBH");
        using var mgrClient = _factory.CreateRoleClient("Trưởng phòng KD");
        using var guestClient = _factory.CreateClient();

        // 1. Meta exposes role-filtered tools
        var metaResp = await tvbhClient.GetAsync("/api/v1/copilot/meta");
        Assert.Equal(HttpStatusCode.OK, metaResp.StatusCode);
        var metaJson = await metaResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SalesCopilot", metaJson.GetProperty("persona").GetProperty("botName").GetString());
        var tvbhTools = metaJson.GetProperty("allowedTools").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToList();
        Assert.Contains("check_vehicle_stock", tvbhTools);
        Assert.Contains("calculate_quote_and_discount", tvbhTools);
        Assert.Contains("create_sales_order_draft", tvbhTools);
        Assert.DoesNotContain("get_sales_kpi_summary", tvbhTools);

        // 2. ReadOnly tools: check stock + quote & >10% discount guard
        var stockResp = await tvbhClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Kiểm tra tồn kho xe Tucson" });
        Assert.Equal(HttpStatusCode.OK, stockResp.StatusCode);
        var stockJson = await stockResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("check_vehicle_stock", stockJson.GetProperty("toolExecuted").GetString());
        Assert.True(stockJson.GetProperty("table").GetProperty("rows").GetArrayLength() >= 1);

        var quoteResp = await tvbhClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Tính báo giá Tucson chiết khấu 12%" });
        Assert.Equal(HttpStatusCode.OK, quoteResp.StatusCode);
        var quoteJson = await quoteResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("calculate_quote_and_discount", quoteJson.GetProperty("toolExecuted").GetString());
        Assert.Contains("10%", quoteJson.GetProperty("reply").GetString());

        // 3. RBAC blocks TVBH (403) and unauthenticated Guest (401) while Trưởng phòng KD succeeds
        var deniedTvbh = await tvbhClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Xem báo cáo KPI doanh số" });
        Assert.Equal(HttpStatusCode.Forbidden, deniedTvbh.StatusCode);
        var deniedGuest = await guestClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Tạo đơn hàng cho anh Hùng 0903123456" });
        Assert.Equal(HttpStatusCode.Unauthorized, deniedGuest.StatusCode);

        var kpiOk = await mgrClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Xem báo cáo KPI doanh số" });
        Assert.Equal(HttpStatusCode.OK, kpiOk.StatusCode);
        var kpiJson = await kpiOk.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("get_sales_kpi_summary", kpiJson.GetProperty("toolExecuted").GetString());

        // 4. Confirm-Before-Write: staging order does NOT persist until confirmed
        int ordersBefore;
        using (var scope = _factory.Services.CreateScope())
        {
            ordersBefore = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Orders.CountAsync();
        }

        var draftResp = await tvbhClient.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Lập đơn bán hàng cho chị Lan 0912345678 xe Tucson" });
        Assert.Equal(HttpStatusCode.OK, draftResp.StatusCode);
        var draftJson = await draftResp.Content.ReadFromJsonAsync<JsonElement>();
        var actionId = draftJson.GetProperty("pendingAction").GetProperty("actionId").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(actionId));

        using (var scope = _factory.Services.CreateScope())
        {
            Assert.Equal(ordersBefore, await scope.ServiceProvider.GetRequiredService<AppDbContext>().Orders.CountAsync());
        }

        var confResp = await tvbhClient.PostAsync($"/api/v1/copilot/confirm/{actionId}", null);
        Assert.Equal(HttpStatusCode.OK, confResp.StatusCode);
        var confJson = await confResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("create_sales_order_draft", confJson.GetProperty("toolExecuted").GetString());
        Assert.StartsWith("SO", confJson.GetProperty("entityCode").GetString());

        using (var scope = _factory.Services.CreateScope())
        {
            Assert.Equal(ordersBefore + 1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().Orders.CountAsync());
        }
    }

    [Fact]
    public async Task Copilot_KhachChuaDangNhap_KhongDocKhongGhiDuocGi()
    {
        using var guest = _factory.CreateRoleClient();
        using var staff = _factory.CreateRoleClient("TVBH");
        var meta = await guest.GetFromJsonAsync<JsonElement>("/api/v1/copilot/meta");
        Assert.False(meta.GetProperty("authenticated").GetBoolean());
        Assert.Empty(meta.GetProperty("allowedTools").EnumerateArray());
        foreach (var message in new[] { "Kiểm tra tồn kho xe Tucson", "Xem báo cáo KPI doanh số", "Lập đơn bán hàng cho chị Lan 0912345678 xe Tucson" })
        {
            var resp = await guest.PostAsJsonAsync("/api/v1/copilot/chat", new { message, role = "Admin" });
            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
            foreach (var field in new[] { "toolExecuted", "table", "pendingAction", "entityCode" })
                Assert.True(!body.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null, $"{message}: {field}");
        }
        foreach (var path in new[] { "apis", "history", "audit" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync($"/api/v1/copilot/{path}")).StatusCode);

        // Khách không xác nhận hay hủy hộ được thẻ của người đúng vai; người đó vẫn dùng bình thường.
        var draft = await staff.PostAsJsonAsync("/api/v1/copilot/chat", new { message = "Lập đơn bán hàng cho chị Lan 0912345678 xe Tucson" });
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var id = (await draft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("pendingAction").GetProperty("actionId").GetString();
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync($"/api/v1/copilot/confirm/{id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsync($"/api/v1/copilot/cancel/{id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/api/v1/copilot/cancel/{id}", null)).StatusCode);
    }
}
