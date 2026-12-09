using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;

namespace MiniSales.Services;

public sealed record ExportTableRequest(string? Title, List<string>? Columns, List<List<JsonElement>>? Rows);

public interface IExportService
{
    Task<byte[]> ExportSalesWorkbookAsync(CancellationToken ct = default);
    Task<byte[]> ExportSalesSummaryPdfAsync(CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)?> ExportOrderContractPdfAsync(string idOrCode, CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)?> ExportOrderDeliveryPdfAsync(string idOrCode, CancellationToken ct = default);
    Task<byte[]> ExportSalesBiWorkbookAsync(string? dealer = null, CancellationToken ct = default);
    Task<byte[]> ExportSalesBiPdfAsync(string? dealer = null, CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)?> ExportMasterWorkbookAsync(string resource, string? q = null, CancellationToken ct = default);
    Task<(byte[] Bytes, string FileName)?> ExportMasterPdfAsync(string resource, string? q = null, CancellationToken ct = default);
    byte[] ExportTableExcel(ExportTableRequest req);
    byte[] ExportTablePdf(ExportTableRequest req);
}

public sealed class ExportService(AppDbContext db, ITenantContext tenant, IBiReportService biReport) : IExportService
{
    private static readonly XLColor HeaderBg = XLColor.FromHtml("#0F766E");
    private static readonly XLColor ZebraBg = XLColor.FromHtml("#F0FDFA");

    private Guid Org => tenant.OrgId;

    public async Task<byte[]> ExportSalesWorkbookAsync(CancellationToken ct = default)
    {
        var orders = await db.Orders.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .OrderByDescending(x => x.Id)
            .ToListAsync(ct);

        var orderLookup = orders.ToDictionary(x => x.Id);

        var payments = await db.Payments.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .OrderByDescending(x => x.Id)
            .ToListAsync(ct);

        var deliveryOrders = await db.DeliveryOrders.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .OrderByDescending(x => x.Id)
            .ToListAsync(ct);

        var dealerOrders = await db.DealerOrders.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .Include(x => x.Items)
            .OrderByDescending(x => x.Id)
            .ToListAsync(ct);

        var leads = await db.Leads.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .OrderByDescending(x => x.Id)
            .ToListAsync(ct);

        var quotations = await db.Quotations.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .OrderByDescending(x => x.Id)
            .ToListAsync(ct);

        var invoices = await db.Invoices.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .OrderByDescending(x => x.Id)
            .ToListAsync(ct);

        using var wb = new XLWorkbook();

        // 1. Hợp đồng bán lẻ / Contracts
        BuildOrdersSheet(wb, orders);

        // 2. Phiếu thu & Đặt cọc / Deposits & Payments
        BuildPaymentsSheet(wb, payments, orderLookup);

        // 3. Lệnh giao xe / Delivery Orders
        BuildDeliveryOrdersSheet(wb, deliveryOrders);

        // 4. Đơn đại lý & Chính sách / Phê duyệt (Policies & Approvals)
        BuildDealerOrdersSheet(wb, dealerOrders);

        // 5. Chi tiết dòng xe Đơn Đại lý
        BuildDealerOrderItemsSheet(wb, dealerOrders);

        // 6. Báo giá bán xe
        BuildQuotationsSheet(wb, quotations);

        // 7. Hóa đơn GTGT
        BuildInvoicesSheet(wb, invoices);

        // 8. Khách hàng tiềm năng (Lead)
        BuildLeadsSheet(wb, leads);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void BuildOrdersSheet(XLWorkbook wb, List<SalesOrder> orders)
    {
        var headers = new[]
        {
            "ID", "Mã Hợp đồng", "Khách hàng", "SĐT", "Đại lý", "Dòng xe",
            "Số khung (VIN)", "Giá niêm yết (đ)", "Giảm giá (đ)", "Giá trị ròng (đ)",
            "Đã thu (đ)", "Còn phải thu (đ)", "Trạng thái", "Ngày tạo", "Ngày bàn giao"
        };
        var widths = new double[] { 8, 18, 30, 15, 14, 26, 22, 18, 16, 18, 18, 18, 18, 19, 19 };
        var ws = CreateSheet(wb, "HopDongBan", headers, widths);

        int row = 2;
        foreach (var o in orders)
        {
            ws.Cell(row, 1).Value = o.Id;
            ws.Cell(row, 2).Value = o.Code;
            ws.Cell(row, 3).Value = o.CustomerName;
            ws.Cell(row, 4).Value = o.Phone;
            ws.Cell(row, 5).Value = o.DealerCode;
            ws.Cell(row, 6).Value = o.Model;
            ws.Cell(row, 7).Value = o.Vin ?? "";
            SetMoney(ws.Cell(row, 8), o.ListPrice);
            SetMoney(ws.Cell(row, 9), o.Discount);
            SetMoney(ws.Cell(row, 10), o.NetPrice);
            SetMoney(ws.Cell(row, 11), o.Paid);
            SetMoney(ws.Cell(row, 12), Math.Max(0m, o.NetPrice - o.Paid));
            ws.Cell(row, 13).Value = OrderStatusLabel(o.Status);
            SetDateTime(ws.Cell(row, 14), o.CreatedAt);
            SetDateTime(ws.Cell(row, 15), o.DeliveredAt);
            StyleDataRow(ws, row, headers.Length);
            row++;
        }
    }

    private static void BuildPaymentsSheet(XLWorkbook wb, List<Payment> payments, Dictionary<long, SalesOrder> orderLookup)
    {
        var headers = new[]
        {
            "ID", "Mã Hợp đồng", "Khách hàng", "Loại phiếu thu", "Số tiền (đ)", "Mã chứng từ", "Thời gian thu"
        };
        var widths = new double[] { 8, 18, 30, 18, 20, 22, 20 };
        var ws = CreateSheet(wb, "PhieuThuDatCoc", headers, widths);

        int row = 2;
        foreach (var p in payments)
        {
            orderLookup.TryGetValue(p.OrderId, out var ord);
            ws.Cell(row, 1).Value = p.Id;
            ws.Cell(row, 2).Value = ord?.Code ?? $"#{p.OrderId}";
            ws.Cell(row, 3).Value = ord?.CustomerName ?? "";
            ws.Cell(row, 4).Value = p.Kind == "Deposit" ? "Đặt cọc" : "Thanh toán";
            SetMoney(ws.Cell(row, 5), p.Amount);
            ws.Cell(row, 6).Value = p.RefNo ?? "";
            SetDateTime(ws.Cell(row, 7), p.At);
            StyleDataRow(ws, row, headers.Length);
            row++;
        }
    }

    private static void BuildDeliveryOrdersSheet(XLWorkbook wb, List<DeliveryOrder> dos)
    {
        var headers = new[]
        {
            "ID", "Số lệnh DO", "Mã Hợp đồng", "Đại lý", "Khách hàng", "Dòng xe", "Số khung (VIN)",
            "Người nhận", "SĐT nhận", "Địa chỉ giao", "Đơn vị vận tải", "Biển số",
            "Trạng thái", "Ngày lập", "Ngày duyệt", "Ngày bàn giao", "Ghi chú bàn giao"
        };
        var widths = new double[] { 8, 18, 18, 12, 26, 24, 22, 24, 15, 34, 24, 14, 18, 19, 19, 19, 32 };
        var ws = CreateSheet(wb, "LenhGiaoXe", headers, widths);

        int row = 2;
        foreach (var d in dos)
        {
            ws.Cell(row, 1).Value = d.Id;
            ws.Cell(row, 2).Value = d.DeliveryOrderNo;
            ws.Cell(row, 3).Value = d.OrderCode;
            ws.Cell(row, 4).Value = d.DealerCode;
            ws.Cell(row, 5).Value = d.CustomerName;
            ws.Cell(row, 6).Value = d.Model;
            ws.Cell(row, 7).Value = d.Vin ?? "";
            ws.Cell(row, 8).Value = d.RecipientName;
            ws.Cell(row, 9).Value = d.RecipientPhone;
            ws.Cell(row, 10).Value = d.DeliveryAddress;
            ws.Cell(row, 11).Value = d.TransporterName ?? "";
            ws.Cell(row, 12).Value = d.PlateNo ?? "";
            ws.Cell(row, 13).Value = DeliveryStatusLabel(d.Status);
            SetDateTime(ws.Cell(row, 14), d.CreatedAt);
            SetDateTime(ws.Cell(row, 15), d.ApprovedAt);
            SetDateTime(ws.Cell(row, 16), d.DeliveredAt);
            ws.Cell(row, 17).Value = d.HandoverNote ?? d.Remark ?? "";
            StyleDataRow(ws, row, headers.Length);
            row++;
        }
    }

    private static void BuildDealerOrdersSheet(XLWorkbook wb, List<DealerOrder> dealerOrders)
    {
        var headers = new[]
        {
            "ID", "Số đơn ĐL", "Mã Đại lý", "Tên Đại lý", "Loại đơn", "Tháng đặt",
            "Mã Chính sách", "Trạng thái duyệt", "Tổng SL (xe)", "Tổng giá trị (đ)",
            "Ngày lập", "Duyệt Cấp 1", "Duyệt Cấp 2", "Lý do từ chối / Ghi chú"
        };
        var widths = new double[] { 8, 18, 12, 26, 14, 12, 16, 18, 14, 20, 19, 19, 19, 32 };
        var ws = CreateSheet(wb, "DonDaiLy_PheDuyet", headers, widths);

        int row = 2;
        foreach (var d in dealerOrders)
        {
            ws.Cell(row, 1).Value = d.Id;
            ws.Cell(row, 2).Value = d.OrderNo;
            ws.Cell(row, 3).Value = d.DealerCode;
            ws.Cell(row, 4).Value = d.DealerName;
            ws.Cell(row, 5).Value = d.OrderType == DealerOrderType.Plan ? "Plan (Kế hoạch)" : "Unplan (Bổ sung)";
            ws.Cell(row, 6).Value = d.OrderMonth;
            ws.Cell(row, 7).Value = d.SalesPolicyCode ?? "STANDARD";
            ws.Cell(row, 8).Value = DealerStatusLabel(d.Status);
            ws.Cell(row, 9).Value = d.TotalQuantity;
            ws.Cell(row, 9).Style.NumberFormat.Format = "#,##0";
            SetMoney(ws.Cell(row, 10), d.TotalAmount);
            SetDateTime(ws.Cell(row, 11), d.CreatedAt);
            SetDateTime(ws.Cell(row, 12), d.Approved1At);
            SetDateTime(ws.Cell(row, 13), d.Approved2At);
            ws.Cell(row, 14).Value = d.RejectReason ?? d.Remark ?? "";
            StyleDataRow(ws, row, headers.Length);
            row++;
        }
    }

    private static void BuildDealerOrderItemsSheet(XLWorkbook wb, List<DealerOrder> dealerOrders)
    {
        var headers = new[]
        {
            "Số đơn ĐL", "Mã Đại lý", "Chính sách", "Dòng xe", "Mã phiên bản",
            "Màu xe", "SL đặt", "SL duyệt", "Đơn giá (đ)", "Thành tiền (đ)", "Ghi chú"
        };
        var widths = new double[] { 18, 12, 14, 24, 16, 14, 10, 10, 18, 20, 26 };
        var ws = CreateSheet(wb, "ChiTietDonDaiLy", headers, widths);

        int row = 2;
        foreach (var d in dealerOrders)
        {
            foreach (var it in d.Items)
            {
                ws.Cell(row, 1).Value = d.OrderNo;
                ws.Cell(row, 2).Value = d.DealerCode;
                ws.Cell(row, 3).Value = d.SalesPolicyCode ?? "STANDARD";
                ws.Cell(row, 4).Value = it.Model;
                ws.Cell(row, 5).Value = it.SpecCode ?? "";
                ws.Cell(row, 6).Value = it.ColorCode ?? "";
                ws.Cell(row, 7).Value = it.RequestedQuantity;
                ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0";
                ws.Cell(row, 8).Value = it.ApprovedQuantity;
                ws.Cell(row, 8).Style.NumberFormat.Format = "#,##0";
                SetMoney(ws.Cell(row, 9), it.UnitPrice);
                SetMoney(ws.Cell(row, 10), it.TotalAmount);
                ws.Cell(row, 11).Value = it.Remark ?? "";
                StyleDataRow(ws, row, headers.Length);
                row++;
            }
        }
    }

    private static void BuildQuotationsSheet(XLWorkbook wb, List<Quotation> quotes)
    {
        var headers = new[]
        {
            "ID", "Số Báo giá", "Mã Lead", "Khách hàng", "SĐT", "Dòng xe", "Màu",
            "Niêm yết (đ)", "Giảm giá (đ)", "Khuyến mãi (đ)", "Giá chào bán (đ)", "Trạng thái", "Hiệu lực đến"
        };
        var widths = new double[] { 8, 18, 16, 26, 15, 24, 14, 18, 16, 16, 18, 16, 16 };
        var ws = CreateSheet(wb, "BaoGia", headers, widths);

        int row = 2;
        foreach (var q in quotes)
        {
            ws.Cell(row, 1).Value = q.Id;
            ws.Cell(row, 2).Value = q.QuoteNo;
            ws.Cell(row, 3).Value = q.LeadCode ?? "";
            ws.Cell(row, 4).Value = q.CustomerName;
            ws.Cell(row, 5).Value = q.Phone;
            ws.Cell(row, 6).Value = q.Model;
            ws.Cell(row, 7).Value = q.ColorCode ?? "";
            SetMoney(ws.Cell(row, 8), q.ListPrice);
            SetMoney(ws.Cell(row, 9), q.Discount);
            SetMoney(ws.Cell(row, 10), q.PromoAmount);
            SetMoney(ws.Cell(row, 11), q.TotalPrice);
            ws.Cell(row, 12).Value = q.Status.ToString();
            SetDateTime(ws.Cell(row, 13), q.ValidUntil, dateOnly: true);
            StyleDataRow(ws, row, headers.Length);
            row++;
        }
    }

    private static void BuildInvoicesSheet(XLWorkbook wb, List<SalesInvoice> invoices)
    {
        var headers = new[]
        {
            "ID", "Số Hóa đơn", "Mã Hợp đồng", "Khách hàng", "Mã số thuế", "Địa chỉ",
            "Dòng xe", "Số khung (VIN)", "Tiền hàng (đ)", "VAT 10% (đ)", "Tổng thanh toán (đ)", "Trạng thái", "Ngày xuất"
        };
        var widths = new double[] { 8, 18, 18, 28, 16, 28, 24, 22, 18, 16, 20, 15, 19 };
        var ws = CreateSheet(wb, "HoaDonGTGT", headers, widths);

        int row = 2;
        foreach (var inv in invoices)
        {
            ws.Cell(row, 1).Value = inv.Id;
            ws.Cell(row, 2).Value = inv.InvoiceNo;
            ws.Cell(row, 3).Value = inv.OrderCode;
            ws.Cell(row, 4).Value = inv.CustomerName;
            ws.Cell(row, 5).Value = inv.TaxCode ?? "";
            ws.Cell(row, 6).Value = inv.Address ?? "";
            ws.Cell(row, 7).Value = inv.Model;
            ws.Cell(row, 8).Value = inv.Vin ?? "";
            SetMoney(ws.Cell(row, 9), inv.Subtotal);
            SetMoney(ws.Cell(row, 10), inv.VatAmount);
            SetMoney(ws.Cell(row, 11), inv.TotalAmount);
            ws.Cell(row, 12).Value = inv.Status == InvoiceStatus.Issued ? "Đã phát hành" : "Đã hủy";
            SetDateTime(ws.Cell(row, 13), inv.IssuedAt);
            StyleDataRow(ws, row, headers.Length);
            row++;
        }
    }

    private static void BuildLeadsSheet(XLWorkbook wb, List<SalesLead> leads)
    {
        var headers = new[]
        {
            "ID", "Mã Lead", "Khách hàng", "SĐT", "Email", "Xe quan tâm", "Đại lý", "Nguồn", "TVBH", "Trạng thái", "Ngày tạo", "Ghi chú"
        };
        var widths = new double[] { 8, 18, 26, 15, 24, 24, 12, 14, 20, 16, 19, 30 };
        var ws = CreateSheet(wb, "KhachHangLead", headers, widths);

        int row = 2;
        foreach (var l in leads)
        {
            ws.Cell(row, 1).Value = l.Id;
            ws.Cell(row, 2).Value = l.Code;
            ws.Cell(row, 3).Value = l.CustomerName;
            ws.Cell(row, 4).Value = l.Phone;
            ws.Cell(row, 5).Value = l.Email ?? "";
            ws.Cell(row, 6).Value = l.InterestedModel;
            ws.Cell(row, 7).Value = l.DealerCode;
            ws.Cell(row, 8).Value = l.Source;
            ws.Cell(row, 9).Value = l.SalesConsultant ?? "";
            ws.Cell(row, 10).Value = l.Status.ToString();
            SetDateTime(ws.Cell(row, 11), l.CreatedAt);
            ws.Cell(row, 12).Value = l.Note ?? "";
            StyleDataRow(ws, row, headers.Length);
            row++;
        }
    }

    private static IXLWorksheet CreateSheet(XLWorkbook wb, string name, string[] headers, double[] widths)
    {
        var ws = wb.Worksheets.Add(name);
        ws.SheetView.FreezeRows(1);
        ws.Row(1).Height = 26;

        for (int i = 0; i < headers.Length; i++)
        {
            int col = i + 1;
            ws.Column(col).Width = widths[i];
            var cell = ws.Cell(1, col);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = HeaderBg;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = HeaderBg;
        }
        return ws;
    }

    private static void StyleDataRow(IXLWorksheet ws, int row, int colCount)
    {
        ws.Row(row).Height = 20;
        var rng = ws.Range(row, 1, row, colCount);
        if (row % 2 == 1) rng.Style.Fill.BackgroundColor = ZebraBg;
        rng.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        rng.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        rng.Style.Border.BottomBorderColor = XLColor.FromHtml("#E2E8F0");
    }

    private static void SetMoney(IXLCell cell, decimal value)
    {
        cell.Value = value;
        cell.Style.NumberFormat.Format = "#,##0";
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
    }

    private static void SetDateTime(IXLCell cell, DateTime? value, bool dateOnly = false)
    {
        if (value is null)
        {
            cell.Value = "";
            return;
        }
        cell.Value = value.Value;
        cell.Style.DateFormat.Format = dateOnly ? "dd/MM/yyyy" : "dd/MM/yyyy HH:mm";
    }

    // ===== PDF Exports =====

    private async Task<SalesOrder?> FindOrderAsync(string idOrCode, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idOrCode)) return null;
        var trimmed = idOrCode.Trim();
        if (long.TryParse(trimmed, out var numericId))
        {
            var byId = await db.Orders.AsNoTracking()
                .FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == numericId, ct);
            if (byId is not null) return byId;
        }
        var upper = trimmed.ToUpperInvariant();
        return await db.Orders.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == upper, ct);
    }

    public async Task<(byte[] Bytes, string FileName)?> ExportOrderContractPdfAsync(string idOrCode, CancellationToken ct = default)
    {
        var order = await FindOrderAsync(idOrCode, ct);
        if (order is null) return null;

        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Org, ct);
        var orgName = string.IsNullOrWhiteSpace(org?.Name) ? "Showroom MiniSales" : org.Name;

        var payments = await db.Payments.AsNoTracking()
            .Where(x => x.OrgId == Org && x.OrderId == order.Id)
            .OrderBy(x => x.Id)
            .ToListAsync(ct);

        var invoice = await db.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == Org && x.OrderId == order.Id && x.Status == InvoiceStatus.Issued, ct);

        var depositTotal = payments.Where(p => p.Kind == "Deposit").Sum(p => p.Amount);
        var remaining = Math.Max(0m, order.NetPrice - order.Paid);
        var orderItems = await db.OrderItems.AsNoTracking().Where(i => i.OrderId == order.Id).OrderBy(i => i.Id).ToListAsync(ct);

        using var pdf = new PdfLayoutWriter(
            orgName.ToUpperInvariant(),
            "HỢP ĐỒNG MUA BÁN XE & XÁC NHẬN ĐẶT CỌC",
            $"Mã ĐL: {order.DealerCode} · Kênh: {order.Channel} · Trạng thái: {OrderStatusLabel(order.Status)}",
            [$"SỐ HĐ: {order.Code}", $"Ngày lập: {order.CreatedAt:dd/MM/yyyy}", $"TVBH: {order.SalesConsultant ?? "Showroom"}"],
            $"MiniSales · Hợp đồng {order.Code} · In lúc {DateTime.Now:dd/MM/yyyy HH:mm}");

        pdf.AddTwoColumnInfoBoxes(
            "BÊN BÁN (SHOWROOM / ĐẠI LÝ)",
            [$"Đơn vị: {orgName}", $"Mã đại lý: {order.DealerCode}", $"Hóa đơn GTGT: {invoice?.InvoiceNo ?? "Chưa phát hành"}"],
            "BÊN MUA (KHÁCH HÀNG)",
            [$"Khách hàng: {order.CustomerName}", $"Điện thoại: {order.Phone}", $"MST: {invoice?.TaxCode ?? "Cá nhân / Theo HĐ"}"]);

        pdf.AddSectionHeading("1. THÔNG TIN XE / SẢN PHẨM & GIÁ TRỊ THANH TOÁN");
        var itemRows = orderItems.Count > 0
            ? orderItems.Select(i => (IReadOnlyList<string>)[$"{i.Model} ({i.SkuType})", i.Vin ?? order.Vin ?? "Chưa gán VIN", i.Quantity.ToString(), FormatVnd(i.LineTotal)]).ToList()
            : [(IReadOnlyList<string>)[order.Model, string.IsNullOrWhiteSpace(order.Vin) ? "Chưa gán VIN" : order.Vin, "1", FormatVnd(order.ListPrice)]];
        pdf.AddTable(["Dòng xe / Hạng mục", "Số khung (VIN)", "SL", "Thành tiền (VNĐ)"], [2.6f, 2f, 0.5f, 1.6f], itemRows, [false, false, true, true]);

        pdf.AddKeyValueTable([
            ("Giá niêm yết (VNĐ):", FormatVnd(order.ListPrice), false),
            ("Ưu đãi / Giảm giá thương mại:", $"- {FormatVnd(order.Discount + order.PromoDiscount)}", false),
            ("Tổng giá trị hợp đồng (Giá ròng):", FormatVnd(order.NetPrice), true),
            ("Tiền đặt cọc đã xác nhận:", FormatVnd(depositTotal), false),
            ("Tổng đã thanh toán (Cọc + Thanh toán):", FormatVnd(order.Paid), false),
            ("SỐ TIỀN CÒN PHẢI THU:", FormatVnd(remaining), remaining > 0)
        ]);

        pdf.AddSectionHeading($"2. LỊCH SỬ XÁC NHẬN ĐẶT CỌC & THANH TOÁN ({payments.Count} phiếu)");
        var payRows = payments.Select((p, idx) => (IReadOnlyList<string>)[
            (idx + 1).ToString(), p.Kind == "Deposit" ? "Đặt cọc" : p.Kind == "Refund" ? "Hoàn cọc" : "Thanh toán",
            string.IsNullOrWhiteSpace(p.RefNo) ? "—" : p.RefNo, $"{p.At:dd/MM/yyyy HH:mm}", FormatVnd(p.Amount)
        ]).ToList();
        pdf.AddTable(["STT", "Loại phiếu", "Mã chứng từ", "Thời gian", "Số tiền (VNĐ)"], [0.5f, 1.3f, 1.8f, 1.5f, 1.6f], payRows, [false, false, false, false, true], "Chưa ghi nhận phiếu thu đặt cọc / thanh toán.");

        pdf.AddSectionHeading("3. ĐIỀU KHOẢN CHUNG & XÁC NHẬN ĐẶT CỌC");
        pdf.AddInfoBox([
            "• Bên Mua xác nhận đặt cọc giữ xe theo đúng dòng xe, số khung VIN (nếu đã gán) và mức giá thỏa thuận nêu trên.",
            "• Bên Bán cam kết bảo đảm nguồn gốc hợp pháp, tiêu chuẩn chất lượng xuất xưởng và bàn giao đầy đủ hồ sơ khi Bên Mua hoàn tất thanh toán 100%.",
            "• Hợp đồng có hiệu lực kể từ ngày ký và xác nhận tiền cọc; mọi điều chỉnh lập thành phụ lục có xác nhận của hai bên."
        ]);

        pdf.AddSignaturePair("ĐẠI DIỆN BÊN MUA", "(Ký và ghi rõ họ tên)", order.CustomerName, "ĐẠI DIỆN BÊN BÁN", "(Ký, đóng dấu và ghi rõ họ tên)", orgName);
        return (pdf.Build(), $"hop-dong-{order.Code}.pdf");
    }

    public async Task<(byte[] Bytes, string FileName)?> ExportOrderDeliveryPdfAsync(string idOrCode, CancellationToken ct = default)
    {
        var order = await FindOrderAsync(idOrCode, ct);
        if (order is null) return null;

        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Org, ct);
        var orgName = string.IsNullOrWhiteSpace(org?.Name) ? "Showroom MiniSales" : org.Name;

        var delivery = await db.DeliveryOrders.AsNoTracking()
            .Where(x => x.OrgId == Org && x.OrderId == order.Id)
            .OrderBy(x => x.Status == DeliveryOrderStatus.Cancelled ? 1 : 0)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(ct);

        var invoice = await db.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == Org && x.OrderId == order.Id && x.Status == InvoiceStatus.Issued, ct);

        var doNo = delivery?.DeliveryOrderNo ?? $"DO-{order.Code}";
        var vin = !string.IsNullOrWhiteSpace(delivery?.Vin) ? delivery.Vin : (order.Vin ?? "Chưa gán VIN");
        var recipientName = delivery?.RecipientName ?? order.CustomerName;
        var recipientPhone = delivery?.RecipientPhone ?? order.Phone;
        var deliveryAddress = delivery?.DeliveryAddress ?? $"Showroom {order.DealerCode}";
        var remaining = Math.Max(0m, order.NetPrice - order.Paid);
        var paymentStatusText = remaining == 0m
            ? "Đã thanh toán đủ 100%"
            : (order.Paid > 0m ? $"Đã đặt cọc / thanh toán một phần (còn phải thu {FormatVnd(remaining)})" : "Chưa thanh toán");

        using var pdf = new PdfLayoutWriter(
            orgName.ToUpperInvariant(),
            "LỆNH GIAO HÀNG & BIÊN BẢN BÀN GIAO XE",
            $"Mã Đại lý: {order.DealerCode} · Chứng từ xuất kho và xác nhận bàn giao phương tiện",
            [$"SỐ LỆNH: {doNo}", $"Mã Hợp đồng: {order.Code}", $"Ngày lập: {(delivery?.CreatedAt ?? DateTime.Now):dd/MM/yyyy}"],
            $"MiniSales · Lệnh giao {doNo} · Hợp đồng {order.Code}");

        pdf.AddTwoColumnInfoBoxes(
            "THÔNG TIN KHÁCH HÀNG & ĐƠN HÀNG",
            [$"Khách hàng: {order.CustomerName}", $"Điện thoại: {order.Phone}", $"Mã HĐ: {order.Code} ({OrderStatusLabel(order.Status)})"],
            "NGƯỜI NHẬN & VẬN CHUYỂN",
            [$"Người nhận: {recipientName} ({recipientPhone})", $"Địa điểm: {deliveryAddress}", $"Vận tải: {delivery?.TransporterName ?? "—"} · BS: {delivery?.PlateNo ?? "—"}"]);

        pdf.AddSectionHeading("1. CHI TIẾT PHƯƠNG TIỆN BÀN GIAO");
        pdf.AddTable(
            ["STT", "Dòng xe / Sản phẩm", "Số khung / VIN", "Trạng thái giao"],
            [0.5f, 2.4f, 2.0f, 1.5f],
            [["1", order.Model, vin, delivery is not null ? DeliveryStatusLabel(delivery.Status) : OrderStatusLabel(order.Status)]]);

        pdf.AddSectionHeading("2. TÌNH TRẠNG THANH TOÁN & HÓA ĐƠN");
        pdf.AddKeyValueTable([
            ("Tổng giá trị hợp đồng:", FormatVnd(order.NetPrice), false),
            ("Số tiền đã thanh toán:", FormatVnd(order.Paid), false),
            ("Số tiền còn phải thu:", FormatVnd(remaining), remaining > 0),
            ("Tình trạng thanh toán:", paymentStatusText, false),
            ("Hóa đơn GTGT:", invoice?.InvoiceNo ?? "Chưa phát hành", false)
        ]);

        pdf.AddSectionHeading("3. KIỂM TRA BÀN GIAO & HỒ SƠ KÈM THEO");
        pdf.AddTable(
            ["STT", "Hạng mục bàn giao", "Xác nhận"],
            [0.5f, 3.5f, 1.4f],
            [
                ["1", "Ngoại thất, nội thất, sơn xe & kiểm tra kỹ thuật xuất xưởng (PDI)", delivery?.PdiPassed != false ? "[x] Đạt PDI" : "[ ] Lỗi PDI"],
                ["2", $"02 chìa khóa xe, bộ đồ nghề tiêu chuẩn, ODO bàn giao ({delivery?.OdoKm ?? 10} km)", "[x] Đầy đủ"],
                ["3", "Sổ bảo hành chính hãng & Sách hướng dẫn sử dụng", "[x] Đầy đủ"],
                ["4", "Hóa đơn GTGT, Phiếu kiểm tra chất lượng xuất xưởng & Hồ sơ ĐK xe", invoice != null ? "[x] Đầy đủ" : "[ ] Chờ HĐĐT"]
            ]);

        if (!string.IsNullOrWhiteSpace(delivery?.HandoverNote) || !string.IsNullOrWhiteSpace(delivery?.Remark))
            pdf.AddInfoBox([$"Ghi chú bàn giao: {delivery?.HandoverNote ?? delivery?.Remark}"]);

        pdf.AddSignaturePair("BÊN GIAO (SHOWROOM / KHO)", "(Ký, đóng dấu và ghi rõ họ tên)", orgName, "BÊN NHẬN (KHÁCH HÀNG)", "(Ký, ghi rõ họ tên và thời gian)", recipientName);
        return (pdf.Build(), $"phieu-giao-xe-{order.Code}.pdf");
    }

    public async Task<byte[]> ExportSalesSummaryPdfAsync(CancellationToken ct = default)
    {
        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == Org, ct);
        var orgName = string.IsNullOrWhiteSpace(org?.Name) ? "Showroom MiniSales" : org.Name;

        var orders = await db.Orders.AsNoTracking()
            .Where(x => x.OrgId == Org)
            .OrderByDescending(x => x.Id)
            .ToListAsync(ct);

        var dealerOrdersCount = await db.DealerOrders.AsNoTracking().CountAsync(x => x.OrgId == Org, ct);
        var deliveryCount = await db.DeliveryOrders.AsNoTracking().CountAsync(x => x.OrgId == Org, ct);

        var totalRevenue = orders.Where(o => o.Status != SalesStatus.Cancelled && o.Status != SalesStatus.Returned).Sum(o => o.NetPrice);
        var totalPaid = orders.Where(o => o.Status != SalesStatus.Cancelled && o.Status != SalesStatus.Returned).Sum(o => o.Paid);

        using var pdf = new PdfLayoutWriter(
            orgName.ToUpperInvariant(),
            "BÁO CÁO TỔNG HỢP BÁN XE & ĐƠN HÀNG ĐẠI LÝ",
            $"Hợp đồng: {orders.Count} · Đơn đại lý B2B: {dealerOrdersCount} · Lệnh giao xe: {deliveryCount}",
            [$"Tổng doanh số: {FormatVnd(totalRevenue)}", $"Đã thu: {FormatVnd(totalPaid)}", $"Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}"],
            $"MiniSales · Báo cáo Bán hàng · In lúc {DateTime.Now:dd/MM/yyyy HH:mm}");

        pdf.AddKpiRow([
            ("Tổng Hợp đồng", orders.Count.ToString()),
            ("Tổng Doanh số", FormatVnd(totalRevenue)),
            ("Tổng Đã thu", FormatVnd(totalPaid)),
            ("Đơn Đại lý B2B", dealerOrdersCount.ToString())
        ]);

        pdf.AddSectionHeading($"DANH SÁCH HỢP ĐỒNG BÁN XE ({orders.Count})");
        var rows = orders.Select(o => (IReadOnlyList<string>)[
            o.Code, o.CustomerName, o.Model, o.Channel, FormatVnd(o.NetPrice), OrderStatusLabel(o.Status)
        ]).ToList();
        pdf.AddTable(["Mã HĐ", "Khách hàng", "Dòng xe", "Kênh", "Giá trị ròng", "Trạng thái"], [1.2f, 1.8f, 1.6f, 0.9f, 1.3f, 1.1f], rows, [false, false, false, false, true, false], "Chưa có hợp đồng bán xe.");

        return pdf.Build();
    }

    private static string FormatVnd(decimal amount) => $"{amount:#,##0} đ";

    private static string OrderStatusLabel(SalesStatus st) => st switch
    {
        SalesStatus.Draft => "Nháp / Chờ cọc",
        SalesStatus.Signed => "Đã ký HĐ",
        SalesStatus.Deposited => "Đã đặt cọc",
        SalesStatus.BankPending => "Chờ giải ngân NH",
        SalesStatus.Paid => "Thanh toán đủ",
        SalesStatus.Delivered => "Đã bàn giao",
        SalesStatus.Closed => "Đã đóng hồ sơ",
        SalesStatus.CancelRequested => "Chờ duyệt hủy",
        SalesStatus.Cancelled => "Đã hủy",
        SalesStatus.ReturnRequested => "Chờ hoàn trả",
        SalesStatus.Returned => "Đã hoàn kho",
        _ => st.ToString()
    };

    private static string DeliveryStatusLabel(DeliveryOrderStatus st) => st switch
    {
        DeliveryOrderStatus.Pending => "Chờ duyệt xuất kho",
        DeliveryOrderStatus.Approved => "Đã duyệt xuất kho",
        DeliveryOrderStatus.InTransit => "Đang vận chuyển",
        DeliveryOrderStatus.Delivered => "Đã bàn giao",
        DeliveryOrderStatus.DeliveryFailed => "Giao thất bại",
        DeliveryOrderStatus.Rescheduled => "Đã hẹn lại",
        DeliveryOrderStatus.Cancelled => "Đã hủy",
        _ => st.ToString()
    };

    private static string DealerStatusLabel(DealerOrderStatus st) => st switch
    {
        DealerOrderStatus.Pending => "Chờ duyệt C1",
        DealerOrderStatus.CreditHold => "Tạm giữ Tín dụng",
        DealerOrderStatus.Approved1 => "Đã duyệt C1",
        DealerOrderStatus.Approved2 => "Chốt duyệt C2",
        DealerOrderStatus.VinAllocated => "Đã phân bổ VIN",
        DealerOrderStatus.Dispatched => "Đang xuất B2B",
        DealerOrderStatus.Completed => "Hoàn tất B2B",
        DealerOrderStatus.Rejected => "Từ chối",
        DealerOrderStatus.Cancelled => "Đã hủy",
        _ => st.ToString()
    };

    // ===== BI Report Exports =====
    public async Task<byte[]> ExportSalesBiWorkbookAsync(string? dealer = null, CancellationToken ct = default)
    {
        var r = await biReport.GetSalesBiReportAsync(dealer, null, null, ct);
        using var wb = new XLWorkbook();

        // 1. TongQuan_BI
        var wsSum = CreateSheet(wb, "TongQuan_BI", ["Chỉ số KPI", "Giá trị"], [36, 26]);
        var kpis = new (string K, string V)[]
        {
            ("Doanh thu thực nhận (Delivered/Closed)", FormatVnd(r.Summary.NetRevenue)),
            ("Giá trị đơn đã xác nhận (Booked)", FormatVnd(r.Summary.BookedRevenue)),
            ("Lợi nhuận gộp ước tính", FormatVnd(r.Summary.GrossProfit)),
            ("Biên lợi nhuận gộp (%)", $"{r.Summary.GrossMarginPercent:N2}%"),
            ("Giá trị đơn trung bình (AOV)", FormatVnd(r.Summary.Aov)),
            ("Tổng tiền cọc / thanh toán đã thu", FormatVnd(r.Summary.TotalDepositsCollected)),
            ("Tổng phải thu (AR)", FormatVnd(r.Summary.TotalOutstandingAr)),
            ("Báo giá chờ duyệt CK >10%", r.Summary.PendingApprovalDiscounts.ToString()),
            ("Lead -> Báo giá (%)", $"{r.Funnel.LeadToQuoteRate:N1}%"),
            ("Báo giá -> Hợp đồng (%)", $"{r.Funnel.QuoteToOrderRate:N1}%"),
            ("Đơn giao chưa xuất HĐĐT", r.TaxAudit.UninvoicedDeliveredCount.ToString()),
            ("Sai lệch đối soát Thuế (ReconcileDiff)", FormatVnd(r.TaxAudit.ReconcileDiff))
        };
        for (int i = 0; i < kpis.Length; i++)
        {
            wsSum.Cell(i + 2, 1).Value = kpis[i].K;
            wsSum.Cell(i + 2, 2).Value = kpis[i].V;
            StyleDataRow(wsSum, i + 2, 2);
        }

        // 2. DoanhThu_DaiLy
        var wsD = CreateSheet(wb, "DoanhThu_DaiLy",
            ["Mã ĐL", "Tên Đại lý", "Kênh", "Số đơn", "Đã giao", "Doanh thu (đ)", "Giá vốn (đ)", "Lãi gộp (đ)", "Biên GP (%)"],
            [12, 30, 14, 10, 10, 20, 20, 20, 12]);
        int row = 2;
        foreach (var d in r.ByDealer)
        {
            wsD.Cell(row, 1).Value = d.DealerCode;
            wsD.Cell(row, 2).Value = d.DealerName;
            wsD.Cell(row, 3).Value = d.ChannelType;
            wsD.Cell(row, 4).Value = d.OrdersCount;
            wsD.Cell(row, 5).Value = d.DeliveredCount;
            SetMoney(wsD.Cell(row, 6), d.NetRevenue);
            SetMoney(wsD.Cell(row, 7), d.CostTotal);
            SetMoney(wsD.Cell(row, 8), d.GrossProfit);
            wsD.Cell(row, 9).Value = d.GrossMarginPercent;
            StyleDataRow(wsD, row++, 9);
        }

        // 3. TuoiNo_AR
        var wsAr = CreateSheet(wb, "TuoiNo_AR",
            ["Mã HĐ", "Khách hàng", "SĐT", "Đại lý", "Dòng xe", "Giá trị (đ)", "Đã thu (đ)", "Còn nợ (đ)", "Tuổi nợ (ngày)", "Nhóm tuổi"],
            [18, 28, 14, 12, 24, 18, 18, 18, 14, 14]);
        row = 2;
        foreach (var a in r.ArItems)
        {
            wsAr.Cell(row, 1).Value = a.OrderCode;
            wsAr.Cell(row, 2).Value = a.CustomerName;
            wsAr.Cell(row, 3).Value = a.Phone;
            wsAr.Cell(row, 4).Value = a.DealerCode;
            wsAr.Cell(row, 5).Value = a.Model;
            SetMoney(wsAr.Cell(row, 6), a.NetPrice);
            SetMoney(wsAr.Cell(row, 7), a.Paid);
            SetMoney(wsAr.Cell(row, 8), a.Outstanding);
            wsAr.Cell(row, 9).Value = a.AgingDays;
            wsAr.Cell(row, 10).Value = a.Bucket;
            StyleDataRow(wsAr, row++, 10);
        }

        // 4. KiemSoat_ChietKhau
        var wsDisc = CreateSheet(wb, "KiemSoat_ChietKhau",
            ["Số BG", "Khách hàng", "Đại lý", "TVBH", "Dòng xe", "Niêm yết (đ)", "Tổng giảm (đ)", "% CK", "Trạng thái", "Người duyệt"],
            [16, 26, 12, 20, 24, 18, 18, 10, 16, 24]);
        row = 2;
        foreach (var dc in r.DiscountAuditItems)
        {
            wsDisc.Cell(row, 1).Value = dc.QuoteNo;
            wsDisc.Cell(row, 2).Value = dc.CustomerName;
            wsDisc.Cell(row, 3).Value = dc.DealerCode;
            wsDisc.Cell(row, 4).Value = dc.SalesConsultant ?? "";
            wsDisc.Cell(row, 5).Value = dc.Model;
            SetMoney(wsDisc.Cell(row, 6), dc.ListPrice);
            SetMoney(wsDisc.Cell(row, 7), dc.TotalDiscount);
            wsDisc.Cell(row, 8).Value = dc.DiscountPercent;
            wsDisc.Cell(row, 9).Value = dc.Status;
            wsDisc.Cell(row, 10).Value = dc.ApprovedBy ?? "";
            StyleDataRow(wsDisc, row++, 10);
        }

        // 5. PhanBo_DaiLy_TinDung
        var wsAlloc = CreateSheet(wb, "PhanBo_DaiLy_TinDung",
            ["Mã ĐL", "Tên Đại lý", "Số đơn", "SL Đặt", "SL Duyệt", "Fill Rate %", "Hạn mức (đ)", "Công nợ (đ)", "% Dùng TD", "CreditHold"],
            [12, 28, 10, 10, 10, 12, 18, 18, 12, 12]);
        row = 2;
        foreach (var al in r.DealerAllocations)
        {
            wsAlloc.Cell(row, 1).Value = al.DealerCode;
            wsAlloc.Cell(row, 2).Value = al.DealerName;
            wsAlloc.Cell(row, 3).Value = al.OrdersCount;
            wsAlloc.Cell(row, 4).Value = al.RequestedQty;
            wsAlloc.Cell(row, 5).Value = al.ApprovedQty;
            wsAlloc.Cell(row, 6).Value = al.FillRatePercent;
            SetMoney(wsAlloc.Cell(row, 7), al.CreditLimit);
            SetMoney(wsAlloc.Cell(row, 8), al.CurrentReceivable);
            wsAlloc.Cell(row, 9).Value = al.CreditUtilPercent;
            wsAlloc.Cell(row, 10).Value = al.CreditHoldCount;
            StyleDataRow(wsAlloc, row++, 10);
        }

        // 6. Kenh_Omnichannel_OTD
        var wsCh = CreateSheet(wb, "Kenh_Omnichannel_OTD",
            ["Kênh bán", "Tổng đơn", "Đã giao", "Hoàn/Hủy", "GMV (đ)", "Phí sàn & VC (đ)", "Net P&L (đ)", "Tỷ lệ hoàn %", "OTD %"],
            [16, 12, 12, 12, 18, 18, 18, 14, 12]);
        row = 2;
        foreach (var ch in r.ChannelLogistics)
        {
            wsCh.Cell(row, 1).Value = ch.Channel;
            wsCh.Cell(row, 2).Value = ch.OrdersCount;
            wsCh.Cell(row, 3).Value = ch.DeliveredCount;
            wsCh.Cell(row, 4).Value = ch.ReturnedCount;
            SetMoney(wsCh.Cell(row, 5), ch.Gmv);
            SetMoney(wsCh.Cell(row, 6), ch.PlatformFees);
            SetMoney(wsCh.Cell(row, 7), ch.NetChannelPnl);
            wsCh.Cell(row, 8).Value = ch.ReturnRatePercent;
            wsCh.Cell(row, 9).Value = ch.OtdRatePercent;
            StyleDataRow(wsCh, row++, 9);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportSalesBiPdfAsync(string? dealer = null, CancellationToken ct = default)
    {
        var r = await biReport.GetSalesBiReportAsync(dealer, null, null, ct);
        using var pdf = new PdfLayoutWriter(
            "MINISALES BI ANALYTICS",
            "BÁO CÁO PHÂN TÍCH KINH DOANH & BIÊN LỢI NHUẬN (BI)",
            "8 Góc nhìn Quản trị: P&L Đa kênh, Phễu, Biên lợi nhuận, Tuổi nợ AR, Phân bổ ĐL & Thuế TT78",
            [$"DT thực nhận: {FormatVnd(r.Summary.NetRevenue)}", $"Biên GP: {r.Summary.GrossMarginPercent:N2}%", $"Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}"],
            $"MiniSales BI · In lúc {DateTime.Now:dd/MM/yyyy HH:mm}");

        pdf.AddKpiRow([
            ("Doanh thu thực nhận", FormatVnd(r.Summary.NetRevenue)),
            ("Lãi gộp ước tính", $"{FormatVnd(r.Summary.GrossProfit)} ({r.Summary.GrossMarginPercent}%)"),
            ("Phải thu (AR)", FormatVnd(r.Summary.TotalOutstandingAr)),
            ("Chuyển đổi L2Q / Win", $"{r.Funnel.LeadToQuoteRate}% / {r.Funnel.WinRate}%")
        ]);

        pdf.AddSectionHeading("1. DOANH THU & BIÊN LỢI NHUẬN THEO ĐẠI LÝ");
        var dRows = r.ByDealer.Take(12).Select(d => (IReadOnlyList<string>)[
            d.DealerCode, d.DealerName, d.OrdersCount.ToString(), FormatVnd(d.NetRevenue), FormatVnd(d.GrossProfit), $"{d.GrossMarginPercent:N1}%"
        ]).ToList();
        pdf.AddTable(["Mã ĐL", "Đại lý / Kênh", "Đơn", "Doanh thu", "Lãi gộp", "Biên %"], [1.1f, 2.3f, 0.7f, 1.6f, 1.6f, 0.9f], dRows, [false, false, true, true, true, true]);

        pdf.AddSectionHeading("2. ĐỐI SOÁT KÊNH OMNICHANNEL & SLA OTD");
        var cRows = r.ChannelLogistics.Select(c => (IReadOnlyList<string>)[
            c.Channel, c.OrdersCount.ToString(), FormatVnd(c.Gmv), FormatVnd(c.NetChannelPnl), $"{c.ReturnRatePercent}%", $"{c.OtdRatePercent}%"
        ]).ToList();
        pdf.AddTable(["Kênh", "Số đơn", "GMV (đ)", "Net P&L (đ)", "Hoàn %", "OTD %"], [1.4f, 0.8f, 1.7f, 1.7f, 1.0f, 1.0f], cRows, [false, true, true, true, true, true]);

        pdf.AddSectionHeading($"3. TUỔI NỢ PHẢI THU (TỔNG AR: {FormatVnd(r.Summary.TotalOutstandingAr)})");
        var arRows = r.ArItems.Take(12).Select(a => (IReadOnlyList<string>)[
            a.OrderCode, a.CustomerName, a.Model, FormatVnd(a.Outstanding), $"{a.AgingDays} ngày ({a.Bucket})"
        ]).ToList();
        pdf.AddTable(["Mã HĐ", "Khách hàng", "Dòng xe", "Còn nợ", "Tuổi nợ"], [1.3f, 2.0f, 1.6f, 1.5f, 1.3f], arRows, [false, false, false, true, true]);

        return pdf.Build();
    }

    // ===== Master Data Exports (All 13 Masters) =====
    private async Task<(string Title, string[] Headers, List<string[]> Rows)?> LoadMasterExportDataAsync(string resource, string? q, CancellationToken ct)
    {
        var key = resource.Trim().ToLowerInvariant();
        string kw = q?.Trim() ?? "";
        bool Match(params string?[] vals) => string.IsNullOrEmpty(kw) || vals.Any(v => v != null && v.Contains(kw, StringComparison.OrdinalIgnoreCase));

        switch (key)
        {
            case "customers":
                var custs = (await db.MasterCustomers.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync(ct))
                    .Where(x => Match(x.Code, x.FullName, x.Phone, x.TaxCode)).ToList();
                return ("DANH MỤC KHÁCH HÀNG B2C & B2B",
                    ["Mã KH", "Loại", "Họ tên / Doanh nghiệp", "SĐT", "MST", "Tỉnh/TP", "Hạng", "Công nợ (đ)"],
                    custs.Select(x => new[] { x.Code, x.CustomerType, x.FullName, x.Phone, x.TaxCode ?? "", x.Province, x.Tier, FormatVnd(x.CurrentDebt) }).ToList());

            case "models":
                var models = (await db.MasterModels.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.ModelCode).ToListAsync(ct))
                    .Where(x => Match(x.ModelCode, x.ModelName, x.SpecCode, x.VariantName)).ToList();
                return ("DANH MỤC DÒNG XE & PHIÊN BẢN",
                    ["Mã Model", "Tên dòng xe", "Mã Spec", "Phân khúc", "Nhiên liệu", "Giá niêm yết", "Giá sàn", "VAT %"],
                    models.Select(x => new[] { x.ModelCode, x.ModelName, x.SpecCode, x.Segment, x.FuelType, FormatVnd(x.BaseListPrice), FormatVnd(x.FloorPrice), $"{x.DefaultVatRate:0}%" }).ToList());

            case "dealers":
                var dealers = (await db.MasterDealers.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.DealerCode).ToListAsync(ct))
                    .Where(x => Match(x.DealerCode, x.DealerName, x.Region, x.ChannelType)).ToList();
                return ("DANH MỤC ĐẠI LÝ & SHOWROOM",
                    ["Mã ĐL", "Tên Đại lý", "Kênh", "Khu vực", "Chuẩn", "Quản lý", "Hạn mức (đ)", "Công nợ (đ)"],
                    dealers.Select(x => new[] { x.DealerCode, x.DealerName, x.ChannelType, x.Region, x.Tier, x.ManagerName ?? "", FormatVnd(x.CreditLimit), FormatVnd(x.CurrentReceivable) }).ToList());

            case "sales-reps":
                var reps = (await db.MasterSalesReps.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.StaffCode).ToListAsync(ct))
                    .Where(x => Match(x.StaffCode, x.FullName, x.DealerCode, x.Title)).ToList();
                return ("DANH MỤC TƯ VẤN BÁN HÀNG & HOA HỒNG",
                    ["Mã NV", "Họ tên", "Đại lý", "Chức danh", "Hạng HH", "Hoa hồng %", "Quota (xe)", "CK tối đa %"],
                    reps.Select(x => new[] { x.StaffCode, x.FullName, x.DealerCode, x.Title, x.CommissionTier, $"{x.BaseCommissionRate:0.0}%", x.MonthlyUnitQuota.ToString(), $"{x.MaxDiscountPercent:0}%" }).ToList());

            case "price-rules":
                var rules = (await db.MasterPriceRules.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.RuleCode).ToListAsync(ct))
                    .Where(x => Match(x.RuleCode, x.RuleName, x.PolicyCode, x.ModelCode)).ToList();
                return ("BẢNG GIÁ & QUY TẮC CHIẾT KHẤU",
                    ["Mã Quy tắc", "Tên bảng giá", "Chính sách", "Model", "Giá bán lẻ", "Giá bán buôn", "Max TVBH %", "Max TP %"],
                    rules.Select(x => new[] { x.RuleCode, x.RuleName, x.PolicyCode, x.ModelCode, FormatVnd(x.RetailListPrice), FormatVnd(x.WholesalePrice), $"{x.MaxRepDiscountPercent:0}%", $"{x.MaxManagerDiscountPercent:0}%" }).ToList());

            case "vins":
                var vins = (await db.MasterVinUnits.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Vin).ToListAsync(ct))
                    .Where(x => Match(x.Vin, x.ModelName, x.WarehouseName, x.UnitStatus)).ToList();
                return ("KHO SỐ KHUNG (VIN) & KIỂM ĐỊNH PDI",
                    ["Số khung VIN", "Dòng xe", "Màu sắc", "Kho bãi", "Năm SX", "Trạng thái", "PDI", "Đơn giữ"],
                    vins.Select(x => new[] { x.Vin, x.ModelName, x.ColorName, x.WarehouseName, x.ManufactureYear.ToString(), x.UnitStatus, x.PdiStatus, x.ReservedOrderCode ?? "—" }).ToList());

            case "colors":
                var colors = (await db.MasterVehicleColors.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.ColorCode).ToListAsync(ct))
                    .Where(x => Match(x.ColorCode, x.ColorName, x.ColorCategory)).ToList();
                return ("BẢNG MÀU NGOẠI THẤT & NỘI THẤT",
                    ["Mã màu", "Tên màu", "Phân loại", "Mã Hex", "Nội thất", "Phụ thu (đ)", "Lead Time (ngày)"],
                    colors.Select(x => new[] { x.ColorCode, x.ColorName, x.ColorCategory, x.HexCode, x.InteriorColorName, FormatVnd(x.SurchargeAmount), x.EstimatedLeadDays.ToString() }).ToList());

            case "promotions":
                var promos = (await db.MasterPromotions.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.PromoCode).ToListAsync(ct))
                    .Where(x => Match(x.PromoCode, x.PromoName, x.PromoType)).ToList();
                return ("CHƯƠNG TRÌNH KHUYẾN MÃI & NGÂN SÁCH",
                    ["Mã CTKM", "Tên chương trình", "Loại ưu đãi", "Giá trị", "Ngân sách", "Đã dùng", "Lượt dùng"],
                    promos.Select(x => new[] { x.PromoCode, x.PromoName, x.PromoType, x.DiscountType == "Percentage" ? $"{x.DiscountValue:0.0}%" : FormatVnd(x.DiscountValue), FormatVnd(x.TotalBudget), FormatVnd(x.UsedBudget), $"{x.UsedRedemptions}/{x.MaxRedemptions}" }).ToList());

            case "warehouses":
                var whs = (await db.MasterWarehouses.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.WarehouseCode).ToListAsync(ct))
                    .Where(x => Match(x.WarehouseCode, x.WarehouseName, x.Province)).ToList();
                return ("DANH MỤC KHO BÃI & ĐIỂM TẬP KẾT",
                    ["Mã Kho", "Tên Kho bãi", "Loại kho", "Đại lý", "Tỉnh/TP", "Sức chứa (xe)", "Quản lý"],
                    whs.Select(x => new[] { x.WarehouseCode, x.WarehouseName, x.WarehouseType, x.DealerCode, x.Province, x.CapacityUnits.ToString(), x.ManagerName ?? "" }).ToList());

            case "transporters":
                var trs = (await db.MasterTransporters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.TransporterCode).ToListAsync(ct))
                    .Where(x => Match(x.TransporterCode, x.TransporterName, x.ServiceType)).ToList();
                return ("ĐƠN VỊ VẬN TẢI & LOGISTICS 3PL",
                    ["Mã Vận tải", "Tên đơn vị", "Dịch vụ", "Liên hệ", "SĐT", "Đơn giá/km", "SLA nội/liên tỉnh"],
                    trs.Select(x => new[] { x.TransporterCode, x.TransporterName, x.ServiceType, x.ContactPerson ?? "", x.Phone ?? "", FormatVnd(x.BaseFeePerKm), $"{x.SlaHoursIntraCity}h / {x.SlaHoursInterProvince}h" }).ToList());

            case "banks":
                var bks = (await db.MasterBankPartners.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.BankCode).ToListAsync(ct))
                    .Where(x => Match(x.BankCode, x.BankName, x.ContactRmName)).ToList();
                return ("ĐỐI TÁC NGÂN HÀNG & GÓI TÀI TRỢ VAY",
                    ["Mã NH", "Tên Ngân hàng", "Max LTV %", "Kỳ hạn max", "Lãi suất ưu đãi", "SLA duyệt", "RM phụ trách"],
                    bks.Select(x => new[] { x.BankCode, x.BankName, $"{x.MaxLtvPercent:0}%", $"{x.MaxTenorMonths} tháng", $"{x.PreferentialRate:0.0}%", $"{x.SlaApprovalDays} ngày", x.ContactRmName ?? "" }).ToList());

            case "payment-methods":
                var pms = (await db.MasterPaymentMethods.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.MethodCode).ToListAsync(ct))
                    .Where(x => Match(x.MethodCode, x.MethodName, x.MethodType)).ToList();
                return ("PHƯƠNG THỨC THANH TOÁN & TÀI KHOẢN THU",
                    ["Mã PTTT", "Tên phương thức", "Loại", "Số TK", "Ngân hàng", "Phí cổng %", "Auto Verify"],
                    pms.Select(x => new[] { x.MethodCode, x.MethodName, x.MethodType, x.BankAccountNo ?? "", x.BankName ?? "", $"{x.GatewayFeePercent:0.00}%", x.AutoVerifyEnabled ? "Có" : "Không" }).ToList());

            case "invoice-series":
                var srs = (await db.MasterInvoiceSeries.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.SeriesCode).ToListAsync(ct))
                    .Where(x => Match(x.SeriesCode, x.TvanProvider)).ToList();
                return ("DẢI SỐ HÓA ĐƠN ĐIỆN TỬ TT78",
                    ["Mẫu số", "Ký hiệu", "Số hiện tại", "Giới hạn dải", "Thuế suất mặc định", "Cổng TVAN", "Mặc định"],
                    srs.Select(x => new[] { x.TemplateCode, x.SeriesCode, x.CurrentNumber.ToString(), $"{x.StartNumber}-{x.EndNumber}", $"{x.DefaultTaxRate:0}%", x.TvanProvider, x.IsDefault ? "Có" : "Không" }).ToList());

            default:
                return null;
        }
    }

    public async Task<(byte[] Bytes, string FileName)?> ExportMasterWorkbookAsync(string resource, string? q = null, CancellationToken ct = default)
    {
        var data = await LoadMasterExportDataAsync(resource, q, ct);
        if (data is null) return null;
        var (title, headers, rows) = data.Value;
        using var wb = new XLWorkbook();
        var widths = Enumerable.Repeat(20.0, headers.Length).ToArray();
        var ws = CreateSheet(wb, resource.Replace("-", "_"), headers, widths);
        int row = 2;
        foreach (var r in rows)
        {
            for (int c = 0; c < headers.Length; c++)
                ws.Cell(row, c + 1).Value = r[c];
            StyleDataRow(ws, row++, headers.Length);
        }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return (ms.ToArray(), $"minisales-master-{resource}.xlsx");
    }

    public async Task<(byte[] Bytes, string FileName)?> ExportMasterPdfAsync(string resource, string? q = null, CancellationToken ct = default)
    {
        var data = await LoadMasterExportDataAsync(resource, q, ct);
        if (data is null) return null;
        var (title, headers, rows) = data.Value;
        using var pdf = new PdfLayoutWriter(
            "MINISALES MASTER DATA",
            title,
            $"Tổng số bản ghi: {rows.Count} · Bộ lọc: {(string.IsNullOrWhiteSpace(q) ? "Tất cả" : q)}",
            [$"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}"],
            $"MiniSales Master Data ({resource})",
            landscape: true);

        var weights = Enumerable.Repeat(1.0f, headers.Length).ToArray();
        var tableRows = rows.Select(r => (IReadOnlyList<string>)r).ToList();
        pdf.AddTable(headers, weights, tableRows);
        return (pdf.Build(), $"minisales-master-{resource}.pdf");
    }

    public byte[] ExportTableExcel(ExportTableRequest req)
    {
        var cols = (req.Columns is { Count: > 0 } ? req.Columns : ["Dữ liệu"]).ToArray();
        var rows = req.Rows ?? [];
        var widths = cols.Select(c => Math.Clamp(c.Length + 8.0, 14.0, 36.0)).ToArray();

        using var wb = new XLWorkbook();
        var ws = CreateSheet(wb, SanitizeSheetName(req.Title ?? "DuLieu"), cols, widths);
        int row = 2;
        foreach (var r in rows)
        {
            for (int c = 0; c < cols.Length; c++)
            {
                var cell = ws.Cell(row, c + 1);
                if (c >= r.Count) { cell.Value = ""; continue; }
                var el = r[c];
                switch (el.ValueKind)
                {
                    case JsonValueKind.Number when el.TryGetDecimal(out var dec):
                        cell.Value = dec;
                        if (dec != Math.Truncate(dec) || Math.Abs(dec) >= 1000)
                            cell.Style.NumberFormat.Format = "#,##0.##";
                        break;
                    case JsonValueKind.True:
                        cell.Value = "Có";
                        break;
                    case JsonValueKind.False:
                        cell.Value = "Không";
                        break;
                    case JsonValueKind.Null or JsonValueKind.Undefined:
                        cell.Value = "";
                        break;
                    default:
                        cell.Value = el.ValueKind == JsonValueKind.String ? (el.GetString() ?? "") : el.ToString();
                        break;
                }
            }
            StyleDataRow(ws, row++, cols.Length);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportTablePdf(ExportTableRequest req)
    {
        var title = string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO NGHIỆP VỤ MINISALES" : req.Title.Trim();
        var cols = (req.Columns is { Count: > 0 } ? req.Columns : ["Nội dung"]).ToArray();
        var rows = (req.Rows ?? [])
            .Select(r => (IReadOnlyList<string>)Enumerable.Range(0, cols.Length)
                .Select(i => i < r.Count ? JsonCellToString(r[i]) : "")
                .ToArray())
            .ToList();

        using var pdf = new PdfLayoutWriter(
            "MINISALES ENTERPRISE · LEAD-TO-CASH & B2B",
            title,
            $"Dữ liệu hiển thị trên màn hình · Tổng số: {rows.Count} dòng",
            [$"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}", $"Số cột: {cols.Length}"],
            $"MiniSales · {title} · In lúc {DateTime.Now:dd/MM/yyyy HH:mm}",
            landscape: cols.Length > 5);

        var weights = Enumerable.Repeat(1.0f, cols.Length).ToArray();
        pdf.AddTable(cols, weights, rows, null, "Không có dữ liệu phù hợp.");
        return pdf.Build();
    }

    private static string JsonCellToString(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString() ?? "",
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        JsonValueKind.True => "Có",
        JsonValueKind.False => "Không",
        _ => el.ToString()
    };

    private static string SanitizeSheetName(string name)
    {
        var invalid = new[] { '\\', '/', '?', '*', '[', ']', ':' };
        var cleaned = new string(name.Where(ch => !invalid.Contains(ch)).ToArray()).Trim();
        if (string.IsNullOrEmpty(cleaned)) cleaned = "DuLieu";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }
}
