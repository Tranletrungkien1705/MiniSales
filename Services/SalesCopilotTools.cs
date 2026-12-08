using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;
using VinaCore.Core.Copilot;

namespace MiniSales.Services;

internal static class SalesCopilotScopeHelper
{
    public static (IServiceScope Scope, Guid OrgId) CreateTenantScope(
        IServiceScopeFactory scopeFactory,
        IHttpContextAccessor? httpAccessor,
        CopilotActorContext actor)
    {
        var scope = scopeFactory.CreateScope();
        var httpTenant = httpAccessor?.HttpContext?.RequestServices.GetService<ITenantContext>();
        var scopedTenant = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        if (httpTenant is not null && httpTenant.OrgId != Guid.Empty)
        {
            scopedTenant.OrgId = httpTenant.OrgId;
        }
        else if (Guid.TryParse(actor.TenantId, out var tid) && tid != Guid.Empty)
        {
            scopedTenant.OrgId = tid;
        }
        return (scope, scopedTenant.OrgId);
    }

    public static string? GetArg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null)
            {
                var s = val.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return null;
    }

    public static decimal? GetDecimalArg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null && decimal.TryParse(val.ToString(), out var d))
                return d;
        }
        return null;
    }

    public static int? GetIntArg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null && int.TryParse(val.ToString(), out var n))
                return n;
        }
        return null;
    }

    public static string? DetectModelKeyword(string? rawText, IEnumerable<MasterModel> models)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return null;
        var norm = VinaVietnameseIntentRouter.Normalize(rawText);
        foreach (var m in models)
        {
            if (norm.Contains(VinaVietnameseIntentRouter.Normalize(m.ModelName)) ||
                norm.Contains(VinaVietnameseIntentRouter.Normalize(m.ModelCode)))
                return m.ModelName;
        }
        foreach (var kw in new[] { "Tucson", "Accent", "Santa Fe", "Creta", "IONIQ 5", "IONIQ", "Stargazer", "Custin", "Palisade", "Elantra", "Venue" })
        {
            if (norm.Contains(VinaVietnameseIntentRouter.Normalize(kw)))
                return kw;
        }
        return null;
    }
}

public sealed class CheckVehicleStockTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "check_vehicle_stock";
    public string DisplayName => "Kiểm tra tồn kho xe (VIN)";
    public string Description => "Tra cứu số lượng xe sẵn kho theo dòng xe, màu sắc, kho bãi và trạng thái PDI.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["TVBH", "Trưởng phòng KD", "Sales", "Manager", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "ton kho", "ton xe", "xe san", "kiem tra ton", "kiem tra kho", "check stock",
        "kho vin", "so khung", "con xe", "xe nao", "tucson", "accent", "santa fe", "creta", "ioniq"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("model", "string", "Tên hoặc mã dòng xe cần tra cứu", false),
        new("color", "string", "Màu ngoại thất", false),
        new("warehouse", "string", "Tên kho bãi", false),
        new("query", "string", "Câu hỏi gốc của người dùng", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, orgId) = SalesCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var queryText = SalesCopilotScopeHelper.GetArg(arguments, "query") ?? string.Empty;
            var models = await db.MasterModels.AsNoTracking().Where(m => m.OrgId == orgId && m.IsActive).ToListAsync(ct);

            var modelFilter = SalesCopilotScopeHelper.GetArg(arguments, "model")
                ?? SalesCopilotScopeHelper.DetectModelKeyword(queryText, models);
            var colorFilter = SalesCopilotScopeHelper.GetArg(arguments, "color");
            var warehouseFilter = SalesCopilotScopeHelper.GetArg(arguments, "warehouse");

            var vins = await db.MasterVinUnits.AsNoTracking()
                .Where(v => v.OrgId == orgId && v.IsActive)
                .OrderBy(v => v.UnitStatus == "Available" ? 0 : 1)
                .ThenBy(v => v.ModelName)
                .ToListAsync(ct);

            if (!string.IsNullOrWhiteSpace(modelFilter))
            {
                var mf = VinaVietnameseIntentRouter.Normalize(modelFilter);
                vins = vins.Where(v =>
                    VinaVietnameseIntentRouter.Normalize(v.ModelName).Contains(mf) ||
                    VinaVietnameseIntentRouter.Normalize(v.ModelCode).Contains(mf)).ToList();
            }
            if (!string.IsNullOrWhiteSpace(colorFilter))
            {
                var cf = VinaVietnameseIntentRouter.Normalize(colorFilter);
                vins = vins.Where(v => VinaVietnameseIntentRouter.Normalize(v.ColorName).Contains(cf)).ToList();
            }
            if (!string.IsNullOrWhiteSpace(warehouseFilter))
            {
                var wf = VinaVietnameseIntentRouter.Normalize(warehouseFilter);
                vins = vins.Where(v => VinaVietnameseIntentRouter.Normalize(v.WarehouseName).Contains(wf)).ToList();
            }

            var availCount = vins.Count(v => v.UnitStatus == "Available");
            var reservedCount = vins.Count(v => v.UnitStatus == "Reserved");
            var rows = vins.Take(12).Select(v => (IReadOnlyList<string>)
            [
                v.Vin,
                v.ModelName,
                v.ColorName,
                v.WarehouseName,
                v.UnitStatus,
                v.PdiStatus
            ]).ToList();

            var label = string.IsNullOrWhiteSpace(modelFilter) ? "toàn bộ các dòng xe" : $"dòng {modelFilter}";
            var summary = vins.Count == 0
                ? $"Không tìm thấy số khung VIN nào khớp với {label} trong kho hiện tại."
                : $"Kho hiện có {availCount} xe sẵn bán (Available) và {reservedCount} xe đang giữ cọc (Reserved) trên tổng {vins.Count} VIN cho {label}.";

            return new CopilotToolResult(
                Summary: summary,
                Table: new CopilotTableData("Tồn kho xe theo VIN", ["VIN", "Dòng xe", "Màu", "Kho bãi", "Trạng thái", "PDI"], rows),
                ExportLinks:
                [
                    new CopilotExportLink("Xuất Excel Tồn VIN", "xlsx", "/api/v1/masters/vins/export.xlsx"),
                    new CopilotExportLink("In PDF Tồn VIN", "pdf", "/api/v1/masters/vins/export.pdf")
                ]);
        }
    }
}

public sealed class CalculateQuoteAndDiscountTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "calculate_quote_and_discount";
    public string DisplayName => "Tính báo giá & Kiểm tra ngưỡng CK >10%";
    public string Description => "Tính giá niêm yết, mức chiết khấu, giá thực bán và kiểm tra điều kiện phải trình Trưởng phòng KD duyệt (>10%).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["TVBH", "Trưởng phòng KD", "Sales", "Manager", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "tinh bao gia", "bao gia", "chiet khau", "nguong duyet", "ck >", "vuot 10%",
        "calculate quote", "discount", "khuyen mai", "tinh gia"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("model", "string", "Tên hoặc mã dòng xe", false),
        new("discountPercent", "number", "Tỷ lệ chiết khấu đề xuất (%)", false),
        new("discountAmount", "number", "Số tiền chiết khấu đề xuất (VNĐ)", false),
        new("query", "string", "Câu hỏi gốc", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, orgId) = SalesCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var queryText = SalesCopilotScopeHelper.GetArg(arguments, "query") ?? string.Empty;
            var models = await db.MasterModels.AsNoTracking().Where(m => m.OrgId == orgId && m.IsActive).ToListAsync(ct);
            var modelKey = SalesCopilotScopeHelper.GetArg(arguments, "model")
                ?? SalesCopilotScopeHelper.DetectModelKeyword(queryText, models);

            var matchedModel = models.FirstOrDefault(m =>
                !string.IsNullOrWhiteSpace(modelKey) &&
                (VinaVietnameseIntentRouter.Normalize(m.ModelName).Contains(VinaVietnameseIntentRouter.Normalize(modelKey)) ||
                 VinaVietnameseIntentRouter.Normalize(m.ModelCode).Contains(VinaVietnameseIntentRouter.Normalize(modelKey))))
                ?? models.FirstOrDefault();

            var listPrice = matchedModel?.BaseListPrice ?? 850_000_000m;
            var modelName = matchedModel?.ModelName ?? (modelKey ?? "Hyundai Tucson 2.0");

            var discPct = SalesCopilotScopeHelper.GetDecimalArg(arguments, "discountPercent");
            var discAmt = SalesCopilotScopeHelper.GetDecimalArg(arguments, "discountAmount");

            if (!discPct.HasValue && !discAmt.HasValue)
            {
                var pctMatch = Regex.Match(queryText, @"(\d{1,2}(?:[.,]\d{1,2})?)\s*%");
                if (pctMatch.Success && decimal.TryParse(pctMatch.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var p))
                {
                    discPct = p;
                }
                else
                {
                    var trMatch = Regex.Match(queryText, @"(\d{1,4})\s*(?:tr|trieu|triệu)", RegexOptions.IgnoreCase);
                    if (trMatch.Success && decimal.TryParse(trMatch.Groups[1].Value, out var tr))
                        discAmt = tr * 1_000_000m;
                }
            }

            if (discPct.HasValue && !discAmt.HasValue)
                discAmt = Math.Round(listPrice * (discPct.Value / 100m), 0);
            else if (discAmt.HasValue && !discPct.HasValue && listPrice > 0)
                discPct = Math.Round(discAmt.Value / listPrice * 100m, 2);

            var effectiveDiscAmt = Math.Max(0m, discAmt ?? 0m);
            var effectiveDiscPct = discPct ?? (listPrice > 0 ? Math.Round(effectiveDiscAmt / listPrice * 100m, 2) : 0m);
            var netPrice = Math.Max(0m, listPrice - effectiveDiscAmt);

            var rule = matchedModel is not null
                ? await db.MasterPriceRules.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.OrgId == orgId && r.IsActive && r.ModelCode == matchedModel.ModelCode, ct)
                : null;
            var repMaxPct = rule?.MaxRepDiscountPercent ?? 5m;
            var mgrMaxPct = rule?.MaxManagerDiscountPercent ?? 10m;
            var requiresApproval = effectiveDiscPct > 10m;

            var statusText = requiresApproval
                ? $"CẦN TRÌNH TRƯỞNG PHÒNG KD DUYỆT (CK {effectiveDiscPct:0.##}% > ngưỡng 10%)"
                : (effectiveDiscPct > repMaxPct
                    ? $"Trong ngưỡng quản lý ({repMaxPct:0.##}% < CK {effectiveDiscPct:0.##}% <= 10%)"
                    : $"Hợp lệ trong hạn mức TVBH (<= {repMaxPct:0.##}%)");

            var rows = new List<IReadOnlyList<string>>
            {
                new[] { "Dòng xe", modelName },
                new[] { "Giá niêm yết (VAT)", $"{listPrice:N0} đ" },
                new[] { "Chiết khấu đề xuất", $"{effectiveDiscAmt:N0} đ ({effectiveDiscPct:0.##}%)" },
                new[] { "Giá thực bán dự kiến", $"{netPrice:N0} đ" },
                new[] { "Hạn mức TVBH / QL", $"TVBH <= {repMaxPct:0.##}% · Duyệt QL > 10% (Rule <= {mgrMaxPct:0.##}%)" },
                new[] { "Kết luận kiểm soát", statusText }
            };

            return new CopilotToolResult(
                Summary: $"Báo giá {modelName}: Giá niêm yết {listPrice:N0} đ, CK {effectiveDiscAmt:N0} đ ({effectiveDiscPct:0.##}%), còn {netPrice:N0} đ. {statusText}.",
                Table: new CopilotTableData("Chi tiết tính báo giá & ngưỡng chiết khấu", ["Chỉ tiêu", "Giá trị"], rows),
                ExportLinks:
                [
                    new CopilotExportLink("Xuất Excel Quy tắc giá", "xlsx", "/api/v1/masters/price-rules/export.xlsx"),
                    new CopilotExportLink("Xuất Excel Báo cáo Bán hàng", "xlsx", "/api/v1/export/sales.xlsx")
                ]);
        }
    }
}

public sealed class CreateSalesLeadDraftTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "create_sales_lead_draft";
    public string DisplayName => "Tạo khách hàng tiềm năng (Lead)";
    public string Description => "Tạo hồ sơ khách hàng tiềm năng mới (SalesLead) lưu vào CSDL sau khi xác nhận.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["TVBH", "Trưởng phòng KD", "Sales", "Manager", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "tao lead", "khach hang tiem nang", "them khach", "lead moi",
        "create lead", "sales lead", "tiep nhan khach"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Tên khách hàng", true),
        new("phone", "string", "Số điện thoại khách hàng", true),
        new("model", "string", "Dòng xe quan tâm", false),
        new("source", "string", "Nguồn khách hàng (Showroom/Website/Hotline)", false),
        new("query", "string", "Nội dung yêu cầu gốc", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, orgId) = SalesCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var salesSvc = scope.ServiceProvider.GetRequiredService<ISalesService>();

            var queryText = SalesCopilotScopeHelper.GetArg(arguments, "query") ?? string.Empty;
            var models = await db.MasterModels.AsNoTracking().Where(m => m.OrgId == orgId && m.IsActive).ToListAsync(ct);

            var customerName = SalesCopilotScopeHelper.GetArg(arguments, "customerName", "customer") ?? "Khách hàng mới";
            var phone = SalesCopilotScopeHelper.GetArg(arguments, "phone") ?? "0900000001";
            var model = SalesCopilotScopeHelper.GetArg(arguments, "model")
                ?? SalesCopilotScopeHelper.DetectModelKeyword(queryText, models)
                ?? models.FirstOrDefault()?.ModelName
                ?? "Accent 1.5 AT";
            var source = SalesCopilotScopeHelper.GetArg(arguments, "source") ?? "Showroom";

            var created = await salesSvc.CreateLeadAsync(new CreateLeadDto(
                CustomerName: customerName,
                Phone: phone,
                Email: null,
                InterestedModel: model,
                DealerCode: "VN001",
                Source: source,
                SalesConsultant: actor.FullName ?? actor.Email ?? actor.UserId,
                Note: string.IsNullOrWhiteSpace(queryText) ? "Tạo qua SalesCopilot" : $"Tạo qua SalesCopilot: {queryText}"));

            var json = System.Text.Json.JsonSerializer.SerializeToElement(created);
            var code = json.GetProperty("Code").GetString() ?? "LD-NEW";

            return new CopilotToolResult(
                Summary: $"Đã tạo khách hàng tiềm năng {code} cho {customerName} ({phone}) — quan tâm xe {model}.",
                Table: new CopilotTableData("Hồ sơ Lead vừa tạo", ["Mã Lead", "Khách hàng", "SĐT", "Dòng xe", "Nguồn"], [[code, customerName, phone, model, source]]),
                ExportLinks: [new CopilotExportLink("Xuất Excel Bán hàng", "xlsx", "/api/v1/export/sales.xlsx")],
                EntityCode: code);
        }
    }
}

public sealed class CreateSalesOrderDraftTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "create_sales_order_draft";
    public string DisplayName => "Lập đơn bán hàng (SalesOrder)";
    public string Description => "Tạo đơn bán hàng / hợp đồng xe mới trong MiniSales (luôn yêu cầu Confirm Card trước khi ghi DB).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["TVBH", "Trưởng phòng KD", "Sales", "Manager", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "tao don", "lap don", "don ban hang", "don hang", "len don",
        "create order", "sales order", "tao hop dong"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Tên khách hàng", true),
        new("phone", "string", "Số điện thoại", true),
        new("model", "string", "Dòng xe", false),
        new("discountAmount", "number", "Chiết khấu VNĐ", false),
        new("query", "string", "Nội dung gốc", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, orgId) = SalesCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var salesSvc = scope.ServiceProvider.GetRequiredService<ISalesService>();

            var queryText = SalesCopilotScopeHelper.GetArg(arguments, "query") ?? string.Empty;
            var models = await db.MasterModels.AsNoTracking().Where(m => m.OrgId == orgId && m.IsActive).ToListAsync(ct);

            var customerName = SalesCopilotScopeHelper.GetArg(arguments, "customerName", "customer") ?? "Khách hàng mới";
            var phone = SalesCopilotScopeHelper.GetArg(arguments, "phone") ?? "0901234567";
            var detectedModel = SalesCopilotScopeHelper.GetArg(arguments, "model")
                ?? SalesCopilotScopeHelper.DetectModelKeyword(queryText, models);

            var matchedModel = models.FirstOrDefault(m =>
                !string.IsNullOrWhiteSpace(detectedModel) &&
                (VinaVietnameseIntentRouter.Normalize(m.ModelName).Contains(VinaVietnameseIntentRouter.Normalize(detectedModel)) ||
                 VinaVietnameseIntentRouter.Normalize(m.ModelCode).Contains(VinaVietnameseIntentRouter.Normalize(detectedModel))))
                ?? models.FirstOrDefault();

            var modelName = matchedModel?.ModelName ?? (detectedModel ?? "Hyundai Tucson 2.0");
            var listPrice = matchedModel?.BaseListPrice > 0 ? matchedModel.BaseListPrice : 850_000_000m;
            var discount = SalesCopilotScopeHelper.GetDecimalArg(arguments, "discountAmount") ?? 0m;

            var availVin = await db.MasterVinUnits.AsNoTracking()
                .Where(v => v.OrgId == orgId && v.UnitStatus == "Available" && v.IsActive)
                .OrderBy(v => v.ModelName.Contains(modelName) ? 0 : 1)
                .Select(v => v.Vin)
                .FirstOrDefaultAsync(ct);

            var created = await salesSvc.CreateAsync(new CreateOrderDto(
                CustomerName: customerName,
                Phone: phone,
                Vin: availVin,
                Model: modelName,
                DealerCode: "VN001",
                ListPrice: listPrice,
                Discount: Math.Min(discount, listPrice * 0.10m),
                Channel: "Showroom",
                SalesConsultant: actor.FullName ?? actor.Email ?? actor.UserId));

            var json = System.Text.Json.JsonSerializer.SerializeToElement(created);
            var code = json.GetProperty("Code").GetString() ?? "SO-NEW";
            var net = json.GetProperty("NetPrice").GetDecimal();

            return new CopilotToolResult(
                Summary: $"Đã lập đơn bán hàng {code} cho {customerName} ({phone}) · Xe {modelName} · Giá thực thu {net:N0} đ" +
                         (string.IsNullOrWhiteSpace(availVin) ? "." : $" · Gán VIN {availVin}."),
                Table: new CopilotTableData("Đơn bán hàng vừa lập", ["Mã đơn", "Khách hàng", "Dòng xe", "VIN", "Giá trị"], [[code, customerName, modelName, availVin ?? "Chờ gán", $"{net:N0} đ"]]),
                ExportLinks:
                [
                    new CopilotExportLink("In PDF Hợp đồng", "pdf", $"/api/v1/export/orders/{Uri.EscapeDataString(code)}/contract.pdf"),
                    new CopilotExportLink("Xuất Excel Bán hàng", "xlsx", "/api/v1/export/sales.xlsx")
                ],
                EntityCode: code);
        }
    }
}

public sealed class GetSalesKpiSummaryTool(IServiceScopeFactory scopeFactory, IHttpContextAccessor? httpAccessor = null) : IVinaCopilotTool
{
    public string Name => "get_sales_kpi_summary";
    public string DisplayName => "Báo cáo KPI Doanh số & Biên lợi nhuận";
    public string Description => "Tổng hợp doanh thu thuần, lợi nhuận gộp, công nợ phải thu và báo giá chờ duyệt theo BI.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Trưởng phòng KD", "Manager", "Admin"];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "kpi", "doanh so", "doanh thu", "loi nhuan", "bien loi nhuan",
        "bao cao bi", "cong no", "sales kpi", "tong hop doanh so"
    ];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("dealer", "string", "Mã đại lý cần lọc", false),
        new("query", "string", "Yêu cầu gốc", false)
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var (scope, _) = SalesCopilotScopeHelper.CreateTenantScope(scopeFactory, httpAccessor, actor);
        using (scope)
        {
            var biSvc = scope.ServiceProvider.GetRequiredService<IBiReportService>();
            var dealer = SalesCopilotScopeHelper.GetArg(arguments, "dealer");
            var report = await biSvc.GetSalesBiReportAsync(dealer, null, null, ct);
            var s = report.Summary;

            var rows = new List<IReadOnlyList<string>>
            {
                new[] { "Doanh thu đã giao (Net)", $"{s.NetRevenue:N0} đ" },
                new[] { "Doanh thu ký hợp đồng (Booked)", $"{s.BookedRevenue:N0} đ" },
                new[] { "Lợi nhuận gộp ước tính", $"{s.GrossProfit:N0} đ ({s.GrossMarginPercent:0.##}%)" },
                new[] { "Tổng đơn hiệu lực / Đã giao", $"{s.TotalOrders} / {s.DeliveredCount} đơn" },
                new[] { "Tiền cọc đã thu", $"{s.TotalDepositsCollected:N0} đ" },
                new[] { "Công nợ phải thu (AR)", $"{s.TotalOutstandingAr:N0} đ" },
                new[] { "Báo giá CK >10% chờ duyệt", $"{s.PendingApprovalDiscounts} báo giá" }
            };

            return new CopilotToolResult(
                Summary: $"KPI MiniSales: Doanh thu giao xe {s.NetRevenue:N0} đ, Booked {s.BookedRevenue:N0} đ, Biên lợi nhuận {s.GrossMarginPercent:0.##}%, Công nợ {s.TotalOutstandingAr:N0} đ, {s.PendingApprovalDiscounts} báo giá chờ duyệt.",
                Table: new CopilotTableData("Bảng tổng hợp KPI Bán hàng", ["Chỉ tiêu", "Giá trị"], rows),
                ExportLinks:
                [
                    new CopilotExportLink("Xuất Excel BI", "xlsx", "/api/v1/export/sales-bi.xlsx"),
                    new CopilotExportLink("In PDF BI", "pdf", "/api/v1/export/sales-bi.pdf")
                ]);
        }
    }
}
