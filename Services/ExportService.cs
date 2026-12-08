using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MiniSales.Services;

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
}

public sealed class ExportService(AppDbContext db, ITenantContext tenant, IBiReportService biReport) : IExportService
{
    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";
    private static readonly XLColor HeaderBg = XLColor.FromHtml("#0F766E");
    private static readonly XLColor ZebraBg = XLColor.FromHtml("#F0FDFA");
    private static readonly Color PdfTeal = Color.FromHex("#0F766E");
    private static readonly Color PdfTealSoft = Color.FromHex("#F0FDFA");
    private static readonly Color PdfBorder = Color.FromHex("#CBD5E1");
    private static readonly Color PdfMuted = Color.FromHex("#475569");

    static ExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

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

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Row(r =>
                    {
                        r.RelativeItem().Column(left =>
                        {
                            left.Item().Text(orgName.ToUpperInvariant()).Bold().FontSize(12).FontColor(PdfTeal);
                            left.Item().Text($"Mã Showroom / Đại lý: {order.DealerCode}").FontSize(9).FontColor(PdfMuted);
                            left.Item().Text("Hệ thống Quản trị Bán xe MiniSales").FontSize(9).FontColor(PdfMuted);
                        });
                        r.ConstantItem(200).AlignRight().Column(right =>
                        {
                            right.Item().Text($"SỐ HĐ: {order.Code}").Bold().FontSize(11).FontColor(PdfTeal);
                            right.Item().Text($"Ngày lập: {order.CreatedAt:dd/MM/yyyy}").FontSize(9);
                            right.Item().Text($"Trạng thái: {OrderStatusLabel(order.Status)}").FontSize(9).Bold();
                        });
                    });

                    col.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor(PdfTeal);
                    col.Item().PaddingTop(10).AlignCenter().Text("HỢP ĐỒNG MUA BÁN XE & XÁC NHẬN ĐẶT CỌC").Bold().FontSize(14).FontColor(PdfTeal);
                    col.Item().AlignCenter().Text("(Phiếu Đơn hàng Bán lẻ kiêm Xác nhận Đặt cọc)").FontSize(9.5f).Italic().FontColor(PdfMuted);
                });

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(10);

                    // Thông tin hai bên
                    col.Item().Row(r =>
                    {
                        r.Spacing(12);
                        r.RelativeItem().Border(0.75f).BorderColor(PdfBorder).Padding(8).Column(b =>
                        {
                            b.Item().Text("BÊN BÁN (SHOWROOM / ĐẠI LÝ)").Bold().FontSize(9.5f).FontColor(PdfTeal);
                            b.Item().PaddingTop(3).Text($"Đơn vị: {orgName}").SemiBold();
                            b.Item().Text($"Mã đại lý: {order.DealerCode}");
                            b.Item().Text($"Hóa đơn GTGT: {invoice?.InvoiceNo ?? "Chưa phát hành"}");
                        });
                        r.RelativeItem().Border(0.75f).BorderColor(PdfBorder).Padding(8).Column(b =>
                        {
                            b.Item().Text("BÊN MUA (KHÁCH HÀNG)").Bold().FontSize(9.5f).FontColor(PdfTeal);
                            b.Item().PaddingTop(3).Text($"Họ tên / Đơn vị: {order.CustomerName}").SemiBold();
                            b.Item().Text($"Điện thoại: {order.Phone}");
                            b.Item().Text($"Mã số thuế: {invoice?.TaxCode ?? "Cá nhân / Theo HĐ"}");
                        });
                    });

                    // Thông tin sản phẩm & Giá trị hợp đồng
                    col.Item().Text("1. THÔNG TIN XE & GIÁ TRỊ THANH TOÁN").Bold().FontSize(10.5f).FontColor(PdfTeal);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(2);
                            c.RelativeColumn(2);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Dòng xe / Phiên bản");
                            HeaderCell(h.Cell(), "Số khung (VIN)");
                            HeaderCell(h.Cell(), "Thành tiền (VNĐ)", right: true);
                        });
                        DataCell(t.Cell(), order.Model, bold: true);
                        DataCell(t.Cell(), string.IsNullOrWhiteSpace(order.Vin) ? "Chưa gán VIN" : order.Vin);
                        DataCell(t.Cell(), FormatVnd(order.ListPrice), right: true);
                    });

                    // Bảng tổng hợp đặt cọc & công nợ
                    col.Item().Background(PdfTealSoft).Border(0.75f).BorderColor(PdfBorder).Padding(8).Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(2);
                        });
                        SummaryRow(t, "Giá niêm yết (VNĐ):", FormatVnd(order.ListPrice));
                        SummaryRow(t, "Ưu đãi / Giảm giá thương mại:", $"- {FormatVnd(order.Discount)}");
                        SummaryRow(t, "Tổng giá trị hợp đồng (Giá ròng):", FormatVnd(order.NetPrice), bold: true);
                        SummaryRow(t, "Tiền đặt cọc đã xác nhận:", FormatVnd(depositTotal));
                        SummaryRow(t, "Tổng đã thanh toán (Cọc + Thanh toán):", FormatVnd(order.Paid));
                        SummaryRow(t, "SỐ TIỀN CÒN PHẢI THU:", FormatVnd(remaining), bold: true, highlight: remaining > 0);
                    });

                    // Chi tiết các lần đặt cọc / thanh toán
                    col.Item().Text($"2. LỊCH SỬ XÁC NHẬN ĐẶT CỌC & THANH TOÁN ({payments.Count} phiếu)").Bold().FontSize(10.5f).FontColor(PdfTeal);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(32);
                            c.RelativeColumn(1.4f);
                            c.RelativeColumn(2);
                            c.RelativeColumn(1.6f);
                            c.RelativeColumn(1.8f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "STT");
                            HeaderCell(h.Cell(), "Loại phiếu");
                            HeaderCell(h.Cell(), "Mã chứng từ");
                            HeaderCell(h.Cell(), "Thời gian");
                            HeaderCell(h.Cell(), "Số tiền (VNĐ)", right: true);
                        });
                        if (payments.Count == 0)
                        {
                            t.Cell().ColumnSpan(5).Border(0.5f).BorderColor(PdfBorder).Padding(6)
                                .Text("Chưa ghi nhận phiếu thu đặt cọc / thanh toán.").Italic().FontColor(PdfMuted);
                        }
                        else
                        {
                            int stt = 1;
                            foreach (var p in payments)
                            {
                                DataCell(t.Cell(), stt.ToString());
                                DataCell(t.Cell(), p.Kind == "Deposit" ? "Đặt cọc" : "Thanh toán");
                                DataCell(t.Cell(), string.IsNullOrWhiteSpace(p.RefNo) ? "—" : p.RefNo);
                                DataCell(t.Cell(), $"{p.At:dd/MM/yyyy HH:mm}");
                                DataCell(t.Cell(), FormatVnd(p.Amount), right: true, bold: true);
                                stt++;
                            }
                        }
                    });

                    // Điều khoản
                    col.Item().Text("3. ĐIỀU KHOẢN CHUNG & XÁC NHẬN ĐẶT CỌC").Bold().FontSize(10.5f).FontColor(PdfTeal);
                    col.Item().Column(terms =>
                    {
                        terms.Spacing(3);
                        terms.Item().Text("• Bên Mua xác nhận đặt cọc giữ xe theo đúng dòng xe, số khung VIN (nếu đã gán) và mức giá thỏa thuận nêu trên.").FontSize(9);
                        terms.Item().Text("• Bên Bán cam kết bảo đảm nguồn gốc hợp pháp, tiêu chuẩn chất lượng xuất xưởng và bàn giao đầy đủ hồ sơ xe khi Bên Mua hoàn tất thanh toán 100%.").FontSize(9);
                        terms.Item().Text("• Hợp đồng có hiệu lực kể từ ngày ký và xác nhận tiền cọc; mọi điều chỉnh phải được lập thành phụ lục có xác nhận của hai bên.").FontSize(9);
                    });

                    // Khung ký
                    col.Item().PaddingTop(14).Row(r =>
                    {
                        r.Spacing(24);
                        SignatureBox(r.RelativeItem(), "ĐẠI DIỆN BÊN MUA", "(Ký và ghi rõ họ tên)", order.CustomerName);
                        SignatureBox(r.RelativeItem(), "ĐẠI DIỆN BÊN BÁN", "(Ký, đóng dấu và ghi rõ họ tên)", orgName);
                    });
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8.5f).FontColor(PdfMuted));
                    t.Span($"MiniSales · Hợp đồng {order.Code} · In lúc {DateTime.Now:dd/MM/yyyy HH:mm} · Trang ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();

        return (pdfBytes, $"hop-dong-{order.Code}.pdf");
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

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Column(col =>
                {
                    col.Item().Row(r =>
                    {
                        r.RelativeItem().Column(left =>
                        {
                            left.Item().Text(orgName.ToUpperInvariant()).Bold().FontSize(12).FontColor(PdfTeal);
                            left.Item().Text($"Mã Showroom / Đại lý: {order.DealerCode}").FontSize(9).FontColor(PdfMuted);
                            left.Item().Text("Hệ thống Quản trị Xuất kho & Giao xe MiniSales").FontSize(9).FontColor(PdfMuted);
                        });
                        r.ConstantItem(210).AlignRight().Column(right =>
                        {
                            right.Item().Text($"SỐ LỆNH: {doNo}").Bold().FontSize(11).FontColor(PdfTeal);
                            right.Item().Text($"Mã Hợp đồng: {order.Code}").FontSize(9).SemiBold();
                            right.Item().Text($"Ngày lập: {(delivery?.CreatedAt ?? DateTime.Now):dd/MM/yyyy}").FontSize(9);
                        });
                    });

                    col.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor(PdfTeal);
                    col.Item().PaddingTop(10).AlignCenter().Text("LỆNH GIAO HÀNG & BIÊN BẢN BÀN GIAO XE").Bold().FontSize(14).FontColor(PdfTeal);
                    col.Item().AlignCenter().Text("(Chứng từ xuất kho và xác nhận bàn giao phương tiện)").FontSize(9.5f).Italic().FontColor(PdfMuted);
                });

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(10);

                    // Thông tin khách hàng & giao nhận
                    col.Item().Row(r =>
                    {
                        r.Spacing(12);
                        r.RelativeItem().Border(0.75f).BorderColor(PdfBorder).Padding(8).Column(b =>
                        {
                            b.Item().Text("THÔNG TIN KHÁCH HÀNG & ĐƠN HÀNG").Bold().FontSize(9.5f).FontColor(PdfTeal);
                            b.Item().PaddingTop(3).Text($"Khách hàng: {order.CustomerName}").SemiBold();
                            b.Item().Text($"Điện thoại: {order.Phone}");
                            b.Item().Text($"Mã hợp đồng: {order.Code} ({OrderStatusLabel(order.Status)})");
                        });
                        r.RelativeItem().Border(0.75f).BorderColor(PdfBorder).Padding(8).Column(b =>
                        {
                            b.Item().Text("THÔNG TIN NGƯỜI NHẬN & VẬN CHUYỂN").Bold().FontSize(9.5f).FontColor(PdfTeal);
                            b.Item().PaddingTop(3).Text($"Người nhận: {recipientName}").SemiBold();
                            b.Item().Text($"SĐT người nhận: {recipientPhone}");
                            b.Item().Text($"Địa điểm giao: {deliveryAddress}");
                            if (!string.IsNullOrWhiteSpace(delivery?.TransporterName) || !string.IsNullOrWhiteSpace(delivery?.PlateNo))
                                b.Item().Text($"Vận tải: {delivery?.TransporterName ?? "—"} · BS: {delivery?.PlateNo ?? "—"}");
                        });
                    });

                    // Thông tin xe bàn giao
                    col.Item().Text("1. CHI TIẾT PHƯƠNG TIỆN BÀN GIAO").Bold().FontSize(10.5f).FontColor(PdfTeal);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(32);
                            c.RelativeColumn(2.4f);
                            c.RelativeColumn(2);
                            c.RelativeColumn(1.5f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "STT");
                            HeaderCell(h.Cell(), "Dòng xe / Sản phẩm");
                            HeaderCell(h.Cell(), "Số khung / Serial (VIN)");
                            HeaderCell(h.Cell(), "Trạng thái giao");
                        });
                        DataCell(t.Cell(), "1");
                        DataCell(t.Cell(), order.Model, bold: true);
                        DataCell(t.Cell(), vin, bold: true);
                        DataCell(t.Cell(), delivery is not null ? DeliveryStatusLabel(delivery.Status) : OrderStatusLabel(order.Status));
                    });

                    // Tình trạng thanh toán
                    col.Item().Text("2. TÌNH TRẠNG THANH TOÁN & HÓA ĐƠN").Bold().FontSize(10.5f).FontColor(PdfTeal);
                    col.Item().Background(PdfTealSoft).Border(0.75f).BorderColor(PdfBorder).Padding(8).Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(2.5f);
                            c.RelativeColumn(2.5f);
                        });
                        SummaryRow(t, "Tổng giá trị hợp đồng:", FormatVnd(order.NetPrice));
                        SummaryRow(t, "Số tiền đã thanh toán:", FormatVnd(order.Paid));
                        SummaryRow(t, "Số tiền còn phải thu:", FormatVnd(remaining), bold: true, highlight: remaining > 0);
                        SummaryRow(t, "Tình trạng thanh toán:", paymentStatusText, bold: true);
                        SummaryRow(t, "Hóa đơn GTGT:", invoice?.InvoiceNo ?? "Chưa phát hành");
                    });

                    // Checklist bàn giao
                    col.Item().Text("3. KIỂM TRA BÀN GIAO & HỒ SƠ KÈM THEO").Bold().FontSize(10.5f).FontColor(PdfTeal);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(32);
                            c.RelativeColumn(3.5f);
                            c.RelativeColumn(1.5f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "STT");
                            HeaderCell(h.Cell(), "Hạng mục bàn giao");
                            HeaderCell(h.Cell(), "Xác nhận");
                        });
                        var checks = new[]
                        {
                            "Ngoại thất, nội thất, sơn xe & kiểm tra kỹ thuật xuất xưởng (PDI)",
                            "02 chìa khóa xe, bộ đồ nghề tiêu chuẩn, lốp dự phòng / bộ sạc (nếu có)",
                            "Sổ bảo hành chính hãng & Sách hướng dẫn sử dụng",
                            "Hóa đơn GTGT, Phiếu kiểm tra chất lượng xuất xưởng & Hồ sơ đăng ký xe"
                        };
                        for (int i = 0; i < checks.Length; i++)
                        {
                            DataCell(t.Cell(), (i + 1).ToString());
                            DataCell(t.Cell(), checks[i]);
                            DataCell(t.Cell(), "[  ] Đạt   [  ] Ghi chú");
                        }
                    });

                    if (!string.IsNullOrWhiteSpace(delivery?.HandoverNote) || !string.IsNullOrWhiteSpace(delivery?.Remark))
                    {
                        col.Item().Border(0.5f).BorderColor(PdfBorder).Padding(7)
                            .Text($"Ghi chú bàn giao: {delivery?.HandoverNote ?? delivery?.Remark}").FontSize(9.5f);
                    }

                    // Khung ký Giao / Nhận
                    col.Item().PaddingTop(14).Row(r =>
                    {
                        r.Spacing(24);
                        SignatureBox(r.RelativeItem(), "BÊN GIAO (ĐẠI DIỆN SHOWROOM / KHO)", "(Ký, đóng dấu và ghi rõ họ tên)", orgName);
                        SignatureBox(r.RelativeItem(), "BÊN NHẬN (KHÁCH HÀNG / NGƯỜI NHẬN XE)", "(Ký, ghi rõ họ tên và thời gian nhận)", recipientName);
                    });
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8.5f).FontColor(PdfMuted));
                    t.Span($"MiniSales · Lệnh giao {doNo} · Hợp đồng {order.Code} · Trang ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();

        return (pdfBytes, $"phieu-giao-xe-{order.Code}.pdf");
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

        var totalRevenue = orders.Where(o => o.Status != SalesStatus.Cancelled).Sum(o => o.NetPrice);
        var totalPaid = orders.Where(o => o.Status != SalesStatus.Cancelled).Sum(o => o.Paid);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(r =>
                    {
                        r.RelativeItem().Column(left =>
                        {
                            left.Item().Text(orgName.ToUpperInvariant()).Bold().FontSize(12).FontColor(PdfTeal);
                            left.Item().Text($"Báo cáo Bán hàng • Hợp đồng: {orders.Count} • Đơn đại lý: {dealerOrdersCount} • Lệnh giao xe: {deliveryCount}")
                                .FontSize(9).FontColor(PdfMuted);
                        });
                        r.ConstantItem(200).AlignRight().Column(right =>
                        {
                            right.Item().Text($"Tổng doanh số: {FormatVnd(totalRevenue)}").Bold().FontSize(10).FontColor(PdfTeal);
                            right.Item().Text($"Đã thu: {FormatVnd(totalPaid)}").FontSize(9);
                            right.Item().Text($"Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8.5f).FontColor(PdfMuted);
                        });
                    });
                    col.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor(PdfTeal);
                    col.Item().PaddingTop(10).AlignCenter().Text("BÁO CÁO TỔNG HỢP BÁN XE & ĐƠN HÀNG ĐẠI LÝ").Bold().FontSize(13.5f).FontColor(PdfTeal);
                });

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(10);
                    col.Item().Text($"DANH SÁCH HỢP ĐỒNG BÁN XE GẦN NHẤT ({orders.Count})").Bold().FontSize(10.5f).FontColor(PdfTeal);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(1.8f);
                            c.RelativeColumn(1.6f);
                            c.RelativeColumn(1.3f);
                            c.RelativeColumn(1.2f);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Mã HĐ");
                            HeaderCell(h.Cell(), "Khách hàng");
                            HeaderCell(h.Cell(), "Dòng xe");
                            HeaderCell(h.Cell(), "Giá trị ròng", right: true);
                            HeaderCell(h.Cell(), "Trạng thái");
                        });

                        if (orders.Count == 0)
                        {
                            t.Cell().ColumnSpan(5).Border(0.5f).BorderColor(PdfBorder).Padding(8)
                                .Text("Chưa có hợp đồng bán xe.").Italic().FontColor(PdfMuted);
                        }
                        else
                        {
                            foreach (var o in orders.Take(18))
                            {
                                DataCell(t.Cell(), o.Code, bold: true);
                                DataCell(t.Cell(), o.CustomerName);
                                DataCell(t.Cell(), o.Model);
                                DataCell(t.Cell(), FormatVnd(o.NetPrice), right: true);
                                DataCell(t.Cell(), OrderStatusLabel(o.Status));
                            }
                        }
                    });
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8.5f).FontColor(PdfMuted));
                    t.Span($"MiniSales · Báo cáo Bán hàng · In lúc {DateTime.Now:dd/MM/yyyy HH:mm} · Trang ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static void HeaderCell(IContainer cell, string text, bool right = false)
    {
        var c = cell.Background(PdfTeal).Border(0.5f).BorderColor(PdfTeal).Padding(6);
        if (right) c = c.AlignRight();
        c.Text(text).Bold().FontSize(9).FontColor(Colors.White);
    }

    private static void DataCell(IContainer cell, string text, bool right = false, bool bold = false)
    {
        var c = cell.Border(0.5f).BorderColor(PdfBorder).Padding(6);
        if (right) c = c.AlignRight();
        var t = c.Text(text).FontSize(9.5f);
        if (bold) t.SemiBold();
    }

    private static void SummaryRow(TableDescriptor t, string label, string value, bool bold = false, bool highlight = false)
    {
        t.Cell().PaddingVertical(2).Text(label).FontSize(9.5f);
        var valCell = t.Cell().PaddingVertical(2).AlignRight().Text(value).FontSize(9.5f);
        if (bold) valCell.Bold();
        if (highlight) valCell.FontColor(Colors.Red.Darken2);
    }

    private static void SignatureBox(IContainer box, string title, string subtitle, string nameHint)
    {
        box.Border(0.75f).BorderColor(PdfBorder).Padding(10).Column(c =>
        {
            c.Item().AlignCenter().Text(title).Bold().FontSize(9.5f).FontColor(PdfTeal);
            c.Item().AlignCenter().Text(subtitle).Italic().FontSize(8.5f).FontColor(PdfMuted);
            c.Item().Height(48);
            c.Item().AlignCenter().Text(nameHint).SemiBold().FontSize(9.5f);
        });
    }

    private static string FormatVnd(decimal amount) => $"{amount:#,##0} đ";

    private static string OrderStatusLabel(SalesStatus st) => st switch
    {
        SalesStatus.Draft => "Nháp / Chờ cọc",
        SalesStatus.Signed => "Đã ký HĐ",
        SalesStatus.Deposited => "Đã đặt cọc",
        SalesStatus.Paid => "Thanh toán đủ",
        SalesStatus.Delivered => "Đã bàn giao",
        SalesStatus.Closed => "Đã đóng hồ sơ",
        SalesStatus.Cancelled => "Đã hủy",
        _ => st.ToString()
    };

    private static string DeliveryStatusLabel(DeliveryOrderStatus st) => st switch
    {
        DeliveryOrderStatus.Pending => "Chờ duyệt xuất kho",
        DeliveryOrderStatus.Approved => "Đã duyệt xuất kho",
        DeliveryOrderStatus.InTransit => "Đang vận chuyển",
        DeliveryOrderStatus.Delivered => "Đã bàn giao",
        DeliveryOrderStatus.Cancelled => "Đã hủy",
        _ => st.ToString()
    };

    private static string DealerStatusLabel(DealerOrderStatus st) => st switch
    {
        DealerOrderStatus.Pending => "Chờ duyệt C1",
        DealerOrderStatus.Approved1 => "Đã duyệt C1",
        DealerOrderStatus.Approved2 => "Chốt duyệt C2",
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
            ("Báo giá -> Hợp đồng (%)", $"{r.Funnel.QuoteToOrderRate:N1}%")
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

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportSalesBiPdfAsync(string? dealer = null, CancellationToken ct = default)
    {
        var r = await biReport.GetSalesBiReportAsync(dealer, null, null, ct);
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(26);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text("MINISALES BI ANALYTICS").Bold().FontSize(12).FontColor(PdfTeal);
                            left.Item().Text("Báo cáo Quản trị Doanh thu, Biên Lợi nhuận, Phễu & Tuổi nợ").FontSize(9).FontColor(PdfMuted);
                        });
                        row.ConstantItem(200).AlignRight().Column(right =>
                        {
                            right.Item().Text($"Doanh thu thực nhận: {FormatVnd(r.Summary.NetRevenue)}").Bold().FontSize(9.5f).FontColor(PdfTeal);
                            right.Item().Text($"Biên lợi nhuận gộp: {r.Summary.GrossMarginPercent:N2}%").FontSize(9);
                            right.Item().Text($"Ngày in: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8.5f).FontColor(PdfMuted);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(PdfTeal);
                    col.Item().PaddingTop(8).AlignCenter().Text("BÁO CÁO PHÂN TÍCH KINH DOANH & BIÊN LỢI NHUẬN (BI)").Bold().FontSize(13).FontColor(PdfTeal);
                });

                page.Content().PaddingTop(10).Column(col =>
                {
                    col.Spacing(10);
                    col.Item().Text("1. PHỄU CHUYỂN ĐỔI & DOANH THU THEO ĐẠI LÝ").Bold().FontSize(10).FontColor(PdfTeal);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(2.4f);
                            c.RelativeColumn(1);
                            c.RelativeColumn(1.8f);
                            c.RelativeColumn(1.8f);
                            c.RelativeColumn(1);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Mã ĐL");
                            HeaderCell(h.Cell(), "Đại lý / Kênh");
                            HeaderCell(h.Cell(), "Đơn", right: true);
                            HeaderCell(h.Cell(), "Doanh thu", right: true);
                            HeaderCell(h.Cell(), "Lãi gộp", right: true);
                            HeaderCell(h.Cell(), "Biên %", right: true);
                        });
                        foreach (var d in r.ByDealer.Take(10))
                        {
                            DataCell(t.Cell(), d.DealerCode, bold: true);
                            DataCell(t.Cell(), d.DealerName);
                            DataCell(t.Cell(), d.OrdersCount.ToString(), right: true);
                            DataCell(t.Cell(), FormatVnd(d.NetRevenue), right: true);
                            DataCell(t.Cell(), FormatVnd(d.GrossProfit), right: true);
                            DataCell(t.Cell(), $"{d.GrossMarginPercent:N1}%", right: true);
                        }
                    });

                    col.Item().Text($"2. TUỔI NỢ PHẢI THU (AR: {FormatVnd(r.Summary.TotalOutstandingAr)})").Bold().FontSize(10).FontColor(PdfTeal);
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.4f);
                            c.RelativeColumn(2.2f);
                            c.RelativeColumn(1.6f);
                            c.RelativeColumn(1.6f);
                            c.RelativeColumn(1);
                        });
                        t.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Mã HĐ");
                            HeaderCell(h.Cell(), "Khách hàng");
                            HeaderCell(h.Cell(), "Dòng xe");
                            HeaderCell(h.Cell(), "Còn nợ", right: true);
                            HeaderCell(h.Cell(), "Tuổi nợ", right: true);
                        });
                        foreach (var a in r.ArItems.Take(10))
                        {
                            DataCell(t.Cell(), a.OrderCode, bold: true);
                            DataCell(t.Cell(), a.CustomerName);
                            DataCell(t.Cell(), a.Model);
                            DataCell(t.Cell(), FormatVnd(a.Outstanding), right: true);
                            DataCell(t.Cell(), $"{a.AgingDays} ngày", right: true);
                        }
                    });
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8.5f).FontColor(PdfMuted));
                    t.Span($"MiniSales BI · In lúc {DateTime.Now:dd/MM/yyyy HH:mm} · Trang ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    // ===== Master Data Exports =====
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
        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.5f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(r =>
                    {
                        r.RelativeItem().Text(title).Bold().FontSize(12).FontColor(PdfTeal);
                        r.ConstantItem(180).AlignRight().Text($"Tổng: {rows.Count} bản ghi · {DateTime.Now:dd/MM/yyyy}").FontSize(8.5f).FontColor(PdfMuted);
                    });
                    col.Item().PaddingTop(5).LineHorizontal(1.2f).LineColor(PdfTeal);
                });

                page.Content().PaddingTop(8).Table(t =>
                {
                    t.ColumnsDefinition(c =>
                    {
                        for (int i = 0; i < headers.Length; i++) c.RelativeColumn();
                    });
                    t.Header(h =>
                    {
                        foreach (var hd in headers) HeaderCell(h.Cell(), hd);
                    });
                    foreach (var r in rows.Take(60))
                    {
                        foreach (var cell in r) DataCell(t.Cell(), cell);
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(8f).FontColor(PdfMuted));
                    t.Span($"MiniSales Master Data ({resource}) · Trang ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();
        return (bytes, $"minisales-master-{resource}.pdf");
    }
}
