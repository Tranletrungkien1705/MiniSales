using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;

namespace MiniSales.Services;

public record CreateOrderItemDto(string SkuType, string Model, string? SpecCode, string? ColorCode, string? Vin, int Quantity = 1, decimal UnitPrice = 0m, decimal DiscountAmount = 0m, decimal VatRate = 10m, string? Note = null);
public record CreateOrderDto(string CustomerName, string Phone, string? Vin, string Model, string? DealerCode, decimal ListPrice, decimal Discount, string? Channel = null, string? SalesConsultant = null, decimal VatRate = 10m, string? PromoCode = null, List<CreateOrderItemDto>? Items = null);
public record PayDto(decimal Amount, string? RefNo, string? MethodCode = null, string? Notes = null);
public record CancelOrderDto(string? Reason, decimal ForfeitFee = 0m);
public record ReturnOrderDto(string Reason, decimal RestockingFee = 0m);
public record CreateBankLoanDto(string OrderCode, string BankCode, decimal LoanAmount, int TenorMonths = 60, decimal InterestRate = 7.9m, string? Note = null);
public record BankLoanTransitionDto(string Status, string? GuaranteeNo = null, string? RejectReason = null, string? Note = null);
public record RefundActionDto(string Action, string? MethodCode = null, string? BankAccountNo = null);
public record InvoiceNd70Dto(string ActionType, string Reason, decimal AdjustAmount = 0m, string? MinuteNo = null, string? NewCustomerName = null, string? NewTaxCode = null, string? NewAddress = null);
public record AssignVinDto(string Vin);
public record CreateLeadDto(string CustomerName, string Phone, string? Email, string InterestedModel, string? DealerCode, string? Source, string? SalesConsultant, string? Note);
public record LostLeadDto(string ReasonCode, string? Note);
public record CreateQuotationItemDto(string Model, string? SpecCode, string? ColorCode, int Quantity, decimal UnitPrice, decimal DiscountAmount, decimal PromoAmount, string? Note);
public record CreateQuotationDto(string? LeadCode, string CustomerName, string Phone, string Model, string? SpecCode, string? ColorCode, string? DealerCode, decimal ListPrice, decimal Discount, decimal PromoAmount, string? Note, string? SalesConsultant = null, List<CreateQuotationItemDto>? Items = null);
public record RejectQuotationDto(string Reason);
public record ConvertQuoteDto(string? Vin, string? Channel = null, bool CreateContractFirst = false);
public record CreateContractDto(string? QuoteNo, string CustomerName, string Phone, string? TaxCode, string? DealerCode, string Model, string? SpecCode, string? ColorCode, decimal ListPrice, decimal Discount, decimal DepositRequired, string? SalesConsultant, string? Note);
public record IssueInvoiceItemDto(string ItemName, string Unit, decimal Quantity, decimal UnitPrice, decimal VatRate);
public record IssueInvoiceDto(string? TaxCode, string? Address, decimal VatRate = 10m, string? SeriesCode = null, List<IssueInvoiceItemDto>? Items = null);
public record CancelInvoiceDto(string Reason);

public interface ISalesService
{
    Task<object> CreateAsync(CreateOrderDto dto);
    Task<object> ListAsync(string? status, string? dealer, string? q = null, int page = 1, int pageSize = 500);
    Task<object?> DetailAsync(string code);
    Task<object?> SignOrderAsync(string code);
    Task<object?> AssignVinAsync(string code, string vin);
    Task<object?> PayAsync(string code, string kind, decimal amount, string? refNo, string? methodCode = null, string? notes = null);
    Task<object?> DeliverAsync(string code);
    Task<object?> CloseOrderAsync(string code);
    Task<object?> CancelAsync(string code, string? reason = null, decimal forfeitFee = 0m);
    Task<object?> RequestCancelAsync(string code, string reason, decimal forfeitFee = 0m);
    Task<object?> RequestReturnAsync(string code, string reason, decimal restockingFee = 0m);
    Task<object?> CompleteReturnAsync(string code, string? actor = null);
    Task<object> StatsAsync();

    // Bank Loans & Refund Vouchers
    Task<object> ListBankLoansAsync(string? status, string? q, int page = 1, int pageSize = 25);
    Task<object> CreateBankLoanAsync(CreateBankLoanDto dto);
    Task<object?> TransitionBankLoanAsync(string loanNo, BankLoanTransitionDto dto);
    Task<object> ListRefundVouchersAsync(string? status, string? q, int page = 1, int pageSize = 25);
    Task<object?> ActionRefundVoucherAsync(string voucherNo, RefundActionDto dto, string? actor = null);

    // SLA Automation Engine
    Task<object> ListSlaAlertsAsync(string? status, int page = 1, int pageSize = 25);
    Task<object> RunSlaSweepAsync();
    Task<object?> ResolveSlaAlertAsync(string alertCode);

    // Lead -> Qualified -> Quotation -> SalesContract -> SalesOrder
    Task<object> CreateLeadAsync(CreateLeadDto dto);
    Task<object> ListLeadsAsync(string? status, string? q, int page = 1, int pageSize = 300);
    Task<object?> ContactLeadAsync(string leadCode, string? note = null);
    Task<object?> QualifyLeadAsync(string leadCode, string? note = null);
    Task<object?> MarkLeadLostAsync(string leadCode, string reasonCode, string? note = null);
    Task<object?> ConvertLeadToQuoteAsync(string leadCode, decimal listPrice, decimal discount);

    Task<object> CreateQuotationAsync(CreateQuotationDto dto);
    Task<object> ListQuotationsAsync(string? status, string? q, int page = 1, int pageSize = 300);
    Task<object?> DetailQuotationAsync(string quoteNo);
    Task<object?> SubmitQuotationApprovalAsync(string quoteNo);
    Task<object?> ApproveQuotationAsync(string quoteNo, string? approver = null);
    Task<object?> RejectQuotationAsync(string quoteNo, string reason, string? approver = null);
    Task<object?> SendQuotationAsync(string quoteNo);
    Task<object?> AcceptQuotationAsync(string quoteNo);
    Task<object?> ConvertQuotationToOrderAsync(string quoteNo, ConvertQuoteDto? dto);

    // SalesContracts
    Task<object> ListContractsAsync(string? status, string? q, int page = 1, int pageSize = 300);
    Task<object> CreateContractAsync(CreateContractDto dto);
    Task<object?> SignContractAsync(string contractNo, string? approver = null);
    Task<object?> ConvertContractToOrderAsync(string contractNo, ConvertQuoteDto? dto);

    // Invoices & TT78 / NĐ 70/2025
    Task<object> ListInvoicesAsync(string? status = null, string? q = null, int page = 1, int pageSize = 300);
    Task<object?> IssueInvoiceAsync(string orderCode, IssueInvoiceDto? dto);
    Task<string?> GetInvoiceXmlAsync(string invoiceNo);
    Task<object?> ValidateTt78Async(string invoiceNo);
    Task<object?> SendHiloAsync(string invoiceNo);
    Task<object?> CancelInvoiceAsync(string invoiceNo, string reason);
    Task<object?> HandleInvoiceNd70Async(string invoiceNo, InvoiceNd70Dto dto);

    // Audit Logs
    Task<object> ListAuditLogsAsync(string? entityType, string? entityCode, int page = 1, int pageSize = 50);
}

public sealed class SalesService(AppDbContext db, ITenantContext tenant) : ISalesService
{
    private Guid Org => tenant.OrgId;

    private void AddAudit(string entityType, string entityCode, string action, string? fromStatus, string? toStatus, string? actor, string? detail)
    {
        db.AuditLogs.Add(new AuditLog
        {
            OrgId = Org,
            EntityType = entityType,
            EntityCode = entityCode,
            Action = action,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            Actor = string.IsNullOrWhiteSpace(actor) ? "system" : actor,
            Detail = detail,
            CreatedAt = DateTime.Now
        });
    }

    private async Task EnsureVinAvailableAsync(string? vin, string? currentOrderCode = null)
    {
        if (string.IsNullOrWhiteSpace(vin)) return;
        var normVin = vin.Trim().ToUpperInvariant();
        var conflict = await db.Orders.AnyAsync(o =>
            o.OrgId == Org &&
            o.Vin == normVin &&
            o.Code != currentOrderCode &&
            o.Status != SalesStatus.Cancelled &&
            o.Status != SalesStatus.Returned);
        if (conflict)
            throw new InvalidOperationException($"Số khung VIN '{normVin}' đang được gắn với một hợp đồng hiệu lực khác.");

        var masterVin = await db.MasterVinUnits.FirstOrDefaultAsync(v => v.OrgId == Org && v.Vin == normVin);
        if (masterVin is not null && masterVin.UnitStatus == "Sold")
            throw new InvalidOperationException($"Số khung VIN '{normVin}' đã xuất bán trước đó.");
        if (masterVin is not null && !string.IsNullOrWhiteSpace(masterVin.ReservedOrderCode) && masterVin.ReservedOrderCode != currentOrderCode && masterVin.UnitStatus is "Reserved" or "InDelivery")
            throw new InvalidOperationException($"Số khung VIN '{normVin}' đang được giữ cho đơn {masterVin.ReservedOrderCode}.");
    }

    /// <summary>Nhả mọi xe đang giữ cho đơn này; xe đã chuyển sang đơn khác thì để nguyên.</summary>
    private async Task ReleaseVinsAsync(SalesOrder o)
    {
        var units = await db.MasterVinUnits.Where(v => v.OrgId == Org && (v.ReservedOrderCode == o.Code || (v.Vin == o.Vin && (v.ReservedOrderCode == null || v.ReservedOrderCode == "")))).ToListAsync();
        foreach (var v in units) { v.UnitStatus = "Available"; v.ReservedOrderCode = null; }
    }

    private async Task UpdateMasterVinStatusAsync(string? vin, string status, string? orderCode)
    {
        if (string.IsNullOrWhiteSpace(vin)) return;
        var normVin = vin.Trim().ToUpperInvariant();
        var masterVin = await db.MasterVinUnits.FirstOrDefaultAsync(v => v.OrgId == Org && v.Vin == normVin);
        if (masterVin is not null)
        {
            masterVin.UnitStatus = status;
            masterVin.ReservedOrderCode = status == "Available" ? null : orderCode;
        }
    }

    public async Task<object> CreateAsync(CreateOrderDto dto)
    {
        if (dto.ListPrice <= 0 && (dto.Items is null || dto.Items.Count == 0))
            throw new InvalidOperationException("ListPrice phải > 0.");
        if (dto.Discount < 0 || (dto.ListPrice > 0 && dto.Discount > dto.ListPrice))
            throw new InvalidOperationException("Discount không hợp lệ.");

        var channel = string.IsNullOrWhiteSpace(dto.Channel) ? "Showroom" : dto.Channel.Trim();
        var items = new List<SalesOrderItem>();
        decimal listTotal = dto.ListPrice;
        decimal discTotal = dto.Discount;

        if (dto.Items is { Count: > 0 })
        {
            listTotal = 0m;
            discTotal = 0m;
            foreach (var line in dto.Items)
            {
                if (string.IsNullOrWhiteSpace(line.Model) || line.Quantity <= 0)
                    throw new InvalidOperationException("Dòng sản phẩm trên đơn hàng phải có Tên và Số lượng > 0.");
                if (line.UnitPrice < 0 || line.DiscountAmount < 0 || line.DiscountAmount > line.UnitPrice * line.Quantity)
                    throw new InvalidOperationException($"Đơn giá hoặc giảm giá của dòng {line.Model} không hợp lệ.");
                var lineVin = line.Vin?.Trim().ToUpperInvariant();
                if (!string.IsNullOrWhiteSpace(lineVin) && (line.Quantity > 1 || items.Any(i => i.Vin == lineVin)))
                    throw new InvalidOperationException($"Số khung VIN '{lineVin}' chỉ gắn được với một xe.");
                await EnsureVinAvailableAsync(lineVin);
                var gross = line.UnitPrice * line.Quantity;
                var lineDisc = Math.Max(0m, line.DiscountAmount);
                listTotal += gross;
                discTotal += lineDisc;
                items.Add(new SalesOrderItem
                {
                    SkuType = string.IsNullOrWhiteSpace(line.SkuType) ? "Vehicle" : line.SkuType.Trim(),
                    Model = line.Model.Trim(),
                    SpecCode = line.SpecCode?.Trim(),
                    ColorCode = line.ColorCode?.Trim(),
                    Vin = lineVin,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice,
                    DiscountAmount = lineDisc,
                    VatRate = line.VatRate > 0 ? line.VatRate : 10m,
                    LineTotal = Math.Max(0m, gross - lineDisc),
                    Note = line.Note?.Trim()
                });
            }
        }

        if (listTotal <= 0) throw new InvalidOperationException("Tổng giá niêm yết phải > 0.");
        var normVin = dto.Vin?.Trim().ToUpperInvariant() ?? items.FirstOrDefault(i => !string.IsNullOrWhiteSpace(i.Vin))?.Vin;
        await EnsureVinAvailableAsync(normVin);

        decimal promoDisc = 0m;
        string? appliedPromo = null;
        if (!string.IsNullOrWhiteSpace(dto.PromoCode))
        {
            var pCode = dto.PromoCode.Trim().ToUpperInvariant();
            var promo = await db.MasterPromotions.FirstOrDefaultAsync(p => p.OrgId == Org && p.PromoCode == pCode && p.IsActive);
            if (promo is null) throw new InvalidOperationException($"Mã khuyến mãi '{pCode}' không tồn tại hoặc đã ngừng áp dụng.");
            if (promo.ValidFrom.Date > DateTime.Today || promo.ValidTo.Date < DateTime.Today)
                throw new InvalidOperationException($"Chương trình '{pCode}' chỉ áp dụng từ {promo.ValidFrom:dd/MM/yyyy} đến {promo.ValidTo:dd/MM/yyyy}.");
            if (promo.UsedRedemptions >= promo.MaxRedemptions || promo.UsedBudget >= promo.TotalBudget)
                throw new InvalidOperationException($"Chương trình '{pCode}' đã hết ngân sách hoặc lượt áp dụng.");
            promoDisc = promo.DiscountType == "Percentage"
                ? Math.Round(listTotal * (promo.DiscountValue / 100m), 0)
                : promo.DiscountValue;
            if (promo.MaxCapAmount > 0 && promoDisc > promo.MaxCapAmount) promoDisc = promo.MaxCapAmount;
            promoDisc = Math.Min(promoDisc, listTotal - discTotal);
            promo.UsedRedemptions += 1;
            promo.UsedBudget += promoDisc;
            appliedPromo = pCode;
        }

        decimal platformFee = channel switch
        {
            "TikTok" => Math.Round((listTotal - discTotal - promoDisc) * 0.025m, 0),
            "Shopee" => Math.Round((listTotal - discTotal - promoDisc) * 0.030m, 0),
            _ => 0m
        };

        var code = CodeGen.Next("SO");
        var net = Math.Max(0m, listTotal - discTotal - promoDisc);
        var o = new SalesOrder
        {
            OrgId = Org,
            Code = code,
            CustomerName = dto.CustomerName.Trim(),
            Phone = dto.Phone.Trim(),
            Vin = normVin,
            Model = string.IsNullOrWhiteSpace(dto.Model) ? (items.FirstOrDefault()?.Model ?? "") : dto.Model.Trim(),
            DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            Channel = channel,
            SalesConsultant = dto.SalesConsultant?.Trim(),
            VatRate = dto.VatRate > 0 ? dto.VatRate : 10m,
            ListPrice = listTotal,
            Discount = discTotal,
            AppliedPromoCode = appliedPromo,
            PromoDiscount = promoDisc,
            PlatformFee = platformFee,
            NetPrice = net,
            Status = SalesStatus.Draft,
            Items = items
        };
        if (o.Items.Count == 0)
        {
            o.Items.Add(new SalesOrderItem
            {
                SkuType = "Vehicle", Model = o.Model, Vin = normVin, Quantity = 1,
                UnitPrice = listTotal, DiscountAmount = discTotal + promoDisc, VatRate = o.VatRate, LineTotal = net
            });
        }
        db.Orders.Add(o);
        await UpdateMasterVinStatusAsync(normVin, "Reserved", code);
        foreach (var it in o.Items.Where(x => !string.IsNullOrWhiteSpace(x.Vin) && x.Vin != normVin))
            await UpdateMasterVinStatusAsync(it.Vin, "Reserved", code);
        AddAudit("SalesOrder", code, "Create", null, o.Status.ToString(), o.SalesConsultant, $"Tạo hợp đồng {o.Model} ({o.Items.Count} dòng) giá {o.NetPrice:N0} đ");
        await db.SaveChangesAsync();
        return new { o.Code, o.CustomerName, o.Model, o.NetPrice, o.AppliedPromoCode, o.PromoDiscount, itemCount = o.Items.Count, status = o.Status.ToString() };
    }

    public async Task<object> ListAsync(string? status, string? dealer, string? q = null, int page = 1, int pageSize = 500)
    {
        var query = db.Orders.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<SalesStatus>(status, true, out var st)) query = query.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer)) query = query.Where(x => x.DealerCode == dealer.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.Code, kw) || EF.Functions.ILike(x.CustomerName, kw) || EF.Functions.ILike(x.Model, kw) || (x.Vin != null && EF.Functions.ILike(x.Vin, kw)))
                : query.Where(x => EF.Functions.Like(x.Code, kw) || EF.Functions.Like(x.CustomerName, kw) || EF.Functions.Like(x.Model, kw) || (x.Vin != null && EF.Functions.Like(x.Vin, kw)));
        }
        var totalCount = await query.CountAsync();
        var size = Math.Clamp(pageSize, 1, 500);
        var pg = Math.Max(1, page);
        var items = await query.OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size).Select(x => new
        {
            x.Code, x.CustomerName, x.Phone, x.Vin, x.Model, x.DealerCode, x.Channel, x.SalesConsultant,
            x.ContractNo, x.QuotationNo, x.VatRate,
            x.ListPrice, x.Discount, x.NetPrice, x.Paid,
            outstanding = Math.Max(0m, x.NetPrice - x.Paid),
            status = x.Status.ToString(), x.CreatedAt, x.SignedAt, x.DeliveredAt, x.ClosedAt, x.CancelReason
        }).AsNoTracking().ToListAsync();
        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }

    private async Task<SalesOrder?> Get(string code)
    {
        code = code.Trim().ToUpperInvariant();
        return await db.Orders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
    }

    public async Task<object?> DetailAsync(string code)
    {
        var o = await Get(code);
        if (o is null) return null;
        var items = await db.OrderItems.AsNoTracking().Where(i => i.OrderId == o.Id).OrderBy(i => i.Id).ToListAsync();
        var pays = await db.Payments.AsNoTracking().Where(p => p.OrgId == Org && p.OrderId == o.Id).OrderBy(p => p.Id)
            .Select(p => new { p.Kind, p.MethodCode, p.Amount, p.RefNo, p.VerificationStatus, p.Notes, p.At }).ToListAsync();
        var inv = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(i => i.OrgId == Org && i.OrderId == o.Id && i.Status == InvoiceStatus.Issued);
        var dos = await db.DeliveryOrders.AsNoTracking().Where(d => d.OrgId == Org && d.OrderId == o.Id).OrderByDescending(d => d.Id)
            .Select(d => new { d.DeliveryOrderNo, status = d.Status.ToString(), d.CreatedAt, d.DeliveredAt }).ToListAsync();
        var loans = await db.BankLoans.AsNoTracking().Where(b => b.OrgId == Org && b.OrderId == o.Id).OrderByDescending(b => b.Id).ToListAsync();
        var refunds = await db.RefundVouchers.AsNoTracking().Where(r => r.OrgId == Org && r.OrderId == o.Id).OrderByDescending(r => r.Id).ToListAsync();
        var logs = await db.AuditLogs.Where(a => a.OrgId == Org && a.EntityType == "SalesOrder" && a.EntityCode == o.Code)
            .OrderByDescending(a => a.Id).Take(20)
            .Select(a => new { a.Action, a.FromStatus, a.ToStatus, a.Actor, a.Detail, a.CreatedAt }).ToListAsync();
        return new
        {
            o.Code, o.CustomerName, o.Phone, o.Vin, o.Model, o.DealerCode, o.Channel, o.SalesConsultant,
            o.ContractNo, o.QuotationNo, o.VatRate, o.ForfeitFee, o.RefundAmount, o.CancelReason,
            o.HasBankGuarantee, o.AppliedPromoCode, o.PromoDiscount, o.PlatformFee, o.FreightCost,
            o.ListPrice, o.Discount, o.NetPrice, o.Paid, outstanding = Math.Max(0m, o.NetPrice - o.Paid),
            status = o.Status.ToString(), o.CreatedAt, o.SignedAt, o.DeliveredAt, o.ClosedAt, o.CancelledAt,
            items,
            payments = pays,
            deliveryOrders = dos,
            bankLoans = loans,
            refundVouchers = refunds,
            auditLogs = logs,
            invoiceNo = inv?.InvoiceNo
        };
    }

    public async Task<object?> SignOrderAsync(string code)
    {
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status != SalesStatus.Draft)
            throw new InvalidOperationException($"Chỉ hợp đồng Nháp mới có thể ký xác nhận (hiện tại: {o.Status}).");
        var prev = o.Status.ToString();
        o.Status = SalesStatus.Signed;
        o.SignedAt = DateTime.Now;
        AddAudit("SalesOrder", o.Code, "Sign", prev, o.Status.ToString(), o.SalesConsultant, "Ký xác nhận hợp đồng");
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString(), o.SignedAt };
    }

    public async Task<object?> AssignVinAsync(string code, string vin)
    {
        if (string.IsNullOrWhiteSpace(vin)) throw new InvalidOperationException("Số khung VIN không được để trống.");
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status is SalesStatus.Delivered or SalesStatus.Closed or SalesStatus.Cancelled or SalesStatus.CancelRequested or SalesStatus.ReturnRequested or SalesStatus.Returned)
            throw new InvalidOperationException($"Hợp đồng ở trạng thái {o.Status} không thể thay đổi VIN.");
        if (await db.DeliveryOrders.AnyAsync(d => d.OrgId == Org && d.OrderId == o.Id && d.Status != DeliveryOrderStatus.Delivered && d.Status != DeliveryOrderStatus.Cancelled && d.Vin != vin.Trim().ToUpper()))
            throw new InvalidOperationException("Đơn đang có lệnh giao xe cho số khung cũ. Hủy lệnh giao trước khi đổi xe.");

        var normVin = vin.Trim().ToUpperInvariant();
        await EnsureVinAvailableAsync(normVin, o.Code);

        if (!string.IsNullOrWhiteSpace(o.Vin) && o.Vin != normVin)
            await UpdateMasterVinStatusAsync(o.Vin, "Available", null);

        var oldVin = o.Vin;
        o.Vin = normVin;
        await UpdateMasterVinStatusAsync(normVin, "Reserved", o.Code);
        AddAudit("SalesOrder", o.Code, "AssignVin", o.Status.ToString(), o.Status.ToString(), "logistics", $"Gán VIN {normVin} (trước: {oldVin ?? "trống"})");
        await db.SaveChangesAsync();
        return new { o.Code, o.Vin, status = o.Status.ToString() };
    }

    public async Task<object?> PayAsync(string code, string kind, decimal amount, string? refNo, string? methodCode = null, string? notes = null)
    {
        if (amount <= 0) throw new InvalidOperationException("Amount phải > 0.");
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status is SalesStatus.Closed or SalesStatus.Cancelled or SalesStatus.CancelRequested or SalesStatus.ReturnRequested or SalesStatus.Returned)
            throw new InvalidOperationException("Hợp đồng đã đóng.");
        if (o.Paid + amount > o.NetPrice)
            throw new InvalidOperationException($"Vượt số phải trả (còn {o.NetPrice - o.Paid:N0}).");

        var prev = o.Status.ToString();
        var payKind = kind == "Payment" ? "Payment" : "Deposit";
        db.Payments.Add(new Payment
        {
            OrgId = Org,
            OrderId = o.Id,
            Kind = payKind,
            MethodCode = string.IsNullOrWhiteSpace(methodCode) ? "BankTransfer" : methodCode.Trim(),
            Amount = amount,
            RefNo = refNo?.Trim(),
            VerificationStatus = "Verified",
            Notes = notes?.Trim()
        });
        o.Paid += amount;
        // Xe giao trước theo bảo lãnh ngân hàng: thu nốt tiền thì đơn vẫn là đã giao.
        if (o.Status != SalesStatus.Delivered) o.Status = o.Paid >= o.NetPrice ? SalesStatus.Paid : SalesStatus.Deposited;
        if (o.SignedAt is null) o.SignedAt = DateTime.Now;
        AddAudit("SalesOrder", o.Code, payKind, prev, o.Status.ToString(), "accountant", $"Thu {amount:N0} đ ({refNo ?? "N/A"})");
        await db.SaveChangesAsync();
        return new { o.Code, paid = o.Paid, outstanding = o.NetPrice - o.Paid, status = o.Status.ToString() };
    }

    public async Task<object?> DeliverAsync(string code)
    {
        var o = await Get(code);
        if (o is null) return null;
        // Đóng cửa sau giao xe trực tiếp: bắt buộc đi qua Lệnh giao xe (DeliveryOrder)
        throw new InvalidOperationException("Không thể bàn giao trực tiếp từ Hợp đồng — bắt buộc lập và hoàn tất Lệnh giao xe (DO).");
    }

    public async Task<object?> CloseOrderAsync(string code)
    {
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status != SalesStatus.Delivered)
            throw new InvalidOperationException($"Hợp đồng {o.Code} phải ở trạng thái Đã bàn giao (Delivered) trước khi Đóng hồ sơ (Closed).");
        if (o.Paid < o.NetPrice)
            throw new InvalidOperationException($"Hợp đồng {o.Code} còn phải thu {o.NetPrice - o.Paid:N0} đ — chưa thể đóng hồ sơ.");
        var hasInvoice = await db.Invoices.AnyAsync(i => i.OrgId == Org && i.OrderId == o.Id && i.Status == InvoiceStatus.Issued);
        if (!hasInvoice)
            throw new InvalidOperationException($"Hợp đồng {o.Code} chưa phát hành Hóa đơn GTGT — không thể đóng hồ sơ.");

        var prev = o.Status.ToString();
        o.Status = SalesStatus.Closed;
        o.ClosedAt = DateTime.Now;
        AddAudit("SalesOrder", o.Code, "Close", prev, o.Status.ToString(), "accountant", "Đối soát hoàn tất giao xe & hóa đơn GTGT");
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString(), o.ClosedAt };
    }

    public async Task<object?> CancelAsync(string code, string? reason = null, decimal forfeitFee = 0m)
    {
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status is SalesStatus.Delivered or SalesStatus.Closed or SalesStatus.ReturnRequested or SalesStatus.Returned)
            throw new InvalidOperationException("Đã giao / đóng hồ sơ — không thể hủy.");
        if (o.Status == SalesStatus.Cancelled)
            throw new InvalidOperationException("Hợp đồng đã bị hủy trước đó.");
        if (await db.RefundVouchers.AnyAsync(r => r.OrgId == Org && r.OrderId == o.Id && (r.Status == "Pending" || r.Status == "Approved")))
            throw new InvalidOperationException("Đơn đang có phiếu chi hoàn cọc chờ xử lý. Chi hoặc từ chối phiếu đó, không hủy trực tiếp để tránh hoàn tiền hai lần.");
        await CancelCoreAsync(o, reason, forfeitFee);
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString(), o.ForfeitFee, o.RefundAmount, o.CancelReason };
    }

    private async Task CancelCoreAsync(SalesOrder o, string? reason, decimal forfeitFee)
    {

        var prev = o.Status.ToString();
        var fee = Math.Max(0m, Math.Min(forfeitFee, o.Paid));
        var refund = Math.Max(0m, o.Paid - fee);

        if (o.Paid > 0 && refund > 0)
        {
            db.Payments.Add(new Payment
            {
                OrgId = Org,
                OrderId = o.Id,
                Kind = "Refund",
                MethodCode = "BankTransfer",
                Amount = refund,
                RefNo = CodeGen.Next("REF"),
                VerificationStatus = "Verified",
                Notes = $"Hoàn cọc hủy HĐ (phạt: {fee:N0} đ)"
            });
        }

        // Nhả VIN & hủy các DO đang mở
        await ReleaseVinsAsync(o);
        var openDos = await db.DeliveryOrders
            .Where(d => d.OrgId == Org && d.OrderId == o.Id &&
                (d.Status == DeliveryOrderStatus.Pending || d.Status == DeliveryOrderStatus.Approved ||
                 d.Status == DeliveryOrderStatus.InTransit || d.Status == DeliveryOrderStatus.Rescheduled))
            .ToListAsync();
        foreach (var d in openDos)
        {
            d.Status = DeliveryOrderStatus.Cancelled;
            d.CancelledAt = DateTime.Now;
            d.Remark = $"[Tự hủy theo HĐ {o.Code}]";
        }

        o.ForfeitFee = fee;
        o.RefundAmount = refund;
        o.CancelReason = string.IsNullOrWhiteSpace(reason) ? "Khách yêu cầu hủy hợp đồng" : reason.Trim();
        o.CancelledAt = DateTime.Now;
        o.Status = SalesStatus.Cancelled;
        AddAudit("SalesOrder", o.Code, "Cancel", prev, o.Status.ToString(), "manager", $"Hủy HĐ: {o.CancelReason}; Hoàn cọc: {refund:N0} đ");
    }

    public async Task<object?> RequestCancelAsync(string code, string reason, decimal forfeitFee = 0m)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Cần nhập lý do đề xuất hủy hợp đồng.");
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status is SalesStatus.Delivered or SalesStatus.Closed or SalesStatus.Cancelled or SalesStatus.Returned)
            throw new InvalidOperationException($"Hợp đồng ở trạng thái {o.Status} không thể đề xuất hủy.");

        var prev = o.Status.ToString();
        var fee = Math.Max(0m, Math.Min(forfeitFee, o.Paid));
        var refund = Math.Max(0m, o.Paid - fee);
        o.ForfeitFee = fee;
        o.RefundAmount = refund;
        o.CancelReason = reason.Trim();
        o.Status = SalesStatus.CancelRequested;

        var vNo = CodeGen.Next("PC");
        if (o.Paid > 0)
        {
            db.RefundVouchers.Add(new RefundVoucher
            {
                OrgId = Org, VoucherNo = vNo, OrderId = o.Id, OrderCode = o.Code,
                CustomerName = o.CustomerName, PaidTotal = o.Paid, ForfeitFee = fee,
                RefundAmount = refund, Reason = o.CancelReason, Status = "Pending"
            });
        }
        AddAudit("SalesOrder", o.Code, "RequestCancel", prev, o.Status.ToString(), "sales-mgr", $"Đề xuất hủy & lập phiếu chi {vNo} (hoàn {refund:N0} đ)");
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString(), voucherNo = o.Paid > 0 ? vNo : null, o.ForfeitFee, o.RefundAmount };
    }

    public async Task<object?> RequestReturnAsync(string code, string reason, decimal restockingFee = 0m)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Cần nhập lý do hoàn trả xe / hoàn COD.");
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status != SalesStatus.Delivered)
            throw new InvalidOperationException($"Chỉ đơn đã bàn giao (Delivered) mới được yêu cầu Hoàn trả (hiện tại: {o.Status}).");

        var prev = o.Status.ToString();
        var fee = Math.Max(0m, Math.Min(restockingFee, o.Paid));
        var refund = Math.Max(0m, o.Paid - fee);
        o.ForfeitFee = fee;
        o.RefundAmount = refund;
        o.CancelReason = reason.Trim();
        o.Status = SalesStatus.ReturnRequested;
        AddAudit("SalesOrder", o.Code, "RequestReturn", prev, o.Status.ToString(), "sales-mgr", $"Yêu cầu hoàn trả: {reason}");
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString(), o.ForfeitFee, o.RefundAmount };
    }

    public async Task<object?> CompleteReturnAsync(string code, string? actor = null)
    {
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status != SalesStatus.ReturnRequested)
            throw new InvalidOperationException($"Hợp đồng phải ở trạng thái ReturnRequested mới có thể chốt Hoàn kho.");

        var prev = o.Status.ToString();
        await ReleaseVinsAsync(o);
        if (o.Paid > 0 && o.RefundAmount > 0 && !await db.RefundVouchers.AnyAsync(r => r.OrgId == Org && r.OrderId == o.Id && r.Status != "Rejected"))
        {
            db.RefundVouchers.Add(new RefundVoucher
            {
                OrgId = Org, VoucherNo = CodeGen.Next("PC"), OrderId = o.Id, OrderCode = o.Code,
                CustomerName = o.CustomerName, PaidTotal = o.Paid, ForfeitFee = o.ForfeitFee,
                RefundAmount = o.RefundAmount, Reason = o.CancelReason ?? "Hoàn hàng", Status = "Approved",
                ApprovedBy = actor ?? "director@minisales.local", ApprovedAt = DateTime.Now
            });
        }
        o.Status = SalesStatus.Returned;
        AddAudit("SalesOrder", o.Code, "CompleteReturn", prev, o.Status.ToString(), actor ?? "logistics", "Đã nhập hoàn kho VIN & lập chứng từ hoàn tiền");
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString(), o.RefundAmount };
    }

    // ===== Bank Loan Profiles =====
    public async Task<object> ListBankLoansAsync(string? status, string? q, int page = 1, int pageSize = 25)
    {
        var query = db.BankLoans.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status.Trim());
        var list = await query.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            list = list.Where(x => x.LoanNo.Contains(t, StringComparison.OrdinalIgnoreCase) || x.OrderCode.Contains(t, StringComparison.OrdinalIgnoreCase) || x.CustomerName.Contains(t, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var sz = Math.Clamp(pageSize, 1, 200);
        var pg = Math.Max(1, page);
        var items = list.Skip((pg - 1) * sz).Take(sz).ToList();
        return new { items, totalCount = list.Count, page = pg, pageSize = sz, totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)sz)) };
    }

    public async Task<object> CreateBankLoanAsync(CreateBankLoanDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.OrderCode) || dto.LoanAmount <= 0)
            throw new InvalidOperationException("Cần Mã Hợp đồng và Số tiền vay > 0.");
        var order = await Get(dto.OrderCode);
        if (order is null) throw new InvalidOperationException($"Không tìm thấy hợp đồng '{dto.OrderCode}'.");
        if (order.Status is SalesStatus.Delivered or SalesStatus.Closed or SalesStatus.Cancelled or SalesStatus.CancelRequested or SalesStatus.ReturnRequested or SalesStatus.Returned)
            throw new InvalidOperationException($"Hợp đồng ở trạng thái {order.Status} không thể nộp hồ sơ vay.");
        if (dto.LoanAmount > order.NetPrice - order.Paid)
            throw new InvalidOperationException($"Số tiền vay vượt số còn phải trả ({order.NetPrice - order.Paid:N0} đ).");
        if (await db.BankLoans.AnyAsync(b => b.OrgId == Org && b.OrderId == order.Id && b.Status != "Rejected" && b.Status != "Disbursed"))
            throw new InvalidOperationException($"Hợp đồng {order.Code} đang có một hồ sơ vay chưa xong.");
        var bank = await db.MasterBankPartners.FirstOrDefaultAsync(b => b.OrgId == Org && b.BankCode == dto.BankCode.Trim().ToUpperInvariant());
        var loanNo = CodeGen.Next("LN");
        var ltv = order.NetPrice > 0 ? Math.Round(dto.LoanAmount * 100m / order.NetPrice, 1) : 75m;
        var loan = new BankLoanProfile
        {
            OrgId = Org, LoanNo = loanNo, OrderId = order.Id, OrderCode = order.Code,
            CustomerName = order.CustomerName, Phone = order.Phone,
            BankCode = bank?.BankCode ?? dto.BankCode.Trim().ToUpperInvariant(),
            BankName = bank?.BankName ?? dto.BankCode,
            LoanAmount = dto.LoanAmount, LtvPercent = ltv,
            TenorMonths = dto.TenorMonths > 0 ? dto.TenorMonths : 60,
            InterestRate = dto.InterestRate > 0 ? dto.InterestRate : (bank?.PreferentialRate ?? 7.9m),
            Status = "Submitted", Note = dto.Note?.Trim(), SubmittedAt = DateTime.Now
        };
        if (order.Status is SalesStatus.Signed or SalesStatus.Deposited)
            order.Status = SalesStatus.BankPending;
        db.BankLoans.Add(loan);
        AddAudit("BankLoan", loanNo, "Create", null, loan.Status, "sales", $"Nộp hồ sơ vay {loan.BankName} ({loan.LoanAmount:N0} đ) cho HĐ {order.Code}");
        await db.SaveChangesAsync();
        return loan;
    }

    public async Task<object?> TransitionBankLoanAsync(string loanNo, BankLoanTransitionDto dto)
    {
        var code = loanNo.Trim().ToUpperInvariant();
        var loan = await db.BankLoans.FirstOrDefaultAsync(x => x.OrgId == Org && x.LoanNo == code);
        if (loan is null) return null;
        var order = await db.Orders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == loan.OrderId);
        var prev = loan.Status;
        var next = dto.Status.Trim();
        if (loan.Status is "Disbursed" or "Rejected")
            throw new InvalidOperationException($"Hồ sơ vay {loan.LoanNo} đã {(loan.Status == "Disbursed" ? "giải ngân" : "bị từ chối")}, không đổi trạng thái được nữa.");
        if (next is "GuaranteeIssued" or "Disbursed" && order?.Status is SalesStatus.Cancelled or SalesStatus.CancelRequested or SalesStatus.ReturnRequested or SalesStatus.Returned)
            throw new InvalidOperationException($"Hợp đồng {loan.OrderCode} đã hủy hoặc hoàn trả, không thể bảo lãnh hay giải ngân.");

        if (next == "GuaranteeIssued")
        {
            loan.Status = "GuaranteeIssued";
            loan.GuaranteeNo = string.IsNullOrWhiteSpace(dto.GuaranteeNo) ? $"BL-{loan.BankCode}-{DateTime.Now:yyMMdd}" : dto.GuaranteeNo.Trim();
            loan.ApprovedAt = DateTime.Now;
            if (order != null) order.HasBankGuarantee = true;
        }
        else if (next == "Disbursed")
        {
            loan.Status = "Disbursed";
            loan.GuaranteeNo ??= $"BL-{loan.BankCode}-{DateTime.Now:yyMMdd}";
            loan.ApprovedAt ??= DateTime.Now;
            loan.DisbursedAt = DateTime.Now;
            if (order != null)
            {
                order.HasBankGuarantee = true;
                var payAmt = Math.Min(loan.LoanAmount, Math.Max(0m, order.NetPrice - order.Paid));
                if (payAmt > 0)
                {
                    db.Payments.Add(new Payment
                    {
                        OrgId = Org, OrderId = order.Id, Kind = "Payment", MethodCode = "BankLoan",
                        Amount = payAmt, RefNo = loan.LoanNo, VerificationStatus = "Verified",
                        Notes = $"Giải ngân từ {loan.BankName} ({loan.GuaranteeNo})"
                    });
                    order.Paid += payAmt;
                    if (order.Status is not (SalesStatus.Delivered or SalesStatus.Closed)) order.Status = order.Paid >= order.NetPrice ? SalesStatus.Paid : SalesStatus.Deposited;
                }
            }
        }
        else if (next == "Rejected")
        {
            if (string.IsNullOrWhiteSpace(dto.RejectReason)) throw new InvalidOperationException("Cần nhập lý do ngân hàng từ chối.");
            loan.Status = "Rejected";
            loan.RejectReason = dto.RejectReason.Trim();
            if (order != null)
            {
                if (order.Status is not (SalesStatus.Delivered or SalesStatus.Closed)) order.HasBankGuarantee = false;
                if (order.Status == SalesStatus.BankPending) order.Status = order.Paid > 0 ? SalesStatus.Deposited : SalesStatus.Signed;
            }
        }
        else if (next is "Submitted" or "Appraised")
        {
            loan.Status = next;
        }
        else throw new InvalidOperationException($"Trạng thái hồ sơ vay '{next}' không hợp lệ.");
        if (!string.IsNullOrWhiteSpace(dto.Note)) loan.Note = dto.Note.Trim();
        AddAudit("BankLoan", loan.LoanNo, "Transition", prev, loan.Status, "accountant", $"Cập nhật hồ sơ vay {loan.OrderCode} -> {loan.Status}");
        await db.SaveChangesAsync();
        return loan;
    }

    // ===== Refund Vouchers =====
    public async Task<object> ListRefundVouchersAsync(string? status, string? q, int page = 1, int pageSize = 25)
    {
        var query = db.RefundVouchers.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status.Trim());
        var list = await query.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            list = list.Where(x => x.VoucherNo.Contains(t, StringComparison.OrdinalIgnoreCase) || x.OrderCode.Contains(t, StringComparison.OrdinalIgnoreCase) || x.CustomerName.Contains(t, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var sz = Math.Clamp(pageSize, 1, 200);
        var pg = Math.Max(1, page);
        return new { items = list.Skip((pg - 1) * sz).Take(sz).ToList(), totalCount = list.Count, page = pg, pageSize = sz, totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)sz)) };
    }

    public async Task<object?> ActionRefundVoucherAsync(string voucherNo, RefundActionDto dto, string? actor = null)
    {
        var code = voucherNo.Trim().ToUpperInvariant();
        var rv = await db.RefundVouchers.FirstOrDefaultAsync(x => x.OrgId == Org && x.VoucherNo == code);
        if (rv is null) return null;
        var prev = rv.Status;
        var act = dto.Action.Trim();
        if (act is not ("Approve" or "Pay" or "Reject")) throw new InvalidOperationException($"Thao tác '{act}' không hợp lệ.");
        if (rv.Status is not ("Pending" or "Approved") || (act == "Approve" && rv.Status == "Approved"))
            throw new InvalidOperationException($"Phiếu chi {rv.VoucherNo} đang ở trạng thái {rv.Status}, không thực hiện lại được.");
        if (act == "Approve")
        {
            rv.Status = "Approved";
            rv.ApprovedBy = actor ?? "director@minisales.local";
            rv.ApprovedAt = DateTime.Now;
        }
        else if (act == "Pay")
        {
            rv.Status = "Paid";
            rv.PaidAt = DateTime.Now;
            rv.ApprovedAt ??= DateTime.Now;
            rv.ApprovedBy ??= actor ?? "ketoan@minisales.local";
            if (!string.IsNullOrWhiteSpace(dto.MethodCode)) rv.MethodCode = dto.MethodCode.Trim();
            if (!string.IsNullOrWhiteSpace(dto.BankAccountNo)) rv.BankAccountNo = dto.BankAccountNo.Trim();

            var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.Id == rv.OrderId);
            if (order is { Status: SalesStatus.Returned })
                db.Payments.Add(new Payment { OrgId = Org, OrderId = order.Id, Kind = "Refund", MethodCode = rv.MethodCode, Amount = rv.RefundAmount, RefNo = rv.VoucherNo, VerificationStatus = "Verified", Notes = $"Hoàn tiền trả xe theo phiếu {rv.VoucherNo}" });
            else if (order is { Status: SalesStatus.CancelRequested })
                await CancelCoreAsync(order, rv.Reason, rv.ForfeitFee);
        }
        else if (act == "Reject")
        {
            rv.Status = "Rejected";
            var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.Id == rv.OrderId);
            if (order is { Status: SalesStatus.CancelRequested })
                order.Status = order.Paid >= order.NetPrice ? SalesStatus.Paid : order.Paid > 0 ? SalesStatus.Deposited : SalesStatus.Signed;
        }
        AddAudit("RefundVoucher", rv.VoucherNo, act, prev, rv.Status, actor ?? "accountant", $"Phiếu chi hoàn {rv.RefundAmount:N0} đ cho HĐ {rv.OrderCode}");
        await db.SaveChangesAsync();
        return rv;
    }

    // ===== SLA Automation Engine =====
    public async Task<object> ListSlaAlertsAsync(string? status, int page = 1, int pageSize = 25)
    {
        var query = db.SlaAlerts.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status.Trim());
        var list = await query.AsNoTracking().OrderByDescending(x => x.Id).ToListAsync();
        var sz = Math.Clamp(pageSize, 1, 200);
        var pg = Math.Max(1, page);
        return new
        {
            items = list.Skip((pg - 1) * sz).Take(sz).ToList(),
            totalCount = list.Count,
            page = pg,
            pageSize = sz,
            totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)sz)),
            openCount = list.Count(a => a.Status == "Open")
        };
    }

    public async Task<object> RunSlaSweepAsync()
    {
        int created = 0, expiredQuotes = 0, releasedVins = 0;
        var today = DateTime.Today;
        var staleThreshold = DateTime.Now.AddHours(-72);

        // AUTO-01: Auto-expire quotes past ValidUntil
        var quotes = await db.Quotations.Where(q => q.OrgId == Org && (q.Status == QuotationStatus.Draft || q.Status == QuotationStatus.Sent) && q.ValidUntil < today).ToListAsync();
        foreach (var q in quotes)
        {
            q.Status = QuotationStatus.Expired;
            expiredQuotes++;
            var alertCode = $"SLA-QT-{q.QuoteNo}";
            if (!await db.SlaAlerts.AnyAsync(a => a.OrgId == Org && a.AlertCode == alertCode))
            {
                db.SlaAlerts.Add(new SlaAlert
                {
                    OrgId = Org, AlertCode = alertCode, RuleId = "AUTO-01", Severity = "Medium",
                    EntityType = "Quotation", EntityCode = q.QuoteNo, Title = $"Báo giá {q.QuoteNo} quá hạn hiệu lực",
                    Message = $"Tự động chuyển Expired quá ngày {q.ValidUntil:dd/MM/yyyy}.", AssignedTo = q.SalesConsultant, Status = "Open"
                });
                created++;
            }
        }

        // AUTO-02: Reserved VINs > 72h with 0 paid
        var reservedOrders = await db.Orders.Where(o => o.OrgId == Org && o.Vin != null && o.Paid <= 0 && o.Status == SalesStatus.Draft && o.CreatedAt < staleThreshold).ToListAsync();
        foreach (var o in reservedOrders)
        {
            await ReleaseVinsAsync(o);
            o.Vin = null;
            releasedVins++;
            var alertCode = $"SLA-VIN-{o.Code}";
            if (!await db.SlaAlerts.AnyAsync(a => a.OrgId == Org && a.AlertCode == alertCode))
            {
                db.SlaAlerts.Add(new SlaAlert
                {
                    OrgId = Org, AlertCode = alertCode, RuleId = "AUTO-02", Severity = "High",
                    EntityType = "SalesOrder", EntityCode = o.Code, Title = $"Nhả VIN tự động quá 72h chưa cọc ({o.Code})",
                    Message = "Đơn Draft quá 72 giờ không phát sinh phiếu thu cọc — đã tự động nhả VIN về kho Available.", AssignedTo = o.SalesConsultant, Status = "Open"
                });
                created++;
            }
        }

        // AUTO-04: Delivered orders without Issued Invoice
        var invoicedIds = (await db.Invoices.AsNoTracking().Where(i => i.OrgId == Org && i.Status == InvoiceStatus.Issued).Select(i => i.OrderId).ToListAsync()).ToHashSet();
        var uninvoicedDelivered = await db.Orders.AsNoTracking().Where(o => o.OrgId == Org && o.Status == SalesStatus.Delivered).ToListAsync();
        foreach (var o in uninvoicedDelivered.Where(x => !invoicedIds.Contains(x.Id)))
        {
            var alertCode = $"SLA-INV-{o.Code}";
            if (!await db.SlaAlerts.AnyAsync(a => a.OrgId == Org && a.AlertCode == alertCode))
            {
                db.SlaAlerts.Add(new SlaAlert
                {
                    OrgId = Org, AlertCode = alertCode, RuleId = "AUTO-08", Severity = "High",
                    EntityType = "SalesOrder", EntityCode = o.Code, Title = $"Đơn đã giao chưa xuất HĐĐT TT78 ({o.Code})",
                    Message = $"Khách hàng {o.CustomerName} đã nhận xe nhưng chưa phát hành Hóa đơn GTGT.", AssignedTo = "Kế toán thuế", Status = "Open"
                });
                created++;
            }
        }

        await db.SaveChangesAsync();
        return new { createdAlerts = created, expiredQuotes, releasedVins, ranAt = DateTime.Now };
    }

    public async Task<object?> ResolveSlaAlertAsync(string alertCode)
    {
        var code = alertCode.Trim().ToUpperInvariant();
        var al = await db.SlaAlerts.FirstOrDefaultAsync(x => x.OrgId == Org && x.AlertCode == code);
        if (al is null) return null;
        al.Status = "Resolved";
        al.ResolvedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return al;
    }

    public async Task<object> StatsAsync()
    {
        var q = db.Orders.AsNoTracking().Where(x => x.OrgId == Org);
        var confirmed = q.Where(x => x.Status != SalesStatus.Cancelled && x.Status != SalesStatus.Draft && x.Status != SalesStatus.Returned);
        var first = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var since = first.AddMonths(-11);
        var sold = await q.Where(x => (x.Status == SalesStatus.Delivered || x.Status == SalesStatus.Closed) && x.DeliveredAt >= since).Select(x => new { x.DeliveredAt, x.NetPrice }).ToListAsync();
        var months = Enumerable.Range(0, 12).Select(i => since.AddMonths(i)).Select(m =>
        {
            var rows = sold.Where(x => x.DeliveredAt!.Value.Year == m.Year && x.DeliveredAt.Value.Month == m.Month).ToList();
            return new { month = $"{m:yyyy-MM}", count = rows.Count, revenue = rows.Sum(x => x.NetPrice) };
        }).ToList();
        var byModel = await confirmed.GroupBy(x => x.Model)
            .Select(g => new { model = g.Key, count = g.Count(), revenue = g.Sum(x => (double)x.NetPrice) })
            .OrderByDescending(x => x.revenue)
            .ToListAsync();
        var activeOrderStatuses = new[] { SalesStatus.Draft, SalesStatus.Signed, SalesStatus.Deposited, SalesStatus.BankPending, SalesStatus.Paid };
        return new
        {
            total = await q.CountAsync(),
            draft = await q.CountAsync(x => x.Status == SalesStatus.Draft),
            signed = await q.CountAsync(x => x.Status == SalesStatus.Signed),
            deposited = await q.CountAsync(x => x.Status == SalesStatus.Deposited),
            paid = await q.CountAsync(x => x.Status == SalesStatus.Paid),
            delivered = await q.CountAsync(x => x.Status == SalesStatus.Delivered || x.Status == SalesStatus.Closed),
            closed = await q.CountAsync(x => x.Status == SalesStatus.Closed),
            revenueDelivered = (await q.Where(x => x.Status == SalesStatus.Delivered || x.Status == SalesStatus.Closed).Select(x => x.NetPrice).ToListAsync()).Sum(),
            revenueMonth = months[^1].revenue,
            deliveredMonth = months[^1].count,
            months,
            totalReceivable = (await q.Where(x => x.Status != SalesStatus.Cancelled && x.Status != SalesStatus.CancelRequested && x.Status != SalesStatus.ReturnRequested && x.Status != SalesStatus.Returned && x.Status != SalesStatus.Closed).Select(x => x.NetPrice - x.Paid).ToListAsync()).Sum(),
            leads = await db.Leads.CountAsync(x => x.OrgId == Org),
            leadsActive = await db.Leads.CountAsync(x => x.OrgId == Org && (x.Status == LeadStatus.New || x.Status == LeadStatus.Contacted || x.Status == LeadStatus.Qualified)),
            quotations = await db.Quotations.CountAsync(x => x.OrgId == Org),
            pendingQuoteApprovals = await db.Quotations.CountAsync(x => x.OrgId == Org && x.Status == QuotationStatus.PendingApproval),
            contracts = await db.Contracts.CountAsync(x => x.OrgId == Org),
            contractsPending = await db.Contracts.CountAsync(x => x.OrgId == Org && (x.Status == SalesContractStatus.Draft || x.Status == SalesContractStatus.Signed)),
            ordersAwaitingVin = await q.CountAsync(x => activeOrderStatuses.Contains(x.Status) && (x.Vin == null || x.Vin == "")),
            vinsAvailable = await db.MasterVinUnits.CountAsync(x => x.OrgId == Org && x.UnitStatus == "Available"),
            vinsPdiFailed = await db.MasterVinUnits.CountAsync(x => x.OrgId == Org && x.PdiStatus != "Passed"),
            doPending = await db.DeliveryOrders.CountAsync(x => x.OrgId == Org && (x.Status == DeliveryOrderStatus.Pending || x.Status == DeliveryOrderStatus.Approved || x.Status == DeliveryOrderStatus.InTransit)),
            bankLoansOpen = await db.BankLoans.CountAsync(x => x.OrgId == Org && x.Status != "Disbursed" && x.Status != "Rejected"),
            dealerCreditHold = await db.DealerOrders.CountAsync(x => x.OrgId == Org && (x.Status == DealerOrderStatus.Pending || x.Status == DealerOrderStatus.CreditHold || x.Status == DealerOrderStatus.Approved1)),
            openSlaAlerts = await db.SlaAlerts.CountAsync(x => x.OrgId == Org && x.Status == "Open"),
            invoices = await db.Invoices.CountAsync(x => x.OrgId == Org && x.Status == InvoiceStatus.Issued),
            byModel
        };
    }

    // ===== Lead =====
    public async Task<object> CreateLeadAsync(CreateLeadDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Phone))
            throw new InvalidOperationException("Cần tên khách hàng và số điện thoại.");
        var code = CodeGen.Next("LD");
        var l = new SalesLead
        {
            OrgId = Org, Code = code, CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone.Trim(),
            Email = dto.Email?.Trim(), InterestedModel = string.IsNullOrWhiteSpace(dto.InterestedModel) ? "Accent 1.5 AT" : dto.InterestedModel.Trim(),
            DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            Source = string.IsNullOrWhiteSpace(dto.Source) ? "Showroom" : dto.Source.Trim(),
            SalesConsultant = dto.SalesConsultant?.Trim(), Note = dto.Note?.Trim(), Status = LeadStatus.New
        };
        db.Leads.Add(l);
        AddAudit("SalesLead", code, "Create", null, l.Status.ToString(), l.SalesConsultant, $"Tiếp nhận Lead từ {l.Source}");
        await db.SaveChangesAsync();
        return new { l.Code, l.CustomerName, l.InterestedModel, status = l.Status.ToString() };
    }

    public async Task<object> ListLeadsAsync(string? status, string? q, int page = 1, int pageSize = 300)
    {
        var query = db.Leads.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<LeadStatus>(status, true, out var st)) query = query.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.Code, kw) || EF.Functions.ILike(x.CustomerName, kw) || EF.Functions.ILike(x.Phone, kw) || EF.Functions.ILike(x.InterestedModel, kw))
                : query.Where(x => EF.Functions.Like(x.Code, kw) || EF.Functions.Like(x.CustomerName, kw) || EF.Functions.Like(x.Phone, kw) || EF.Functions.Like(x.InterestedModel, kw));
        }
        var totalCount = await query.CountAsync();
        var size = Math.Clamp(pageSize, 1, 500);
        var pg = Math.Max(1, page);
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size).Select(x => new
        {
            x.Code, x.CustomerName, x.Phone, x.Email, x.InterestedModel, x.DealerCode, x.Source, x.SalesConsultant,
            status = x.Status.ToString(), x.LostReasonCode, x.Note, x.FirstContactedAt, x.QualifiedAt, x.CreatedAt
        }).ToListAsync();
        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }

    public async Task<object?> ContactLeadAsync(string leadCode, string? note = null)
    {
        var code = leadCode.Trim().ToUpperInvariant();
        var l = await db.Leads.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (l is null) return null;
        if (l.Status is LeadStatus.Converted or LeadStatus.Lost)
            throw new InvalidOperationException($"Lead {l.Code} đang ở trạng thái {l.Status} — không thể cập nhật liên hệ.");
        var prev = l.Status.ToString();
        l.Status = LeadStatus.Contacted;
        l.FirstContactedAt ??= DateTime.Now;
        if (!string.IsNullOrWhiteSpace(note)) l.Note = note.Trim();
        AddAudit("SalesLead", l.Code, "Contact", prev, l.Status.ToString(), l.SalesConsultant, note ?? "Đã liên hệ tư vấn");
        await db.SaveChangesAsync();
        return new { l.Code, status = l.Status.ToString(), l.FirstContactedAt };
    }

    public async Task<object?> QualifyLeadAsync(string leadCode, string? note = null)
    {
        var code = leadCode.Trim().ToUpperInvariant();
        var l = await db.Leads.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (l is null) return null;
        if (l.Status is LeadStatus.Converted or LeadStatus.Lost)
            throw new InvalidOperationException($"Lead {l.Code} đang ở trạng thái {l.Status} — không thể đánh giá đạt chuẩn.");
        var prev = l.Status.ToString();
        l.Status = LeadStatus.Qualified;
        l.FirstContactedAt ??= DateTime.Now;
        l.QualifiedAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(note)) l.Note = note.Trim();
        AddAudit("SalesLead", l.Code, "Qualify", prev, l.Status.ToString(), l.SalesConsultant, note ?? "Khách đủ điều kiện mua xe (Qualified)");
        await db.SaveChangesAsync();
        return new { l.Code, status = l.Status.ToString(), l.QualifiedAt };
    }

    public async Task<object?> MarkLeadLostAsync(string leadCode, string reasonCode, string? note = null)
    {
        if (string.IsNullOrWhiteSpace(reasonCode))
            throw new InvalidOperationException("Phải chọn mã lý do mất khách (LostReasonCode).");
        var code = leadCode.Trim().ToUpperInvariant();
        var l = await db.Leads.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (l is null) return null;
        if (l.Status == LeadStatus.Converted)
            throw new InvalidOperationException($"Lead {l.Code} đã chuyển hợp đồng — không thể đánh dấu Lost.");
        var prev = l.Status.ToString();
        l.Status = LeadStatus.Lost;
        l.LostReasonCode = reasonCode.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(note)) l.Note = note.Trim();
        AddAudit("SalesLead", l.Code, "Lost", prev, l.Status.ToString(), l.SalesConsultant, $"{l.LostReasonCode}: {note}");
        await db.SaveChangesAsync();
        return new { l.Code, status = l.Status.ToString(), l.LostReasonCode };
    }

    public async Task<object?> ConvertLeadToQuoteAsync(string leadCode, decimal listPrice, decimal discount)
    {
        var code = leadCode.Trim().ToUpperInvariant();
        var l = await db.Leads.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (l is null) return null;
        if (l.Status is LeadStatus.Converted or LeadStatus.Lost)
            throw new InvalidOperationException($"Lead {l.Code} đang ở trạng thái {l.Status} — không thể lập báo giá.");
        if (listPrice <= 0) throw new InvalidOperationException("Giá niêm yết phải > 0.");

        var disc = Math.Max(0, discount);
        if (disc >= listPrice) throw new InvalidOperationException("Giảm giá phải nhỏ hơn giá niêm yết.");
        var pct = Math.Round(disc / listPrice * 100m, 2);
        var reqApp = pct > 10m;
        var quoteNo = CodeGen.Next("BG");
        var total = Math.Max(0, listPrice - disc);

        var q = new Quotation
        {
            OrgId = Org, QuoteNo = quoteNo, LeadCode = l.Code, CustomerName = l.CustomerName, Phone = l.Phone,
            Model = l.InterestedModel, DealerCode = l.DealerCode, SalesConsultant = l.SalesConsultant,
            ListPrice = listPrice, Discount = disc, PromoAmount = 0, TotalPrice = total,
            DiscountPercent = pct, RequiresApproval = reqApp,
            Status = QuotationStatus.Draft, ValidUntil = DateTime.Today.AddDays(15), Note = l.Note,
            Items =
            [
                new QuotationItem
                {
                    Model = l.InterestedModel, Quantity = 1, UnitPrice = listPrice,
                    DiscountAmount = disc, PromoAmount = 0, LineTotal = total, Note = l.Note
                }
            ]
        };
        var prevLead = l.Status.ToString();
        l.Status = LeadStatus.Quoted;
        db.Quotations.Add(q);
        AddAudit("SalesLead", l.Code, "ConvertToQuote", prevLead, l.Status.ToString(), l.SalesConsultant, $"Sinh báo giá {quoteNo}");
        AddAudit("Quotation", quoteNo, "Create", null, q.Status.ToString(), l.SalesConsultant, $"Từ Lead {l.Code}, CK {pct}%");
        await db.SaveChangesAsync();
        return new { q.QuoteNo, q.LeadCode, q.Model, q.TotalPrice, q.DiscountPercent, q.RequiresApproval, status = q.Status.ToString() };
    }

    // ===== Quotation =====
    public async Task<object> CreateQuotationAsync(CreateQuotationDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CustomerName))
            throw new InvalidOperationException("Cần tên khách hàng.");

        var items = new List<QuotationItem>();
        decimal listPrice, discount, promo;
        string modelLabel;

        if (dto.Items is { Count: > 0 })
        {
            foreach (var it in dto.Items)
            {
                if (string.IsNullOrWhiteSpace(it.Model) || it.UnitPrice <= 0 || it.Quantity <= 0)
                    throw new InvalidOperationException("Mỗi dòng báo giá cần Model, Số lượng > 0 và Đơn giá > 0.");
                var lineGross = it.UnitPrice * it.Quantity;
                var lineDisc = Math.Max(0, it.DiscountAmount);
                var linePromo = Math.Max(0, it.PromoAmount);
                var lineTotal = Math.Max(0, lineGross - lineDisc - linePromo);
                items.Add(new QuotationItem
                {
                    Model = it.Model.Trim(), SpecCode = it.SpecCode?.Trim(), ColorCode = it.ColorCode?.Trim(),
                    Quantity = it.Quantity, UnitPrice = it.UnitPrice, DiscountAmount = lineDisc,
                    PromoAmount = linePromo, LineTotal = lineTotal, Note = it.Note?.Trim()
                });
            }
            listPrice = items.Sum(i => i.UnitPrice * i.Quantity);
            discount = items.Sum(i => i.DiscountAmount);
            promo = items.Sum(i => i.PromoAmount);
            modelLabel = items.Count == 1 ? items[0].Model : $"{items[0].Model} (+{items.Count - 1} dòng)";
        }
        else
        {
            if (string.IsNullOrWhiteSpace(dto.Model) || dto.ListPrice <= 0)
                throw new InvalidOperationException("Cần khách hàng, dòng xe và giá niêm yết > 0.");
            listPrice = dto.ListPrice;
            discount = Math.Max(0, dto.Discount);
            promo = Math.Max(0, dto.PromoAmount);
            modelLabel = dto.Model.Trim();
            items.Add(new QuotationItem
            {
                Model = modelLabel, SpecCode = dto.SpecCode?.Trim(), ColorCode = dto.ColorCode?.Trim(),
                Quantity = 1, UnitPrice = listPrice, DiscountAmount = discount, PromoAmount = promo,
                LineTotal = Math.Max(0, listPrice - discount - promo), Note = dto.Note?.Trim()
            });
        }

        var total = listPrice - discount - promo;
        if (total <= 0) throw new InvalidOperationException("Giá sau giảm phải > 0.");
        var discountPct = Math.Round((discount + promo) / listPrice * 100m, 2);
        var requiresApproval = discountPct > 10m;
        var quoteNo = CodeGen.Next("BG");

        var q = new Quotation
        {
            OrgId = Org, QuoteNo = quoteNo,
            LeadCode = dto.LeadCode?.Trim().ToUpperInvariant(),
            CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone?.Trim() ?? "",
            Model = modelLabel, SpecCode = dto.SpecCode?.Trim(), ColorCode = dto.ColorCode?.Trim(),
            DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            SalesConsultant = dto.SalesConsultant?.Trim(),
            ListPrice = listPrice, Discount = discount, PromoAmount = promo,
            TotalPrice = total, DiscountPercent = discountPct, RequiresApproval = requiresApproval,
            Status = QuotationStatus.Draft, ValidUntil = DateTime.Today.AddDays(15), Note = dto.Note?.Trim(),
            Items = items
        };
        db.Quotations.Add(q);
        AddAudit("Quotation", quoteNo, "Create", null, q.Status.ToString(), q.SalesConsultant, $"Tạo báo giá {modelLabel}, CK {discountPct}% {(requiresApproval ? "(Cần duyệt >10%)" : "")}");
        await db.SaveChangesAsync();
        return new { q.QuoteNo, q.CustomerName, q.Model, q.TotalPrice, q.DiscountPercent, q.RequiresApproval, itemCount = items.Count, status = q.Status.ToString() };
    }

    public async Task<object> ListQuotationsAsync(string? status, string? q, int page = 1, int pageSize = 300)
    {
        var query = db.Quotations.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QuotationStatus>(status, true, out var st)) query = query.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.QuoteNo, kw) || EF.Functions.ILike(x.CustomerName, kw) || EF.Functions.ILike(x.Model, kw))
                : query.Where(x => EF.Functions.Like(x.QuoteNo, kw) || EF.Functions.Like(x.CustomerName, kw) || EF.Functions.Like(x.Model, kw));
        }
        var totalCount = await query.CountAsync();
        var size = Math.Clamp(pageSize, 1, 500);
        var pg = Math.Max(1, page);
        var items = await query.OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size).Select(x => new
        {
            x.QuoteNo, x.LeadCode, x.CustomerName, x.Phone, x.Model, x.SpecCode, x.ColorCode, x.DealerCode, x.SalesConsultant,
            x.ListPrice, x.Discount, x.PromoAmount, x.TotalPrice, x.DiscountPercent, x.RequiresApproval, x.ApprovedBy, x.ApprovedAt,
            x.RejectionReason, status = x.Status.ToString(), x.ValidUntil, x.Note, x.CreatedAt,
            itemCount = x.Items.Count
        }).AsNoTracking().ToListAsync();
        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }

    public async Task<object?> DetailQuotationAsync(string quoteNo)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var x = await db.Quotations.Include(q => q.Items).FirstOrDefaultAsync(q => q.OrgId == Org && q.QuoteNo == code);
        if (x is null) return null;
        return new
        {
            x.QuoteNo, x.LeadCode, x.CustomerName, x.Phone, x.Model, x.SpecCode, x.ColorCode, x.DealerCode, x.SalesConsultant,
            x.ListPrice, x.Discount, x.PromoAmount, x.TotalPrice, x.DiscountPercent, x.RequiresApproval, x.ApprovedBy, x.ApprovedAt,
            x.RejectionReason, status = x.Status.ToString(), x.ValidUntil, x.Note, x.CreatedAt,
            items = x.Items.Select(i => new { i.Id, i.Model, i.SpecCode, i.ColorCode, i.Quantity, i.UnitPrice, i.DiscountAmount, i.PromoAmount, i.LineTotal, i.Note }).ToList()
        };
    }

    public async Task<object?> SubmitQuotationApprovalAsync(string quoteNo)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var x = await db.Quotations.FirstOrDefaultAsync(q => q.OrgId == Org && q.QuoteNo == code);
        if (x is null) return null;
        if (x.Status is not (QuotationStatus.Draft or QuotationStatus.Rejected))
            throw new InvalidOperationException($"Chỉ báo giá Nháp/Từ chối mới trình duyệt (hiện tại: {x.Status}).");
        var prev = x.Status.ToString();
        x.Status = QuotationStatus.PendingApproval;
        x.RejectionReason = null;
        AddAudit("Quotation", x.QuoteNo, "SubmitApproval", prev, x.Status.ToString(), x.SalesConsultant, $"Trình duyệt chiết khấu {x.DiscountPercent}%");
        await db.SaveChangesAsync();
        return new { x.QuoteNo, status = x.Status.ToString(), x.DiscountPercent };
    }

    public async Task<object?> ApproveQuotationAsync(string quoteNo, string? approver = null)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var x = await db.Quotations.FirstOrDefaultAsync(q => q.OrgId == Org && q.QuoteNo == code);
        if (x is null) return null;
        if (x.Status != QuotationStatus.PendingApproval)
            throw new InvalidOperationException($"Báo giá {x.QuoteNo} không ở trạng thái Chờ duyệt chiết khấu (hiện tại: {x.Status}).");
        var prev = x.Status.ToString();
        x.Status = QuotationStatus.Approved;
        x.ApprovedBy = string.IsNullOrWhiteSpace(approver) ? "director@minisales.local" : approver.Trim();
        x.ApprovedAt = DateTime.Now;
        AddAudit("Quotation", x.QuoteNo, "ApproveDiscount", prev, x.Status.ToString(), x.ApprovedBy, $"Phê duyệt chiết khấu {x.DiscountPercent}%");
        await db.SaveChangesAsync();
        return new { x.QuoteNo, status = x.Status.ToString(), x.ApprovedBy, x.ApprovedAt };
    }

    public async Task<object?> RejectQuotationAsync(string quoteNo, string reason, string? approver = null)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Phải nhập lý do từ chối chiết khấu.");
        var code = quoteNo.Trim().ToUpperInvariant();
        var x = await db.Quotations.FirstOrDefaultAsync(q => q.OrgId == Org && q.QuoteNo == code);
        if (x is null) return null;
        if (x.Status != QuotationStatus.PendingApproval)
            throw new InvalidOperationException($"Báo giá {x.QuoteNo} không ở trạng thái Chờ duyệt.");
        var prev = x.Status.ToString();
        x.Status = QuotationStatus.Rejected;
        x.RejectionReason = reason.Trim();
        AddAudit("Quotation", x.QuoteNo, "RejectDiscount", prev, x.Status.ToString(), approver ?? "director@minisales.local", x.RejectionReason);
        await db.SaveChangesAsync();
        return new { x.QuoteNo, status = x.Status.ToString(), x.RejectionReason };
    }

    public async Task<object?> SendQuotationAsync(string quoteNo)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var x = await db.Quotations.FirstOrDefaultAsync(q => q.OrgId == Org && q.QuoteNo == code);
        if (x is null) return null;
        if (x.RequiresApproval && x.Status != QuotationStatus.Approved)
            throw new InvalidOperationException($"Chiết khấu {x.DiscountPercent}% vượt ngưỡng 10% — bắt buộc Trình duyệt và Phê duyệt trước khi gửi khách hàng.");
        if (x.Status is not (QuotationStatus.Draft or QuotationStatus.Approved))
            throw new InvalidOperationException($"Chỉ báo giá Nháp hoặc Đã duyệt mới được gửi khách (hiện tại: {x.Status}).");
        var prev = x.Status.ToString();
        x.Status = QuotationStatus.Sent;
        AddAudit("Quotation", x.QuoteNo, "Send", prev, x.Status.ToString(), x.SalesConsultant, "Gửi báo giá cho khách hàng");
        await db.SaveChangesAsync();
        return new { x.QuoteNo, status = x.Status.ToString() };
    }

    public async Task<object?> AcceptQuotationAsync(string quoteNo)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var x = await db.Quotations.FirstOrDefaultAsync(q => q.OrgId == Org && q.QuoteNo == code);
        if (x is null) return null;
        if (x.Status != QuotationStatus.Sent)
            throw new InvalidOperationException($"Chỉ báo giá Đã gửi khách (Sent) mới được xác nhận Khách đồng ý (hiện tại: {x.Status}).");
        if (x.ValidUntil.Date < DateTime.Today)
            throw new InvalidOperationException($"Báo giá {x.QuoteNo} đã quá hạn hiệu lực ({x.ValidUntil:dd/MM/yyyy}).");
        var prev = x.Status.ToString();
        x.Status = QuotationStatus.Accepted;
        AddAudit("Quotation", x.QuoteNo, "Accept", prev, x.Status.ToString(), x.CustomerName, "Khách hàng xác nhận đồng ý báo giá");
        await db.SaveChangesAsync();
        return new { x.QuoteNo, status = x.Status.ToString() };
    }

    public async Task<object?> ConvertQuotationToOrderAsync(string quoteNo, ConvertQuoteDto? dto)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var q = await db.Quotations.FirstOrDefaultAsync(x => x.OrgId == Org && x.QuoteNo == code);
        if (q is null) return null;

        if (q.RequiresApproval && q.Status is not (QuotationStatus.Approved or QuotationStatus.Sent or QuotationStatus.Accepted))
            throw new InvalidOperationException($"Báo giá {q.QuoteNo} giảm {q.DiscountPercent}% (>10%) chưa được duyệt — không thể chốt hợp đồng.");
        if (q.Status is QuotationStatus.Draft or QuotationStatus.PendingApproval or QuotationStatus.Rejected or QuotationStatus.Converted or QuotationStatus.Expired)
            throw new InvalidOperationException($"Báo giá {q.QuoteNo} ở trạng thái {q.Status} — chỉ báo giá Đã gửi (Sent) / Đã duyệt (Approved) / Khách đồng ý (Accepted) mới được chuyển hợp đồng.");
        if (q.ValidUntil.Date < DateTime.Today)
            throw new InvalidOperationException($"Báo giá {q.QuoteNo} đã hết hạn hiệu lực ({q.ValidUntil:dd/MM/yyyy}).");

        var normVin = dto?.Vin?.Trim().ToUpperInvariant();
        await EnsureVinAvailableAsync(normVin);

        var contractNo = CodeGen.Next("HDMB");
        var orderCode = CodeGen.Next("SO");

        var contract = new SalesContract
        {
            OrgId = Org, ContractNo = contractNo, QuoteNo = q.QuoteNo, OrderCode = orderCode,
            CustomerName = q.CustomerName, Phone = q.Phone, DealerCode = q.DealerCode,
            SalesConsultant = q.SalesConsultant, Model = q.Model, SpecCode = q.SpecCode, ColorCode = q.ColorCode,
            ListPrice = q.ListPrice, Discount = q.Discount + q.PromoAmount, TotalValue = q.TotalPrice,
            DepositRequired = Math.Round(q.TotalPrice * 0.1m, 0),
            Status = SalesContractStatus.Converted, SignedAt = DateTime.Now, ApprovedBy = q.ApprovedBy
        };
        db.Contracts.Add(contract);

        var order = new SalesOrder
        {
            OrgId = Org, Code = orderCode,
            CustomerName = q.CustomerName, Phone = q.Phone, Vin = normVin,
            Model = q.Model, DealerCode = q.DealerCode,
            Channel = string.IsNullOrWhiteSpace(dto?.Channel) ? "Showroom" : dto.Channel.Trim(),
            SalesConsultant = q.SalesConsultant, ContractNo = contractNo, QuotationNo = q.QuoteNo,
            ListPrice = q.ListPrice, Discount = q.Discount + q.PromoAmount, NetPrice = q.TotalPrice,
            Status = SalesStatus.Draft,
            Items = [new SalesOrderItem { SkuType = "Vehicle", Model = q.Model, SpecCode = q.SpecCode, ColorCode = q.ColorCode, Vin = normVin, Quantity = 1, UnitPrice = q.ListPrice, DiscountAmount = q.Discount + q.PromoAmount, VatRate = 10m, LineTotal = q.TotalPrice }]
        };
        db.Orders.Add(order);
        await UpdateMasterVinStatusAsync(normVin, "Reserved", orderCode);

        var prevQuote = q.Status.ToString();
        q.Status = QuotationStatus.Converted;
        if (!string.IsNullOrWhiteSpace(q.LeadCode))
        {
            var lead = await db.Leads.FirstOrDefaultAsync(l => l.OrgId == Org && l.Code == q.LeadCode);
            if (lead != null) lead.Status = LeadStatus.Converted;
        }
        AddAudit("Quotation", q.QuoteNo, "ConvertToOrder", prevQuote, q.Status.ToString(), q.SalesConsultant, $"Sinh HĐMB {contractNo} & Đơn bán {orderCode}");
        AddAudit("SalesOrder", orderCode, "Create", null, order.Status.ToString(), q.SalesConsultant, $"Chuyển từ báo giá {q.QuoteNo}");
        await db.SaveChangesAsync();
        return new { q.QuoteNo, contractNo, orderCode = order.Code, order.NetPrice, status = order.Status.ToString() };
    }

    // ===== SalesContract =====
    public async Task<object> ListContractsAsync(string? status, string? q, int page = 1, int pageSize = 300)
    {
        var query = db.Contracts.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<SalesContractStatus>(status, true, out var st)) query = query.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.ContractNo, kw) || EF.Functions.ILike(x.CustomerName, kw) || EF.Functions.ILike(x.Model, kw))
                : query.Where(x => EF.Functions.Like(x.ContractNo, kw) || EF.Functions.Like(x.CustomerName, kw) || EF.Functions.Like(x.Model, kw));
        }
        var totalCount = await query.CountAsync();
        var size = Math.Clamp(pageSize, 1, 500);
        var pg = Math.Max(1, page);
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size).Select(x => new
        {
            x.ContractNo, x.QuoteNo, x.OrderCode, x.CustomerName, x.Phone, x.TaxCode, x.DealerCode, x.SalesConsultant,
            x.Model, x.SpecCode, x.ColorCode, x.ListPrice, x.Discount, x.TotalValue, x.DepositRequired,
            status = x.Status.ToString(), x.ApprovedBy, x.Note, x.CreatedAt, x.SignedAt
        }).ToListAsync();
        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }

    public async Task<object> CreateContractAsync(CreateContractDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Model) || dto.ListPrice <= 0)
            throw new InvalidOperationException("Cần khách hàng, dòng xe và giá niêm yết > 0.");
        var total = Math.Max(0, dto.ListPrice - Math.Max(0, dto.Discount));
        if (total <= 0) throw new InvalidOperationException("Giảm giá phải nhỏ hơn giá niêm yết.");
        var no = CodeGen.Next("HDMB");
        var sc = new SalesContract
        {
            OrgId = Org, ContractNo = no, QuoteNo = dto.QuoteNo?.Trim().ToUpperInvariant(),
            CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone?.Trim() ?? "",
            TaxCode = dto.TaxCode?.Trim(), DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            SalesConsultant = dto.SalesConsultant?.Trim(), Model = dto.Model.Trim(), SpecCode = dto.SpecCode?.Trim(), ColorCode = dto.ColorCode?.Trim(),
            ListPrice = dto.ListPrice, Discount = Math.Max(0, dto.Discount), TotalValue = total,
            DepositRequired = dto.DepositRequired > 0 ? dto.DepositRequired : Math.Round(total * 0.1m, 0),
            Status = SalesContractStatus.Draft, Note = dto.Note?.Trim()
        };
        db.Contracts.Add(sc);
        AddAudit("SalesContract", no, "Create", null, sc.Status.ToString(), sc.SalesConsultant, $"Lập HĐMB {sc.Model} trị giá {sc.TotalValue:N0} đ");
        await db.SaveChangesAsync();
        return new { sc.ContractNo, sc.CustomerName, sc.Model, sc.TotalValue, status = sc.Status.ToString() };
    }

    public async Task<object?> SignContractAsync(string contractNo, string? approver = null)
    {
        var code = contractNo.Trim().ToUpperInvariant();
        var sc = await db.Contracts.FirstOrDefaultAsync(x => x.OrgId == Org && x.ContractNo == code);
        if (sc is null) return null;
        if (sc.Status != SalesContractStatus.Draft)
            throw new InvalidOperationException($"Chỉ HĐMB Nháp mới được ký (hiện tại: {sc.Status}).");
        var prev = sc.Status.ToString();
        sc.Status = SalesContractStatus.Signed;
        sc.SignedAt = DateTime.Now;
        sc.ApprovedBy = string.IsNullOrWhiteSpace(approver) ? "manager@minisales.local" : approver.Trim();
        AddAudit("SalesContract", sc.ContractNo, "Sign", prev, sc.Status.ToString(), sc.ApprovedBy, "Ký HĐMB chính thức");
        await db.SaveChangesAsync();
        return new { sc.ContractNo, status = sc.Status.ToString(), sc.SignedAt };
    }

    public async Task<object?> ConvertContractToOrderAsync(string contractNo, ConvertQuoteDto? dto)
    {
        var code = contractNo.Trim().ToUpperInvariant();
        var sc = await db.Contracts.FirstOrDefaultAsync(x => x.OrgId == Org && x.ContractNo == code);
        if (sc is null) return null;
        if (sc.Status != SalesContractStatus.Signed)
            throw new InvalidOperationException($"HĐMB {sc.ContractNo} phải được Ký (Signed) trước khi tạo Đơn bán hàng.");
        var normVin = dto?.Vin?.Trim().ToUpperInvariant();
        await EnsureVinAvailableAsync(normVin);

        var orderCode = CodeGen.Next("SO");
        var order = new SalesOrder
        {
            OrgId = Org, Code = orderCode, CustomerName = sc.CustomerName, Phone = sc.Phone, Vin = normVin,
            Model = sc.Model, DealerCode = sc.DealerCode,
            Channel = string.IsNullOrWhiteSpace(dto?.Channel) ? "Showroom" : dto.Channel.Trim(),
            SalesConsultant = sc.SalesConsultant, ContractNo = sc.ContractNo, QuotationNo = sc.QuoteNo,
            ListPrice = sc.ListPrice, Discount = sc.Discount, NetPrice = sc.TotalValue,
            Status = SalesStatus.Signed, SignedAt = sc.SignedAt ?? DateTime.Now,
            Items = [new SalesOrderItem { SkuType = "Vehicle", Model = sc.Model, SpecCode = sc.SpecCode, ColorCode = sc.ColorCode, Vin = normVin, Quantity = 1, UnitPrice = sc.ListPrice, DiscountAmount = sc.Discount, VatRate = 10m, LineTotal = sc.TotalValue }]
        };
        db.Orders.Add(order);
        await UpdateMasterVinStatusAsync(normVin, "Reserved", orderCode);
        sc.Status = SalesContractStatus.Converted;
        sc.OrderCode = orderCode;
        AddAudit("SalesContract", sc.ContractNo, "ConvertToOrder", "Signed", "Converted", sc.SalesConsultant, $"Sinh đơn hàng {orderCode}");
        AddAudit("SalesOrder", orderCode, "Create", null, order.Status.ToString(), sc.SalesConsultant, $"Từ HĐMB {sc.ContractNo}");
        await db.SaveChangesAsync();
        return new { sc.ContractNo, orderCode, order.NetPrice, status = order.Status.ToString() };
    }

    // ===== Invoice & TT78 =====
    public async Task<object> ListInvoicesAsync(string? status = null, string? q = null, int page = 1, int pageSize = 300)
    {
        var query = db.Invoices.Where(i => i.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<InvoiceStatus>(status, true, out var st)) query = query.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.InvoiceNo, kw) || EF.Functions.ILike(x.OrderCode, kw) || EF.Functions.ILike(x.CustomerName, kw))
                : query.Where(x => EF.Functions.Like(x.InvoiceNo, kw) || EF.Functions.Like(x.OrderCode, kw) || EF.Functions.Like(x.CustomerName, kw));
        }
        var totalCount = await query.CountAsync();
        var size = Math.Clamp(pageSize, 1, 500);
        var pg = Math.Max(1, page);
        var items = await query.OrderByDescending(i => i.Id).Skip((pg - 1) * size).Take(size).Select(i => new
        {
            i.InvoiceNo, i.OrderCode, i.CustomerName, i.TaxCode, i.Address, i.Model, i.Vin,
            i.VatRate, i.Subtotal, i.VatAmount, i.TotalAmount, i.TemplateCode, i.SeriesCode,
            i.AmountInWords, i.IsSignedXml, i.CqtCode, i.LookupUrl, i.CancelReason,
            i.ActionType, i.RefInvoiceNo, i.AdjustmentNote, i.MinuteNo, i.AdjustAmount,
            status = i.Status.ToString(), i.IssuedAt
        }).AsNoTracking().ToListAsync();
        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }

    public async Task<object?> IssueInvoiceAsync(string orderCode, IssueInvoiceDto? dto)
    {
        var o = await Get(orderCode);
        if (o is null) return null;
        if (o.Status is not (SalesStatus.Paid or SalesStatus.Delivered or SalesStatus.Closed))
            throw new InvalidOperationException($"Hợp đồng {o.Code} phải thanh toán đủ (Paid/Delivered) mới được xuất hóa đơn.");
        if (await db.Invoices.AnyAsync(i => i.OrgId == Org && i.OrderId == o.Id && i.Status == InvoiceStatus.Issued))
            throw new InvalidOperationException($"Hợp đồng {o.Code} đã được xuất hóa đơn trước đó.");

        var vatRate = dto?.VatRate is >= 0 ? dto.VatRate : (o.VatRate > 0 ? o.VatRate : 10m);
        var seriesCode = string.IsNullOrWhiteSpace(dto?.SeriesCode) ? "C26TAA" : dto.SeriesCode.Trim().ToUpperInvariant();
        var series = await db.MasterInvoiceSeries.FirstOrDefaultAsync(s => s.OrgId == Org && s.SeriesCode == seriesCode && s.IsActive);
        if (series != null) series.CurrentNumber += 1;

        var invItems = new List<SalesInvoiceItem>();
        decimal sub = 0m, vatAmt = 0m, totalAmt = 0m;
        if (dto?.Items is { Count: > 0 })
        {
            int idx = 1;
            foreach (var it in dto.Items)
            {
                if (string.IsNullOrWhiteSpace(it.ItemName) || it.Quantity <= 0 || it.UnitPrice < 0)
                    throw new InvalidOperationException("Dòng hóa đơn cần tên hàng, số lượng > 0 và đơn giá không âm.");
                var lineGross = it.Quantity * it.UnitPrice;
                var rate = it.VatRate < 0 ? 0m : it.VatRate;
                var lineSub = Math.Round(lineGross / (1m + rate / 100m), 0);
                var lineVat = lineGross - lineSub;
                sub += lineSub; vatAmt += lineVat; totalAmt += lineGross;
                invItems.Add(new SalesInvoiceItem
                {
                    LineNo = idx++, ItemName = it.ItemName.Trim(), Unit = it.Unit,
                    Quantity = it.Quantity, UnitPrice = it.UnitPrice, VatRate = it.VatRate,
                    Subtotal = lineSub, VatAmount = lineVat, LineTotal = lineGross
                });
            }
        }
        else
        {
            totalAmt = o.NetPrice;
            sub = Math.Round(o.NetPrice / (1m + vatRate / 100m), 0);
            vatAmt = o.NetPrice - sub;
            invItems.Add(new SalesInvoiceItem
            {
                LineNo = 1, ItemName = $"{o.Model} (VIN: {o.Vin ?? "N/A"})", Unit = "Chiếc",
                Quantity = 1m, UnitPrice = o.NetPrice, VatRate = vatRate, Subtotal = sub, VatAmount = vatAmt, LineTotal = totalAmt
            });
        }

        if (totalAmt != o.NetPrice)
            throw new InvalidOperationException($"Tổng hóa đơn {totalAmt:N0} đ phải bằng giá trị hợp đồng {o.NetPrice:N0} đ.");
        var invNo = CodeGen.Next("HD");
        var inv = new SalesInvoice
        {
            OrgId = Org, InvoiceNo = invNo,
            OrderId = o.Id, OrderCode = o.Code, CustomerName = o.CustomerName,
            TaxCode = dto?.TaxCode?.Trim(), Address = dto?.Address?.Trim(),
            Model = o.Model, Vin = o.Vin, VatRate = vatRate,
            Subtotal = sub, VatAmount = vatAmt, TotalAmount = totalAmt,
            TemplateCode = series?.TemplateCode ?? "1", SeriesCode = seriesCode,
            AmountInWords = VietnameseMoneyHelper.ReadAmount(totalAmt),
            IsSignedXml = true, CqtCode = "M1-26-" + invNo,
            LookupUrl = $"https://hoadon.hilo.com.vn/lookup/{invNo}",
            ActionType = "Original",
            Status = InvoiceStatus.Issued, IssuedAt = DateTime.Now,
            Items = invItems
        };
        inv.XmlContent = InvoiceXmlBuilder.BuildTt78Xml(inv);
        db.Invoices.Add(inv);
        AddAudit("SalesInvoice", invNo, "Issue", null, inv.Status.ToString(), "accountant", $"Xuất HĐĐT TT78 ({seriesCode}) cho {o.Code}, VAT {vatRate}%");
        await db.SaveChangesAsync();
        return new { inv.InvoiceNo, inv.OrderCode, inv.VatRate, inv.Subtotal, inv.VatAmount, inv.TotalAmount, inv.AmountInWords, inv.CqtCode, inv.SeriesCode, status = inv.Status.ToString(), inv.IssuedAt };
    }

    public async Task<object?> HandleInvoiceNd70Async(string invoiceNo, InvoiceNd70Dto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new InvalidOperationException("Theo NĐ 70/2025, bắt buộc nhập lý do & số biên bản thỏa thuận.");
        var code = invoiceNo.Trim().ToUpperInvariant();
        var orig = await db.Invoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.InvoiceNo == code);
        if (orig is null) return null;

        if (orig.Status != InvoiceStatus.Issued)
            throw new InvalidOperationException($"Hóa đơn {orig.InvoiceNo} đã được xử lý ({orig.Status}), không điều chỉnh lại được.");
        var act = dto.ActionType.Trim();
        var minuteNo = string.IsNullOrWhiteSpace(dto.MinuteNo) ? CodeGen.Next("BB70") : dto.MinuteNo.Trim().ToUpperInvariant();

        if (act.Equals("CancelWithMinute", StringComparison.OrdinalIgnoreCase))
        {
            var prev = orig.Status.ToString();
            orig.Status = InvoiceStatus.CancelledWithMinute;
            orig.CancelReason = dto.Reason.Trim();
            orig.MinuteNo = minuteNo;
            orig.AdjustmentNote = $"Hủy theo Biên bản NĐ 70/2025 số {minuteNo}: {dto.Reason}";
            AddAudit("SalesInvoice", orig.InvoiceNo, "CancelWithMinute", prev, orig.Status.ToString(), "accountant", orig.AdjustmentNote);
            await db.SaveChangesAsync();
            return new { orig.InvoiceNo, status = orig.Status.ToString(), orig.MinuteNo, orig.AdjustmentNote };
        }

        if (act.Equals("Adjust", StringComparison.OrdinalIgnoreCase) || act.Equals("Replace", StringComparison.OrdinalIgnoreCase))
        {
            var isReplace = act.Equals("Replace", StringComparison.OrdinalIgnoreCase);
            var newInvNo = CodeGen.Next("HD");
            var newTotal = isReplace ? orig.TotalAmount : Math.Max(0m, orig.TotalAmount + dto.AdjustAmount);
            var rate = orig.VatRate > 0 ? orig.VatRate : 10m;
            var newSub = Math.Round(newTotal / (1m + rate / 100m), 0);
            var newVat = newTotal - newSub;

            var child = new SalesInvoice
            {
                OrgId = Org, InvoiceNo = newInvNo, OrderId = orig.OrderId, OrderCode = orig.OrderCode,
                CustomerName = string.IsNullOrWhiteSpace(dto.NewCustomerName) ? orig.CustomerName : dto.NewCustomerName.Trim(),
                TaxCode = string.IsNullOrWhiteSpace(dto.NewTaxCode) ? orig.TaxCode : dto.NewTaxCode.Trim(),
                Address = string.IsNullOrWhiteSpace(dto.NewAddress) ? orig.Address : dto.NewAddress.Trim(),
                Model = orig.Model, Vin = orig.Vin, VatRate = rate,
                Subtotal = newSub, VatAmount = newVat, TotalAmount = newTotal,
                TemplateCode = orig.TemplateCode, SeriesCode = orig.SeriesCode,
                AmountInWords = VietnameseMoneyHelper.ReadAmount(newTotal),
                IsSignedXml = true, CqtCode = "M1-26-" + newInvNo,
                LookupUrl = $"https://hoadon.hilo.com.vn/lookup/{newInvNo}",
                ActionType = isReplace ? "Replace" : "Adjust",
                RefInvoiceNo = orig.InvoiceNo, MinuteNo = minuteNo,
                AdjustmentNote = $"{(isReplace ? "Thay thế" : "Điều chỉnh")} cho HĐ {orig.InvoiceNo} theo BB {minuteNo}: {dto.Reason}",
                AdjustAmount = dto.AdjustAmount,
                Status = InvoiceStatus.Issued, IssuedAt = DateTime.Now
            };
            child.XmlContent = InvoiceXmlBuilder.BuildTt78Xml(child);
            orig.Status = isReplace ? InvoiceStatus.Replaced : InvoiceStatus.Adjusted;
            orig.MinuteNo = minuteNo;
            orig.AdjustmentNote = $"Đã {(isReplace ? "thay thế" : "điều chỉnh")} bởi HĐ {newInvNo}";
            db.Invoices.Add(child);
            AddAudit("SalesInvoice", newInvNo, child.ActionType, orig.InvoiceNo, child.Status.ToString(), "accountant", child.AdjustmentNote);
            await db.SaveChangesAsync();
            return new { originalInvoiceNo = orig.InvoiceNo, originalStatus = orig.Status.ToString(), newInvoiceNo = child.InvoiceNo, actionType = child.ActionType, child.MinuteNo, child.TotalAmount };
        }

        throw new InvalidOperationException("ActionType NĐ 70/2025 phải là Adjust, Replace hoặc CancelWithMinute.");
    }

    public async Task<string?> GetInvoiceXmlAsync(string invoiceNo)
    {
        var code = invoiceNo.Trim().ToUpperInvariant();
        var inv = await db.Invoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.InvoiceNo == code);
        if (inv is null) return null;
        return string.IsNullOrWhiteSpace(inv.XmlContent) ? InvoiceXmlBuilder.BuildTt78Xml(inv) : inv.XmlContent;
    }

    public async Task<object?> ValidateTt78Async(string invoiceNo)
    {
        var code = invoiceNo.Trim().ToUpperInvariant();
        var inv = await db.Invoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.InvoiceNo == code);
        if (inv is null) return null;
        var xml = string.IsNullOrWhiteSpace(inv.XmlContent) ? InvoiceXmlBuilder.BuildTt78Xml(inv) : inv.XmlContent;
        var checks = new[]
        {
            new { id = 1, name = "Phiên bản chuẩn XML TT78 2.1.0 (<PBan>)", passed = xml.Contains("<PBan>2.1.0</PBan>") },
            new { id = 2, name = "Ký hiệu mẫu số & ký hiệu hóa đơn", passed = !string.IsNullOrWhiteSpace(inv.TemplateCode) && !string.IsNullOrWhiteSpace(inv.SeriesCode) },
            new { id = 3, name = "Số hóa đơn liên tục (<SHDon>)", passed = xml.Contains("<SHDon>") },
            new { id = 4, name = "Thông tin Bên bán (<NBan> & MST)", passed = xml.Contains("<NBan>") && xml.Contains("<MST>0101234567</MST>") },
            new { id = 5, name = "Thông tin Bên mua (<NMua> & Tên)", passed = xml.Contains("<NMua>") && !string.IsNullOrWhiteSpace(inv.CustomerName) },
            new { id = 6, name = "Mã số thuế / Địa chỉ người mua", passed = !string.IsNullOrWhiteSpace(inv.TaxCode) || !string.IsNullOrWhiteSpace(inv.Address) },
            new { id = 7, name = "Chi tiết hàng hóa & Số khung VIN (<DSHHDVu>)", passed = xml.Contains("<DSHHDVu>") && !string.IsNullOrWhiteSpace(inv.Model) },
            new { id = 8, name = "Thuế suất hợp lệ (0%/5%/8%/10%)", passed = inv.VatRate is 0m or 5m or 8m or 10m },
            new { id = 9, name = "Khớp tổng tiền hàng + VAT = Tổng thanh toán", passed = inv.Subtotal + inv.VatAmount == inv.TotalAmount },
            new { id = 10, name = "Số tiền bằng chữ tiếng Việt (<TgTTTBChu>)", passed = xml.Contains("<TgTTTBChu>") && !string.IsNullOrWhiteSpace(inv.AmountInWords) },
            new { id = 11, name = "Chữ ký số XAdES-BES", passed = inv.IsSignedXml },
            new { id = 12, name = "Mã cơ quan thuế Hilo CQT (<MCCQT>)", passed = !string.IsNullOrWhiteSpace(inv.CqtCode) }
        };
        return new
        {
            inv.InvoiceNo,
            passedCount = checks.Count(c => c.passed),
            totalCount = checks.Length,
            allPassed = checks.All(c => c.passed),
            checks
        };
    }

    public async Task<object?> SendHiloAsync(string invoiceNo)
    {
        var code = invoiceNo.Trim().ToUpperInvariant();
        var inv = await db.Invoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.InvoiceNo == code);
        if (inv is null) return null;
        if (inv.Status == InvoiceStatus.Cancelled)
            throw new InvalidOperationException($"Hóa đơn {inv.InvoiceNo} đã hủy — không thể đẩy Hilo CQT.");
        inv.IsSignedXml = true;
        inv.CqtCode ??= "M1-26-" + inv.InvoiceNo;
        inv.LookupUrl = $"https://hoadon.hilo.com.vn/lookup/{inv.InvoiceNo}";
        inv.XmlContent = InvoiceXmlBuilder.BuildTt78Xml(inv);
        AddAudit("SalesInvoice", inv.InvoiceNo, "SendHiloCqt", inv.Status.ToString(), inv.Status.ToString(), "accountant", $"Đẩy CQT Hilo thành công: {inv.CqtCode}");
        await db.SaveChangesAsync();
        return new { inv.InvoiceNo, inv.CqtCode, inv.LookupUrl, inv.IsSignedXml, status = "AcceptedByCqt" };
    }

    public async Task<object?> CancelInvoiceAsync(string invoiceNo, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Phải nhập lý do hủy hóa đơn.");
        var code = invoiceNo.Trim().ToUpperInvariant();
        var inv = await db.Invoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.InvoiceNo == code);
        if (inv is null) return null;
        if (inv.Status != InvoiceStatus.Issued) throw new InvalidOperationException($"Hóa đơn {inv.InvoiceNo} đã được xử lý ({inv.Status}), không hủy được nữa.");
        var prev = inv.Status.ToString();
        inv.Status = InvoiceStatus.Cancelled;
        inv.CancelReason = reason.Trim();
        AddAudit("SalesInvoice", inv.InvoiceNo, "Cancel", prev, inv.Status.ToString(), "accountant", inv.CancelReason);
        await db.SaveChangesAsync();
        return new { inv.InvoiceNo, status = inv.Status.ToString(), inv.CancelReason };
    }

    public async Task<object> ListAuditLogsAsync(string? entityType, string? entityCode, int page = 1, int pageSize = 50)
    {
        var query = db.AuditLogs.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(x => x.EntityType == entityType.Trim());
        if (!string.IsNullOrWhiteSpace(entityCode)) query = query.Where(x => x.EntityCode == entityCode.Trim());
        var totalCount = await query.CountAsync();
        var size = Math.Clamp(pageSize, 1, 200);
        var pg = Math.Max(1, page);
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size)
            .Select(x => new { x.Id, x.EntityType, x.EntityCode, x.Action, x.FromStatus, x.ToStatus, x.Actor, x.Detail, x.CreatedAt })
            .ToListAsync();
        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }
}
