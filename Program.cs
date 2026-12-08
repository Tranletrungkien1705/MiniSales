using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniSales.Data;
using MiniSales.Models;
using MiniSales.Services;
using Serilog;
using VinaCore.Core;
using VinaCore.Core.Copilot;

JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("minisales");

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
builder.WebHost.UseUrls($"http://0.0.0.0:{Environment.GetEnvironmentVariable("PORT") ?? "8080"}");

var conn = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=minisales.db";
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (DbUtil.IsPostgres(conn)) o.UseNpgsql(DbUtil.ToNpgsql(conn));
    else o.UseSqlite(conn);
});
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<ISalesService, SalesService>();
builder.Services.AddScoped<IDeliveryOrderService, DeliveryOrderService>();
builder.Services.AddScoped<IDealerOrderService, DealerOrderService>();
builder.Services.AddScoped<IMasterService, MasterService>();
builder.Services.AddScoped<IBiReportService, BiReportService>();
builder.Services.AddScoped<IExportService, ExportService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IVinaCopilotTool, CheckVehicleStockTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CalculateQuoteAndDiscountTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreateSalesLeadDraftTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreateSalesOrderDraftTool>();
builder.Services.AddSingleton<IVinaCopilotTool, GetSalesKpiSummaryTool>();
builder.Services.AddVinaCorePlatform(opts =>
{
    opts.ConnectionString = conn;
    opts.SystemCode = "MiniSales";
    opts.Persona = new VinaCopilotPersona(
        BotName: "SalesCopilot",
        SystemCode: "MiniSales",
        RoleTitle: "Trợ lý Bán xe · TVBH & Trưởng phòng KD",
        WelcomeMessage: "Xin chào! Tôi là SalesCopilot (Gemini 3.5 Flash AI v1.2.0) của MiniSales. Tôi hỗ trợ trọn luồng O2C 7 bước: Lead → Báo giá lăn bánh & CK >10% → Duyệt hạn mức → HĐMB/Cọc → Phân bổ VIN/PDI → Lệnh giao xe DO & HĐĐT TT78 → Báo cáo P&L.",
        SuggestedPrompts:
        [
            "Kiểm tra tồn kho xe Tucson",
            "Tính báo giá Tucson chiết khấu 12%",
            "Tạo lead khách hàng anh Hùng 0903123456 quan tâm Accent",
            "Lập đơn bán hàng cho chị Lan 0912345678 xe Creta",
            "Xem báo cáo KPI doanh số"
        ],
        SystemInstruction: "Bạn vận hành theo Luồng O2C Ô tô 7 bước (B1 Tiếp nhận Lead -> B2 Báo giá & Dự toán lăn bánh -> B3 Duyệt CK >10% & Hạn mức Đại lý -> B4 Ký HĐMB & Thu cọc -> B5 Phân bổ VIN & Kiểm tra PDI -> B6 Lệnh Giao xe DO, Vay NH & HĐĐT TT78 -> B7 Bàn giao & P&L). Ưu tiên gọi tool thực tế; mọi thao tác ghi DB phải qua Thẻ Xác Nhận.");
});
builder.Services.AddHttpClient();

var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? "https://minisso.onrender.com";
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? "service-secret-demo";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = ssoAuthority,
        ValidateAudience = false, ValidateLifetime = true, NameClaimType = "name", RoleClaimType = "role"
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (string.IsNullOrEmpty(ctx.Token) && ctx.Request.Cookies.TryGetValue("vc_access_token", out var cookieToken))
                ctx.Token = cookieToken;
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddFleetObs();

var app = builder.Build();
app.UseForwardedHeaders();

if (DbUtil.IsPostgres(conn))
{
    // Non-blocking background seeding on PostgreSQL so /healthz responds immediately on cold start
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = app.Services.CreateScope();
                await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
                Log.Information("PostgreSQL background seeding completed.");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "PostgreSQL background seeding failed.");
            }
        });
    });
}
else
{
    using var scope = app.Services.CreateScope();
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
}

app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "minisales");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/whoami", (ClaimsPrincipal u) => Results.Ok(new
{
    app = "minisales",
    sub = u.FindFirst("sub")?.Value, name = u.Identity?.Name ?? u.FindFirst("name")?.Value,
    email = u.FindFirst("email")?.Value, tenant = u.FindFirst("tenant")?.Value,
    roles = u.FindAll("role").Select(c => c.Value)
})).RequireAuthorization();

app.MapPost("/api/auth/login", async (LoginDto dto, HttpContext ctx, IHttpClientFactory httpFactory) =>
{
    if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
        return Results.BadRequest(new { error = "Vui lòng nhập đầy đủ email và mật khẩu." });

    var email = dto.Email.Trim();
    var tokenUrl = $"{ssoAuthority.TrimEnd('/')}/oauth/token";
    HttpResponseMessage? resp = null;
    string body = "";
    Exception? lastEx = null;

    for (var attempt = 0; attempt < 2; attempt++)
    {
        try
        {
            var client = httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(35);
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["username"] = email,
                ["password"] = dto.Password,
                ["client_id"] = "fleet-service",
                ["client_secret"] = ssoClientSecret,
                ["scope"] = "openid profile email roles api"
            });
            resp = await client.PostAsync(tokenUrl, form, ctx.RequestAborted);
            body = await resp.Content.ReadAsStringAsync(ctx.RequestAborted);
            if ((int)resp.StatusCode < 500) break;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            lastEx = ex;
        }
        if (attempt == 0) await Task.Delay(2000, ctx.RequestAborted);
    }

    if (resp is null)
        return Results.Json(new { error = $"Không kết nối được máy chủ xác thực SSO: {lastEx?.Message}" }, statusCode: 502);

    if (!resp.IsSuccessStatusCode)
        return Results.Json(new { error = "Sai email hoặc mật khẩu." }, statusCode: 401);

    string? accessToken = null;
    try
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("access_token", out var tokEl))
            accessToken = tokEl.GetString();
    }
    catch { }

    if (string.IsNullOrWhiteSpace(accessToken))
        return Results.Json(new { error = "Sai email hoặc mật khẩu." }, statusCode: 401);

    ctx.Response.Cookies.Append("vc_access_token", accessToken, new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = ctx.Request.IsHttps,
        Expires = DateTimeOffset.UtcNow.AddHours(8),
        Path = "/"
    });

    return Results.Ok(new { access_token = accessToken, token_type = "Bearer", email });
}).AllowAnonymous();

app.MapPost("/api/auth/logout", (HttpContext ctx) =>
{
    ctx.Response.Cookies.Delete("vc_access_token", new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = ctx.Request.IsHttps,
        Path = "/"
    });
    return Results.Ok(new { ok = true });
}).AllowAnonymous();

app.MapGet("/api/auth/session", (ClaimsPrincipal u) =>
{
    var auth = u.Identity?.IsAuthenticated == true;
    return Results.Ok(new
    {
        authenticated = auth,
        name = auth ? (u.Identity?.Name ?? u.FindFirst("name")?.Value ?? u.FindFirst("email")?.Value) : null,
        email = auth ? u.FindFirst("email")?.Value : null,
        roles = auth ? u.FindAll("role").Select(c => c.Value).ToArray() : Array.Empty<string>()
    });
}).AllowAnonymous();

app.Use(async (ctx, next) =>
{
    var key = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(key)) ctx.Request.Cookies.TryGetValue(TenantContext.CookieName, out key);
    if (!string.IsNullOrWhiteSpace(key))
    {
        using var lookup = app.Services.CreateScope();
        var ldb = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = await ldb.Orgs.FirstOrDefaultAsync(o => o.ApiKey == key);
        if (org != null) ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId = org.Id;
    }
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/healthz", () => "ok").AllowAnonymous();

// ===== Hợp đồng bán xe (SalesOrder) =====
app.MapPost("/api/orders", async (CreateOrderDto dto, ISalesService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Model))
        return Results.BadRequest(new { error = "Cần CustomerName và Model." });
    try { return Results.Ok(await svc.CreateAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/orders", async (ISalesService svc, string? status, string? dealer, string? q, int page = 1, int pageSize = 500) =>
    Results.Ok(await svc.ListAsync(status, dealer, q, page, pageSize))).RequireAuthorization();

app.MapGet("/api/orders/{code}", async (string code, ISalesService svc) =>
{
    var r = await svc.DetailAsync(code);
    return r is null ? Results.NotFound(new { code }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/v1/orders/{code}/sign", async (string code, ISalesService svc) =>
{
    try { var r = await svc.SignOrderAsync(code); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/orders/{code}/assign-vin", async (string code, AssignVinDto dto, ISalesService svc) =>
{
    try { var r = await svc.AssignVinAsync(code, dto.Vin); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/orders/{code}/deposit", async (string code, PayDto dto, ISalesService svc) =>
{
    try { var r = await svc.PayAsync(code, "Deposit", dto.Amount, dto.RefNo, dto.MethodCode, dto.Notes); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/orders/{code}/pay", async (string code, PayDto dto, ISalesService svc) =>
{
    try { var r = await svc.PayAsync(code, "Payment", dto.Amount, dto.RefNo, dto.MethodCode, dto.Notes); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/orders/{code}/deliver", async (string code, ISalesService svc) =>
{
    try { var r = await svc.DeliverAsync(code); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/orders/{code}/close", async (string code, ISalesService svc) =>
{
    try { var r = await svc.CloseOrderAsync(code); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/orders/{code}/cancel", async (string code, CancelOrderDto? dto, ISalesService svc) =>
{
    try { var r = await svc.CancelAsync(code, dto?.Reason, dto?.ForfeitFee ?? 0m); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/orders/{code}/cancel", async (string code, CancelOrderDto? dto, ISalesService svc) =>
{
    try { var r = await svc.CancelAsync(code, dto?.Reason, dto?.ForfeitFee ?? 0m); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/orders/{code}/request-cancel", async (string code, CancelOrderDto dto, ISalesService svc) =>
{
    try { var r = await svc.RequestCancelAsync(code, dto.Reason ?? "", dto.ForfeitFee); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/orders/{code}/request-return", async (string code, ReturnOrderDto dto, ISalesService svc) =>
{
    try { var r = await svc.RequestReturnAsync(code, dto.Reason, dto.RestockingFee); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/orders/{code}/complete-return", async (string code, ClaimsPrincipal u, ISalesService svc) =>
{
    try { var actor = u.FindFirst("email")?.Value ?? u.Identity?.Name; var r = await svc.CompleteReturnAsync(code, actor); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== Bank Loans, Refunds & SLA Automation =====
app.MapGet("/api/v1/bank-loans", async (ISalesService svc, string? status, string? q, int page = 1, int pageSize = 25) =>
    Results.Ok(await svc.ListBankLoansAsync(status, q, page, pageSize))).RequireAuthorization();

app.MapPost("/api/v1/bank-loans", async (CreateBankLoanDto dto, ISalesService svc) =>
{
    try { return Results.Ok(await svc.CreateBankLoanAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/bank-loans/{loanNo}/transition", async (string loanNo, BankLoanTransitionDto dto, ISalesService svc) =>
{
    try { var r = await svc.TransitionBankLoanAsync(loanNo, dto); return r is null ? Results.NotFound(new { loanNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/v1/refunds", async (ISalesService svc, string? status, string? q, int page = 1, int pageSize = 25) =>
    Results.Ok(await svc.ListRefundVouchersAsync(status, q, page, pageSize))).RequireAuthorization();

app.MapPost("/api/v1/refunds/{voucherNo}/action", async (string voucherNo, RefundActionDto dto, ClaimsPrincipal u, ISalesService svc) =>
{
    try { var actor = u.FindFirst("email")?.Value ?? u.Identity?.Name; var r = await svc.ActionRefundVoucherAsync(voucherNo, dto, actor); return r is null ? Results.NotFound(new { voucherNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/v1/sla-alerts", async (ISalesService svc, string? status, int page = 1, int pageSize = 25) =>
    Results.Ok(await svc.ListSlaAlertsAsync(status, page, pageSize))).RequireAuthorization();

app.MapPost("/api/v1/sla-alerts/sweep", async (ISalesService svc) =>
    Results.Ok(await svc.RunSlaSweepAsync())).RequireAuthorization();

app.MapPost("/api/v1/sla-alerts/{alertCode}/resolve", async (string alertCode, ISalesService svc) =>
{
    var r = await svc.ResolveSlaAlertAsync(alertCode);
    return r is null ? Results.NotFound(new { alertCode }) : Results.Ok(r);
}).RequireAuthorization();

app.MapGet("/api/stats", async (ISalesService svc) => Results.Ok(await svc.StatsAsync())).RequireAuthorization();

// ===== Lead -> Qualified -> Quotation -> SalesContract -> SalesOrder -> Invoice =====
app.MapGet("/api/leads", async (ISalesService svc, string? status, string? q, int page = 1, int pageSize = 300) =>
    Results.Ok(await svc.ListLeadsAsync(status, q, page, pageSize))).RequireAuthorization();

app.MapPost("/api/leads", async (CreateLeadDto dto, ISalesService svc) =>
{
    try { return Results.Ok(await svc.CreateLeadAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/leads/{code}/contact", async (string code, NoteActionDto? dto, ISalesService svc) =>
{
    try { var r = await svc.ContactLeadAsync(code, dto?.Note); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/leads/{code}/qualify", async (string code, NoteActionDto? dto, ISalesService svc) =>
{
    try { var r = await svc.QualifyLeadAsync(code, dto?.Note); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/leads/{code}/lost", async (string code, LostLeadDto dto, ISalesService svc) =>
{
    try { var r = await svc.MarkLeadLostAsync(code, dto.ReasonCode, dto.Note); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/leads/{code}/convert-quote", async (string code, ConvertLeadDto dto, ISalesService svc) =>
{
    try
    {
        var r = await svc.ConvertLeadToQuoteAsync(code, dto.ListPrice, dto.Discount);
        return r is null ? Results.NotFound(new { code, error = "Không tìm thấy khách hàng." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/quotations", async (ISalesService svc, string? status, string? q, int page = 1, int pageSize = 300) =>
    Results.Ok(await svc.ListQuotationsAsync(status, q, page, pageSize))).RequireAuthorization();

app.MapPost("/api/quotations", async (CreateQuotationDto dto, ISalesService svc) =>
{
    try { return Results.Ok(await svc.CreateQuotationAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/quotations/{quoteNo}", async (string quoteNo, ISalesService svc) =>
{
    var r = await svc.DetailQuotationAsync(quoteNo);
    return r is null ? Results.NotFound(new { quoteNo }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/v1/quotations/{quoteNo}/submit-approval", async (string quoteNo, ISalesService svc) =>
{
    try { var r = await svc.SubmitQuotationApprovalAsync(quoteNo); return r is null ? Results.NotFound(new { quoteNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/quotations/{quoteNo}/approve", async (string quoteNo, ClaimsPrincipal u, ISalesService svc) =>
{
    try { var actor = u.FindFirst("email")?.Value ?? u.Identity?.Name; var r = await svc.ApproveQuotationAsync(quoteNo, actor); return r is null ? Results.NotFound(new { quoteNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/quotations/{quoteNo}/reject", async (string quoteNo, RejectQuotationDto dto, ClaimsPrincipal u, ISalesService svc) =>
{
    try { var actor = u.FindFirst("email")?.Value ?? u.Identity?.Name; var r = await svc.RejectQuotationAsync(quoteNo, dto.Reason, actor); return r is null ? Results.NotFound(new { quoteNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/quotations/{quoteNo}/send", async (string quoteNo, ISalesService svc) =>
{
    try { var r = await svc.SendQuotationAsync(quoteNo); return r is null ? Results.NotFound(new { quoteNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/quotations/{quoteNo}/accept", async (string quoteNo, ISalesService svc) =>
{
    try { var r = await svc.AcceptQuotationAsync(quoteNo); return r is null ? Results.NotFound(new { quoteNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/quotations/{quoteNo}/convert-order", async (string quoteNo, ConvertQuoteDto? dto, ISalesService svc) =>
{
    try { var r = await svc.ConvertQuotationToOrderAsync(quoteNo, dto); return r is null ? Results.NotFound(new { quoteNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== SalesContracts =====
app.MapGet("/api/v1/contracts", async (ISalesService svc, string? status, string? q, int page = 1, int pageSize = 300) =>
    Results.Ok(await svc.ListContractsAsync(status, q, page, pageSize))).RequireAuthorization();

app.MapPost("/api/v1/contracts", async (CreateContractDto dto, ISalesService svc) =>
{
    try { return Results.Ok(await svc.CreateContractAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/contracts/{contractNo}/sign", async (string contractNo, ClaimsPrincipal u, ISalesService svc) =>
{
    try { var actor = u.FindFirst("email")?.Value ?? u.Identity?.Name; var r = await svc.SignContractAsync(contractNo, actor); return r is null ? Results.NotFound(new { contractNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/contracts/{contractNo}/convert-order", async (string contractNo, ConvertQuoteDto? dto, ISalesService svc) =>
{
    try { var r = await svc.ConvertContractToOrderAsync(contractNo, dto); return r is null ? Results.NotFound(new { contractNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== Invoices & TT78 2.1.0 =====
app.MapGet("/api/invoices", async (ISalesService svc, string? status, string? q, int page = 1, int pageSize = 300) =>
    Results.Ok(await svc.ListInvoicesAsync(status, q, page, pageSize))).RequireAuthorization();

app.MapPost("/api/orders/{code}/invoice", async (string code, IssueInvoiceDto? dto, ISalesService svc) =>
{
    try { var r = await svc.IssueInvoiceAsync(code, dto); return r is null ? Results.NotFound(new { code }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/v1/invoices/{invoiceNo}/xml", async (string invoiceNo, ISalesService svc) =>
{
    var xml = await svc.GetInvoiceXmlAsync(invoiceNo);
    return xml is null ? Results.NotFound(new { invoiceNo }) : Results.File(Encoding.UTF8.GetBytes(xml), "application/xml; charset=utf-8", $"{invoiceNo}-tt78.xml");
}).RequireAuthorization();

app.MapPost("/api/v1/invoices/{invoiceNo}/validate-tt78", async (string invoiceNo, ISalesService svc) =>
{
    var r = await svc.ValidateTt78Async(invoiceNo);
    return r is null ? Results.NotFound(new { invoiceNo }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/v1/invoices/{invoiceNo}/send-hilo", async (string invoiceNo, ISalesService svc) =>
{
    try { var r = await svc.SendHiloAsync(invoiceNo); return r is null ? Results.NotFound(new { invoiceNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/invoices/{invoiceNo}/cancel", async (string invoiceNo, CancelInvoiceDto dto, ISalesService svc) =>
{
    try { var r = await svc.CancelInvoiceAsync(invoiceNo, dto.Reason); return r is null ? Results.NotFound(new { invoiceNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/invoices/{invoiceNo}/nd70", async (string invoiceNo, InvoiceNd70Dto dto, ISalesService svc) =>
{
    try { var r = await svc.HandleInvoiceNd70Async(invoiceNo, dto); return r is null ? Results.NotFound(new { invoiceNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/v1/audit-logs", async (ISalesService svc, string? entityType, string? entityCode, int page = 1, int pageSize = 50) =>
    Results.Ok(await svc.ListAuditLogsAsync(entityType, entityCode, page, pageSize))).RequireAuthorization();

// ===== Lệnh xuất/giao xe (Delivery Order) =====
app.MapPost("/api/delivery-orders", async (CreateDeliveryOrderDto dto, IDeliveryOrderService svc) =>
{
    try { return Results.Ok(await svc.CreateAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/delivery-orders", async (IDeliveryOrderService svc, string? status, string? dealer, string? orderCode, int page = 1, int pageSize = 500) =>
    Results.Ok(await svc.ListAsync(status, dealer, orderCode, page, pageSize))).RequireAuthorization();

app.MapGet("/api/delivery-orders/stats", async (IDeliveryOrderService svc) =>
    Results.Ok(await svc.StatsAsync())).RequireAuthorization();

app.MapGet("/api/delivery-orders/{doNo}", async (string doNo, IDeliveryOrderService svc) =>
{
    var r = await svc.DetailAsync(doNo);
    return r is null ? Results.NotFound(new { deliveryOrderNo = doNo }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/delivery-orders/{doNo}/approve", async (string doNo, IDeliveryOrderService svc) =>
{
    try { var r = await svc.ApproveAsync(doNo); return r is null ? Results.NotFound(new { deliveryOrderNo = doNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/delivery-orders/{doNo}/dispatch", async (string doNo, IDeliveryOrderService svc) =>
{
    try { var r = await svc.DispatchAsync(doNo); return r is null ? Results.NotFound(new { deliveryOrderNo = doNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/delivery-orders/{doNo}/complete", async (string doNo, CompleteDeliveryOrderDto dto, IDeliveryOrderService svc) =>
{
    try { var r = await svc.CompleteAsync(doNo, dto); return r is null ? Results.NotFound(new { deliveryOrderNo = doNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/delivery-orders/{doNo}/cancel", async (string doNo, CancelDeliveryOrderDto? dto, IDeliveryOrderService svc) =>
{
    try { var r = await svc.CancelAsync(doNo, dto?.Reason); return r is null ? Results.NotFound(new { deliveryOrderNo = doNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/delivery-orders/{doNo}/fail", async (string doNo, CancelDeliveryOrderDto dto, IDeliveryOrderService svc) =>
{
    try { var r = await svc.MarkFailedAsync(doNo, dto.Reason ?? ""); return r is null ? Results.NotFound(new { deliveryOrderNo = doNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/delivery-orders/{doNo}/reschedule", async (string doNo, RescheduleDoDto? dto, IDeliveryOrderService svc) =>
{
    try { var r = await svc.RescheduleAsync(doNo, dto?.NewExpectedDate, dto?.Note); return r is null ? Results.NotFound(new { deliveryOrderNo = doNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== Đơn đặt hàng xe Đại lý (Dealer Purchase Order) =====
app.MapPost("/api/dealer-orders", async (CreateDealerOrderDto dto, IDealerOrderService svc) =>
{
    try { return Results.Ok(await svc.CreateAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/dealer-orders", async (IDealerOrderService svc, string? status, string? dealer, string? orderType, string? month, int page = 1, int pageSize = 500) =>
    Results.Ok(await svc.ListAsync(status, dealer, orderType, month, page, pageSize))).RequireAuthorization();

app.MapGet("/api/dealer-orders/stats", async (IDealerOrderService svc) =>
    Results.Ok(await svc.StatsAsync())).RequireAuthorization();

app.MapGet("/api/dealer-orders/{orderNo}", async (string orderNo, IDealerOrderService svc) =>
{
    var r = await svc.DetailAsync(orderNo);
    return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/dealer-orders/{orderNo}/approve1", async (string orderNo, ApproveDealerOrderDto? dto, IDealerOrderService svc) =>
{
    try { var r = await svc.Approve1Async(orderNo, dto); return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/dealer-orders/{orderNo}/approve2", async (string orderNo, IDealerOrderService svc) =>
{
    try { var r = await svc.Approve2Async(orderNo); return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/dealer-orders/{orderNo}/reject", async (string orderNo, RejectDealerOrderDto dto, IDealerOrderService svc) =>
{
    try { var r = await svc.RejectAsync(orderNo, dto); return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/dealer-orders/{orderNo}/cancel", async (string orderNo, CancelDealerOrderDto? dto, IDealerOrderService svc) =>
{
    try { var r = await svc.CancelAsync(orderNo, dto); return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/dealer-orders/{orderNo}/credit-override", async (string orderNo, RejectDealerOrderDto dto, ClaimsPrincipal u, IDealerOrderService svc) =>
{
    try { var actor = u.FindFirst("email")?.Value ?? u.Identity?.Name; var r = await svc.CreditOverrideAsync(orderNo, dto.Reason, actor); return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/dealer-orders/{orderNo}/allocate-vins", async (string orderNo, AllocateVinsDto dto, IDealerOrderService svc) =>
{
    try { var r = await svc.AllocateVinsAsync(orderNo, dto.Vins ?? []); return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/dealer-orders/{orderNo}/dispatch", async (string orderNo, IDealerOrderService svc) =>
{
    try { var r = await svc.DispatchAsync(orderNo); return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/v1/dealer-orders/{orderNo}/complete", async (string orderNo, IDealerOrderService svc) =>
{
    try { var r = await svc.CompleteAsync(orderNo); return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== Master Data CRUD + Export =====
app.MapGet("/api/v1/masters/customers", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListCustomersAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/customers", async (UpsertCustomerDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateCustomerAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/customers/{id:long}", async (long id, UpsertCustomerDto dto, IMasterService svc) => { var r = await svc.UpdateCustomerAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/customers/{id:long}", async (long id, IMasterService svc) => await svc.DeleteCustomerAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/models", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListModelsAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/models", async (UpsertModelDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateModelAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/models/{id:long}", async (long id, UpsertModelDto dto, IMasterService svc) => { var r = await svc.UpdateModelAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/models/{id:long}", async (long id, IMasterService svc) => await svc.DeleteModelAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/dealers", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListDealersAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/dealers", async (UpsertDealerDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateDealerAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/dealers/{id:long}", async (long id, UpsertDealerDto dto, IMasterService svc) => { var r = await svc.UpdateDealerAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/dealers/{id:long}", async (long id, IMasterService svc) => await svc.DeleteDealerAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/sales-reps", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListSalesRepsAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/sales-reps", async (UpsertSalesRepDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateSalesRepAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/sales-reps/{id:long}", async (long id, UpsertSalesRepDto dto, IMasterService svc) => { var r = await svc.UpdateSalesRepAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/sales-reps/{id:long}", async (long id, IMasterService svc) => await svc.DeleteSalesRepAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/price-rules", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListPriceRulesAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/price-rules", async (UpsertPriceRuleDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreatePriceRuleAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/price-rules/{id:long}", async (long id, UpsertPriceRuleDto dto, IMasterService svc) => { var r = await svc.UpdatePriceRuleAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/price-rules/{id:long}", async (long id, IMasterService svc) => await svc.DeletePriceRuleAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/vins", async (IMasterService svc, string? q, string? status, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListVinUnitsAsync(q, status, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/vins", async (UpsertVinUnitDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateVinUnitAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/vins/{id:long}", async (long id, UpsertVinUnitDto dto, IMasterService svc) => { var r = await svc.UpdateVinUnitAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/vins/{id:long}", async (long id, IMasterService svc) => await svc.DeleteVinUnitAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/colors", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListColorsAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/colors", async (UpsertVehicleColorDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateColorAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/colors/{id:long}", async (long id, UpsertVehicleColorDto dto, IMasterService svc) => { var r = await svc.UpdateColorAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/colors/{id:long}", async (long id, IMasterService svc) => await svc.DeleteColorAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/promotions", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListPromotionsAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/promotions", async (UpsertPromotionDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreatePromotionAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/promotions/{id:long}", async (long id, UpsertPromotionDto dto, IMasterService svc) => { var r = await svc.UpdatePromotionAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/promotions/{id:long}", async (long id, IMasterService svc) => await svc.DeletePromotionAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/warehouses", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListWarehousesAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/warehouses", async (UpsertWarehouseDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateWarehouseAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/warehouses/{id:long}", async (long id, UpsertWarehouseDto dto, IMasterService svc) => { var r = await svc.UpdateWarehouseAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/warehouses/{id:long}", async (long id, IMasterService svc) => await svc.DeleteWarehouseAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/transporters", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListTransportersAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/transporters", async (UpsertTransporterDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateTransporterAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/transporters/{id:long}", async (long id, UpsertTransporterDto dto, IMasterService svc) => { var r = await svc.UpdateTransporterAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/transporters/{id:long}", async (long id, IMasterService svc) => await svc.DeleteTransporterAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/banks", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListBanksAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/banks", async (UpsertBankPartnerDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateBankAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/banks/{id:long}", async (long id, UpsertBankPartnerDto dto, IMasterService svc) => { var r = await svc.UpdateBankAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/banks/{id:long}", async (long id, IMasterService svc) => await svc.DeleteBankAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/payment-methods", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListPaymentMethodsAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/payment-methods", async (UpsertPaymentMethodDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreatePaymentMethodAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/payment-methods/{id:long}", async (long id, UpsertPaymentMethodDto dto, IMasterService svc) => { var r = await svc.UpdatePaymentMethodAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/payment-methods/{id:long}", async (long id, IMasterService svc) => await svc.DeletePaymentMethodAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/invoice-series", async (IMasterService svc, string? q, int page = 1, int pageSize = 25) => Results.Ok(await svc.ListInvoiceSeriesAsync(q, page, pageSize))).RequireAuthorization();
app.MapPost("/api/v1/masters/invoice-series", async (UpsertInvoiceSeriesDto dto, IMasterService svc) => { try { return Results.Ok(await svc.CreateInvoiceSeriesAsync(dto)); } catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); } }).RequireAuthorization();
app.MapPut("/api/v1/masters/invoice-series/{id:long}", async (long id, UpsertInvoiceSeriesDto dto, IMasterService svc) => { var r = await svc.UpdateInvoiceSeriesAsync(id, dto); return r is null ? Results.NotFound() : Results.Ok(r); }).RequireAuthorization();
app.MapDelete("/api/v1/masters/invoice-series/{id:long}", async (long id, IMasterService svc) => await svc.DeleteInvoiceSeriesAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/masters/{resource}/export.xlsx", async (string resource, string? q, IExportService exportSvc, CancellationToken ct) =>
{
    var res = await exportSvc.ExportMasterWorkbookAsync(resource, q, ct);
    return res is null ? Results.NotFound(new { resource }) : Results.File(res.Value.Bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", res.Value.FileName);
}).RequireAuthorization();

app.MapGet("/api/v1/masters/{resource}/export.pdf", async (string resource, string? q, IExportService exportSvc, CancellationToken ct) =>
{
    var res = await exportSvc.ExportMasterPdfAsync(resource, q, ct);
    return res is null ? Results.NotFound(new { resource }) : Results.File(res.Value.Bytes, "application/pdf", res.Value.FileName);
}).RequireAuthorization();

// ===== BI Reports =====
app.MapGet("/api/v1/reports/sales-bi", async (IBiReportService biSvc, string? dealer, DateTime? from, DateTime? to, CancellationToken ct) =>
    Results.Ok(await biSvc.GetSalesBiReportAsync(dealer, from, to, ct))).RequireAuthorization();

app.MapGet("/api/v1/export/sales-bi.xlsx", async (string? dealer, IExportService exportSvc, CancellationToken ct) =>
{
    var bytes = await exportSvc.ExportSalesBiWorkbookAsync(dealer, ct);
    return Results.File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "minisales-bi-report.xlsx");
}).RequireAuthorization();

app.MapGet("/api/v1/export/sales-bi.pdf", async (string? dealer, IExportService exportSvc, CancellationToken ct) =>
{
    var bytes = await exportSvc.ExportSalesBiPdfAsync(dealer, ct);
    return Results.File(bytes, "application/pdf", "minisales-bi-report.pdf");
}).RequireAuthorization();

// ===== Import & Tenant =====
app.MapPost("/api/import/orders", async (List<ImportOrderRowDto> rows, AppDbContext db, ITenantContext tenant) =>
{
    if (rows is null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu import." });
    int added = 0, skipped = 0;
    foreach (var r in rows)
    {
        if (string.IsNullOrWhiteSpace(r.DealNo) || string.IsNullOrWhiteSpace(r.CustomerName) || string.IsNullOrWhiteSpace(r.Model)) { skipped++; continue; }
        if (await db.Orders.AnyAsync(o => o.OrgId == tenant.OrgId && o.Code == r.DealNo)) { skipped++; continue; }
        db.Orders.Add(new SalesOrder
        {
            OrgId = tenant.OrgId, Code = r.DealNo.Trim(), CustomerName = r.CustomerName.Trim(), Phone = r.Phone ?? "",
            Vin = r.Vin, Model = r.Model.Trim(), DealerCode = r.DealerCode ?? "", ListPrice = r.ListPrice,
            Discount = 0, NetPrice = r.ListPrice, Paid = 0, Status = SalesStatus.Draft
        });
        added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = rows.Count });
}).RequireAuthorization();

app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org { Name = dto.Name.Trim(), ApiKey = "sls_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
}).RequireAuthorization();

// ===== Export Excel (.xlsx) & In PDF (.pdf) =====
app.MapGet("/api/v1/export/sales.xlsx", async (IExportService exportSvc, CancellationToken ct) =>
{
    var bytes = await exportSvc.ExportSalesWorkbookAsync(ct);
    return Results.File(
        bytes,
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "minisales-bao-cao-ban-hang.xlsx");
}).RequireAuthorization();

app.MapGet("/api/v1/export/sales.pdf", async (IExportService exportSvc, CancellationToken ct) =>
{
    var bytes = await exportSvc.ExportSalesSummaryPdfAsync(ct);
    return Results.File(
        bytes,
        "application/pdf",
        "minisales-bao-cao-ban-hang.pdf");
}).RequireAuthorization();

app.MapGet("/api/v1/export/orders/{id}/contract.pdf", async (string id, IExportService exportSvc, CancellationToken ct) =>
{
    var res = await exportSvc.ExportOrderContractPdfAsync(id, ct);
    return res is null
        ? Results.NotFound(new { id, error = "Không tìm thấy hợp đồng." })
        : Results.File(res.Value.Bytes, "application/pdf", res.Value.FileName);
}).RequireAuthorization();

app.MapGet("/api/v1/export/orders/{id}/delivery.pdf", async (string id, IExportService exportSvc, CancellationToken ct) =>
{
    var res = await exportSvc.ExportOrderDeliveryPdfAsync(id, ct);
    return res is null
        ? Results.NotFound(new { id, error = "Không tìm thấy hợp đồng / lệnh giao." })
        : Results.File(res.Value.Bytes, "application/pdf", res.Value.FileName);
}).RequireAuthorization();

app.UseVinaCorePlatform();

app.MapFallbackToFile("index.html");

app.Run();

public partial class Program { }

record LoginDto(string? Email, string? Password);
record RegisterOrgDto(string Name);
record ConvertLeadDto(decimal ListPrice, decimal Discount);
record NoteActionDto(string? Note);
record RescheduleDoDto(DateTime? NewExpectedDate, string? Note);
record AllocateVinsDto(List<string>? Vins);
record ImportOrderRowDto(string? DealNo, string? DealerCode, string? SalesType, string? CustomerName, string? Phone, string? Vin, string? Model, decimal ListPrice, string? DeliveryStatus);
