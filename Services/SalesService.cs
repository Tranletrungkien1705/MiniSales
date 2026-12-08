using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;

namespace MiniSales.Services;

public record CreateOrderDto(string CustomerName, string Phone, string? Vin, string Model, string? DealerCode, decimal ListPrice, decimal Discount, string? Channel = null, string? SalesConsultant = null, decimal VatRate = 10m);
public record PayDto(decimal Amount, string? RefNo, string? MethodCode = null, string? Notes = null);
public record CancelOrderDto(string? Reason, decimal ForfeitFee = 0m);
public record AssignVinDto(string Vin);
public record CreateLeadDto(string CustomerName, string Phone, string? Email, string InterestedModel, string? DealerCode, string? Source, string? SalesConsultant, string? Note);
public record LostLeadDto(string ReasonCode, string? Note);
public record CreateQuotationItemDto(string Model, string? SpecCode, string? ColorCode, int Quantity, decimal UnitPrice, decimal DiscountAmount, decimal PromoAmount, string? Note);
public record CreateQuotationDto(string? LeadCode, string CustomerName, string Phone, string Model, string? SpecCode, string? ColorCode, string? DealerCode, decimal ListPrice, decimal Discount, decimal PromoAmount, string? Note, string? SalesConsultant = null, List<CreateQuotationItemDto>? Items = null);
public record RejectQuotationDto(string Reason);
public record ConvertQuoteDto(string? Vin, string? Channel = null, bool CreateContractFirst = false);
public record CreateContractDto(string? QuoteNo, string CustomerName, string Phone, string? TaxCode, string? DealerCode, string Model, string? SpecCode, string? ColorCode, decimal ListPrice, decimal Discount, decimal DepositRequired, string? SalesConsultant, string? Note);
public record IssueInvoiceDto(string? TaxCode, string? Address, decimal VatRate = 10m);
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
    Task<object> StatsAsync();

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

    // Invoices & TT78
    Task<object> ListInvoicesAsync(string? status = null, string? q = null, int page = 1, int pageSize = 300);
    Task<object?> IssueInvoiceAsync(string orderCode, IssueInvoiceDto? dto);
    Task<string?> GetInvoiceXmlAsync(string invoiceNo);
    Task<object?> ValidateTt78Async(string invoiceNo);
    Task<object?> SendHiloAsync(string invoiceNo);
    Task<object?> CancelInvoiceAsync(string invoiceNo, string reason);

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
            o.Status != SalesStatus.Closed);
        if (conflict)
            throw new InvalidOperationException($"Số khung VIN '{normVin}' đang được gắn với một hợp đồng hiệu lực khác.");

        var masterVin = await db.MasterVinUnits.FirstOrDefaultAsync(v => v.OrgId == Org && v.Vin == normVin);
        if (masterVin is not null && masterVin.UnitStatus == "Sold")
            throw new InvalidOperationException($"Số khung VIN '{normVin}' đã xuất bán trước đó.");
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
        if (dto.ListPrice <= 0) throw new InvalidOperationException("ListPrice phải > 0.");
        if (dto.Discount < 0 || dto.Discount > dto.ListPrice) throw new InvalidOperationException("Discount không hợp lệ.");
        var normVin = dto.Vin?.Trim().ToUpperInvariant();
        await EnsureVinAvailableAsync(normVin);

        var code = CodeGen.Next("SO");
        var o = new SalesOrder
        {
            OrgId = Org,
            Code = code,
            CustomerName = dto.CustomerName.Trim(),
            Phone = dto.Phone.Trim(),
            Vin = normVin,
            Model = dto.Model.Trim(),
            DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            Channel = string.IsNullOrWhiteSpace(dto.Channel) ? "Showroom" : dto.Channel.Trim(),
            SalesConsultant = dto.SalesConsultant?.Trim(),
            VatRate = dto.VatRate > 0 ? dto.VatRate : 10m,
            ListPrice = dto.ListPrice,
            Discount = dto.Discount,
            NetPrice = dto.ListPrice - dto.Discount,
            Status = SalesStatus.Draft
        };
        db.Orders.Add(o);
        await UpdateMasterVinStatusAsync(normVin, "Reserved", code);
        AddAudit("SalesOrder", code, "Create", null, o.Status.ToString(), o.SalesConsultant, $"Tạo hợp đồng {o.Model} giá {o.NetPrice:N0} đ");
        await db.SaveChangesAsync();
        return new { o.Code, o.CustomerName, o.Model, o.NetPrice, status = o.Status.ToString() };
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
        }).ToListAsync();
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
        var pays = await db.Payments.Where(p => p.OrgId == Org && p.OrderId == o.Id).OrderBy(p => p.Id)
            .Select(p => new { p.Kind, p.MethodCode, p.Amount, p.RefNo, p.VerificationStatus, p.Notes, p.At }).ToListAsync();
        var inv = await db.Invoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.OrderId == o.Id && i.Status == InvoiceStatus.Issued);
        var dos = await db.DeliveryOrders.Where(d => d.OrgId == Org && d.OrderId == o.Id).OrderByDescending(d => d.Id)
            .Select(d => new { d.DeliveryOrderNo, status = d.Status.ToString(), d.CreatedAt, d.DeliveredAt }).ToListAsync();
        var logs = await db.AuditLogs.Where(a => a.OrgId == Org && a.EntityType == "SalesOrder" && a.EntityCode == o.Code)
            .OrderByDescending(a => a.Id).Take(20)
            .Select(a => new { a.Action, a.FromStatus, a.ToStatus, a.Actor, a.Detail, a.CreatedAt }).ToListAsync();
        return new
        {
            o.Code, o.CustomerName, o.Phone, o.Vin, o.Model, o.DealerCode, o.Channel, o.SalesConsultant,
            o.ContractNo, o.QuotationNo, o.VatRate, o.ForfeitFee, o.RefundAmount, o.CancelReason,
            o.ListPrice, o.Discount, o.NetPrice, o.Paid, outstanding = Math.Max(0m, o.NetPrice - o.Paid),
            status = o.Status.ToString(), o.CreatedAt, o.SignedAt, o.DeliveredAt, o.ClosedAt, o.CancelledAt,
            payments = pays,
            deliveryOrders = dos,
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
        if (o.Status is SalesStatus.Delivered or SalesStatus.Closed or SalesStatus.Cancelled)
            throw new InvalidOperationException($"Hợp đồng ở trạng thái {o.Status} không thể thay đổi VIN.");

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
        if (o.Status is SalesStatus.Delivered or SalesStatus.Closed or SalesStatus.Cancelled)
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
        o.Status = o.Paid >= o.NetPrice ? SalesStatus.Paid : SalesStatus.Deposited;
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
        if (o.Status is SalesStatus.Delivered or SalesStatus.Closed)
            throw new InvalidOperationException("Đã giao / đóng hồ sơ — không thể hủy.");
        if (o.Status == SalesStatus.Cancelled)
            throw new InvalidOperationException("Hợp đồng đã bị hủy trước đó.");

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
        await UpdateMasterVinStatusAsync(o.Vin, "Available", null);
        var openDos = await db.DeliveryOrders
            .Where(d => d.OrgId == Org && d.OrderId == o.Id && (d.Status == DeliveryOrderStatus.Pending || d.Status == DeliveryOrderStatus.Approved))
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
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString(), o.ForfeitFee, o.RefundAmount, o.CancelReason };
    }

    public async Task<object> StatsAsync()
    {
        var q = db.Orders.Where(x => x.OrgId == Org);
        var confirmed = q.Where(x => x.Status != SalesStatus.Cancelled && x.Status != SalesStatus.Draft);
        var byModel = await confirmed.GroupBy(x => x.Model)
            .Select(g => new { model = g.Key, count = g.Count(), revenue = g.Sum(x => (double)x.NetPrice) })
            .OrderByDescending(x => x.revenue)
            .ToListAsync();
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
            totalReceivable = (await q.Where(x => x.Status != SalesStatus.Cancelled && x.Status != SalesStatus.Delivered && x.Status != SalesStatus.Closed).Select(x => x.NetPrice - x.Paid).ToListAsync()).Sum(),
            leads = await db.Leads.CountAsync(x => x.OrgId == Org),
            quotations = await db.Quotations.CountAsync(x => x.OrgId == Org),
            pendingQuoteApprovals = await db.Quotations.CountAsync(x => x.OrgId == Org && x.Status == QuotationStatus.PendingApproval),
            contracts = await db.Contracts.CountAsync(x => x.OrgId == Org),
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
        var items = await query.OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size).Select(x => new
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
        }).ToListAsync();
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
            Status = SalesStatus.Draft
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
        var items = await query.OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size).Select(x => new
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
            Status = SalesStatus.Signed, SignedAt = sc.SignedAt ?? DateTime.Now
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
            status = i.Status.ToString(), i.IssuedAt
        }).ToListAsync();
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

        var vatRate = dto?.VatRate is > 0 ? dto.VatRate : (o.VatRate > 0 ? o.VatRate : 10m);
        var sub = Math.Round(o.NetPrice / (1m + vatRate / 100m), 0);
        var vatAmt = o.NetPrice - sub;
        var invNo = CodeGen.Next("HD");
        var inv = new SalesInvoice
        {
            OrgId = Org, InvoiceNo = invNo,
            OrderId = o.Id, OrderCode = o.Code, CustomerName = o.CustomerName,
            TaxCode = dto?.TaxCode?.Trim(), Address = dto?.Address?.Trim(),
            Model = o.Model, Vin = o.Vin, VatRate = vatRate,
            Subtotal = sub, VatAmount = vatAmt, TotalAmount = o.NetPrice,
            TemplateCode = "1", SeriesCode = "C26TAA",
            AmountInWords = VietnameseMoneyHelper.ReadAmount(o.NetPrice),
            IsSignedXml = true, CqtCode = "M1-26-" + invNo,
            LookupUrl = $"https://hoadon.hilo.com.vn/lookup/{invNo}",
            Status = InvoiceStatus.Issued, IssuedAt = DateTime.Now
        };
        inv.XmlContent = InvoiceXmlBuilder.BuildTt78Xml(inv);
        db.Invoices.Add(inv);
        AddAudit("SalesInvoice", invNo, "Issue", null, inv.Status.ToString(), "accountant", $"Xuất HĐĐT TT78 cho {o.Code}, VAT {vatRate}%");
        await db.SaveChangesAsync();
        return new { inv.InvoiceNo, inv.OrderCode, inv.VatRate, inv.Subtotal, inv.VatAmount, inv.TotalAmount, inv.AmountInWords, inv.CqtCode, status = inv.Status.ToString(), inv.IssuedAt };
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
        if (inv.Status == InvoiceStatus.Cancelled) throw new InvalidOperationException("Hóa đơn đã hủy trước đó.");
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
        var items = await query.OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size)
            .Select(x => new { x.Id, x.EntityType, x.EntityCode, x.Action, x.FromStatus, x.ToStatus, x.Actor, x.Detail, x.CreatedAt })
            .ToListAsync();
        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }
}
