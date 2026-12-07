using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;

namespace MiniSales.Services;

public record CreateOrderDto(string CustomerName, string Phone, string? Vin, string Model, string? DealerCode, decimal ListPrice, decimal Discount);
public record PayDto(decimal Amount, string? RefNo);
public record CreateLeadDto(string CustomerName, string Phone, string? Email, string InterestedModel, string? DealerCode, string? Source, string? SalesConsultant, string? Note);
public record CreateQuotationDto(string? LeadCode, string CustomerName, string Phone, string Model, string? SpecCode, string? ColorCode, string? DealerCode, decimal ListPrice, decimal Discount, decimal PromoAmount, string? Note);
public record ConvertQuoteDto(string? Vin);
public record IssueInvoiceDto(string? TaxCode, string? Address);

public interface ISalesService
{
    Task<object> CreateAsync(CreateOrderDto dto);
    Task<object> ListAsync(string? status, string? dealer, string? q = null);
    Task<object?> DetailAsync(string code);
    Task<object?> PayAsync(string code, string kind, decimal amount, string? refNo);
    Task<object?> DeliverAsync(string code);
    Task<object?> CancelAsync(string code);
    Task<object> StatsAsync();

    // Lead -> Quotation -> Invoice
    Task<object> CreateLeadAsync(CreateLeadDto dto);
    Task<object> ListLeadsAsync(string? status, string? q);
    Task<object?> ConvertLeadToQuoteAsync(string leadCode, decimal listPrice, decimal discount);
    Task<object> CreateQuotationAsync(CreateQuotationDto dto);
    Task<object> ListQuotationsAsync(string? status, string? q);
    Task<object?> DetailQuotationAsync(string quoteNo);
    Task<object?> SendQuotationAsync(string quoteNo);
    Task<object?> ConvertQuotationToOrderAsync(string quoteNo, ConvertQuoteDto? dto);
    Task<object> ListInvoicesAsync();
    Task<object?> IssueInvoiceAsync(string orderCode, IssueInvoiceDto? dto);
}

public sealed class SalesService(AppDbContext db, ITenantContext tenant) : ISalesService
{
    private Guid Org => tenant.OrgId;

    public async Task<object> CreateAsync(CreateOrderDto dto)
    {
        if (dto.ListPrice <= 0) throw new InvalidOperationException("ListPrice phải > 0.");
        if (dto.Discount < 0 || dto.Discount > dto.ListPrice) throw new InvalidOperationException("Discount không hợp lệ.");
        var code = "SO" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99);
        var o = new SalesOrder
        {
            OrgId = Org, Code = code, CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone.Trim(),
            Vin = dto.Vin?.Trim().ToUpperInvariant(), Model = dto.Model.Trim(), DealerCode = dto.DealerCode?.Trim() ?? "VN001",
            ListPrice = dto.ListPrice, Discount = dto.Discount, NetPrice = dto.ListPrice - dto.Discount, Status = SalesStatus.Draft
        };
        db.Orders.Add(o);
        await db.SaveChangesAsync();
        return new { o.Code, o.CustomerName, o.Model, o.NetPrice, status = o.Status.ToString() };
    }

    public async Task<object> ListAsync(string? status, string? dealer, string? q = null)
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
        var items = await query.OrderByDescending(x => x.Id).Take(500).Select(x => new
        {
            x.Code, x.CustomerName, x.Phone, x.Vin, x.Model, x.DealerCode, x.ListPrice, x.Discount, x.NetPrice, x.Paid,
            outstanding = x.NetPrice - x.Paid, status = x.Status.ToString(), x.CreatedAt, x.DeliveredAt
        }).ToListAsync();
        return new { count = items.Count, items };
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
            .Select(p => new { p.Kind, p.Amount, p.RefNo, p.At }).ToListAsync();
        var inv = await db.Invoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.OrderId == o.Id && i.Status == InvoiceStatus.Issued);
        return new
        {
            o.Code, o.CustomerName, o.Phone, o.Vin, o.Model, o.DealerCode,
            o.ListPrice, o.Discount, o.NetPrice, o.Paid, outstanding = o.NetPrice - o.Paid,
            status = o.Status.ToString(), o.CreatedAt, o.DeliveredAt, payments = pays,
            invoiceNo = inv?.InvoiceNo
        };
    }

    public async Task<object?> PayAsync(string code, string kind, decimal amount, string? refNo)
    {
        if (amount <= 0) throw new InvalidOperationException("Amount phải > 0.");
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status is SalesStatus.Delivered or SalesStatus.Cancelled) throw new InvalidOperationException("Hợp đồng đã đóng.");
        if (o.Paid + amount > o.NetPrice) throw new InvalidOperationException($"Vượt số phải trả (còn {o.NetPrice - o.Paid:N0}).");
        db.Payments.Add(new Payment { OrgId = Org, OrderId = o.Id, Kind = kind == "Payment" ? "Payment" : "Deposit", Amount = amount, RefNo = refNo });
        o.Paid += amount;
        o.Status = o.Paid >= o.NetPrice ? SalesStatus.Paid : SalesStatus.Deposited;
        await db.SaveChangesAsync();
        return new { o.Code, paid = o.Paid, outstanding = o.NetPrice - o.Paid, status = o.Status.ToString() };
    }

    public async Task<object?> DeliverAsync(string code)
    {
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status != SalesStatus.Paid) throw new InvalidOperationException("Chưa thanh toán đủ — không thể giao.");
        o.Status = SalesStatus.Delivered; o.DeliveredAt = DateTime.Now;
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString(), o.Vin, o.DeliveredAt };
    }

    public async Task<object?> CancelAsync(string code)
    {
        var o = await Get(code);
        if (o is null) return null;
        if (o.Status == SalesStatus.Delivered) throw new InvalidOperationException("Đã giao — không hủy.");
        o.Status = SalesStatus.Cancelled;
        await db.SaveChangesAsync();
        return new { o.Code, status = o.Status.ToString() };
    }

    public async Task<object> StatsAsync()
    {
        var q = db.Orders.Where(x => x.OrgId == Org);
        var byModel = await q.GroupBy(x => x.Model).Select(g => new { model = g.Key, count = g.Count(), revenue = g.Sum(x => (double)x.NetPrice) }).ToListAsync();
        return new
        {
            total = await q.CountAsync(),
            draft = await q.CountAsync(x => x.Status == SalesStatus.Draft),
            deposited = await q.CountAsync(x => x.Status == SalesStatus.Deposited),
            paid = await q.CountAsync(x => x.Status == SalesStatus.Paid),
            delivered = await q.CountAsync(x => x.Status == SalesStatus.Delivered),
            revenueDelivered = (await q.Where(x => x.Status == SalesStatus.Delivered).Select(x => x.NetPrice).ToListAsync()).Sum(),
            totalReceivable = (await q.Where(x => x.Status != SalesStatus.Cancelled && x.Status != SalesStatus.Delivered).Select(x => x.NetPrice - x.Paid).ToListAsync()).Sum(),
            leads = await db.Leads.CountAsync(x => x.OrgId == Org),
            quotations = await db.Quotations.CountAsync(x => x.OrgId == Org),
            invoices = await db.Invoices.CountAsync(x => x.OrgId == Org && x.Status == InvoiceStatus.Issued),
            byModel
        };
    }

    // ===== Lead =====
    public async Task<object> CreateLeadAsync(CreateLeadDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Phone))
            throw new InvalidOperationException("Cần tên khách hàng và số điện thoại.");
        var code = "LD" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99);
        var l = new SalesLead
        {
            OrgId = Org, Code = code, CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone.Trim(),
            Email = dto.Email?.Trim(), InterestedModel = string.IsNullOrWhiteSpace(dto.InterestedModel) ? "Accent 1.5 AT" : dto.InterestedModel.Trim(),
            DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            Source = string.IsNullOrWhiteSpace(dto.Source) ? "Showroom" : dto.Source.Trim(),
            SalesConsultant = dto.SalesConsultant?.Trim(), Note = dto.Note?.Trim(), Status = LeadStatus.New
        };
        db.Leads.Add(l);
        await db.SaveChangesAsync();
        return new { l.Code, l.CustomerName, l.InterestedModel, status = l.Status.ToString() };
    }

    public async Task<object> ListLeadsAsync(string? status, string? q)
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
        var items = await query.OrderByDescending(x => x.Id).Take(300).Select(x => new
        {
            x.Code, x.CustomerName, x.Phone, x.Email, x.InterestedModel, x.DealerCode, x.Source, x.SalesConsultant,
            status = x.Status.ToString(), x.Note, x.CreatedAt
        }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> ConvertLeadToQuoteAsync(string leadCode, decimal listPrice, decimal discount)
    {
        var code = leadCode.Trim().ToUpperInvariant();
        var l = await db.Leads.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (l is null) return null;
        if (listPrice <= 0) throw new InvalidOperationException("Giá niêm yết phải > 0.");
        var q = new Quotation
        {
            OrgId = Org, QuoteNo = "BG" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99),
            LeadCode = l.Code, CustomerName = l.CustomerName, Phone = l.Phone,
            Model = l.InterestedModel, DealerCode = l.DealerCode,
            ListPrice = listPrice, Discount = Math.Max(0, discount), PromoAmount = 0,
            TotalPrice = Math.Max(0, listPrice - Math.Max(0, discount)),
            Status = QuotationStatus.Draft, ValidUntil = DateTime.Today.AddDays(15), Note = l.Note
        };
        l.Status = LeadStatus.Quoted;
        db.Quotations.Add(q);
        await db.SaveChangesAsync();
        return new { q.QuoteNo, q.LeadCode, q.Model, q.TotalPrice, status = q.Status.ToString() };
    }

    // ===== Quotation =====
    public async Task<object> CreateQuotationAsync(CreateQuotationDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.Model) || dto.ListPrice <= 0)
            throw new InvalidOperationException("Cần khách hàng, dòng xe và giá niêm yết > 0.");
        var total = dto.ListPrice - Math.Max(0, dto.Discount) - Math.Max(0, dto.PromoAmount);
        if (total <= 0) throw new InvalidOperationException("Giá sau giảm phải > 0.");
        var q = new Quotation
        {
            OrgId = Org, QuoteNo = "BG" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99),
            LeadCode = dto.LeadCode?.Trim().ToUpperInvariant(),
            CustomerName = dto.CustomerName.Trim(), Phone = dto.Phone?.Trim() ?? "",
            Model = dto.Model.Trim(), SpecCode = dto.SpecCode?.Trim(), ColorCode = dto.ColorCode?.Trim(),
            DealerCode = string.IsNullOrWhiteSpace(dto.DealerCode) ? "VN001" : dto.DealerCode.Trim(),
            ListPrice = dto.ListPrice, Discount = Math.Max(0, dto.Discount), PromoAmount = Math.Max(0, dto.PromoAmount),
            TotalPrice = total, Status = QuotationStatus.Draft, ValidUntil = DateTime.Today.AddDays(15), Note = dto.Note?.Trim()
        };
        db.Quotations.Add(q);
        await db.SaveChangesAsync();
        return new { q.QuoteNo, q.CustomerName, q.Model, q.TotalPrice, status = q.Status.ToString() };
    }

    public async Task<object> ListQuotationsAsync(string? status, string? q)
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
        var items = await query.OrderByDescending(x => x.Id).Take(300).Select(x => new
        {
            x.QuoteNo, x.LeadCode, x.CustomerName, x.Phone, x.Model, x.SpecCode, x.ColorCode, x.DealerCode,
            x.ListPrice, x.Discount, x.PromoAmount, x.TotalPrice, status = x.Status.ToString(), x.ValidUntil, x.Note, x.CreatedAt
        }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> DetailQuotationAsync(string quoteNo)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var x = await db.Quotations.FirstOrDefaultAsync(q => q.OrgId == Org && q.QuoteNo == code);
        if (x is null) return null;
        return new
        {
            x.QuoteNo, x.LeadCode, x.CustomerName, x.Phone, x.Model, x.SpecCode, x.ColorCode, x.DealerCode,
            x.ListPrice, x.Discount, x.PromoAmount, x.TotalPrice, status = x.Status.ToString(), x.ValidUntil, x.Note, x.CreatedAt
        };
    }

    public async Task<object?> SendQuotationAsync(string quoteNo)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var x = await db.Quotations.FirstOrDefaultAsync(q => q.OrgId == Org && q.QuoteNo == code);
        if (x is null) return null;
        if (x.Status != QuotationStatus.Draft) throw new InvalidOperationException("Chỉ báo giá Nháp mới được gửi khách.");
        x.Status = QuotationStatus.Sent;
        await db.SaveChangesAsync();
        return new { x.QuoteNo, status = x.Status.ToString() };
    }

    public async Task<object?> ConvertQuotationToOrderAsync(string quoteNo, ConvertQuoteDto? dto)
    {
        var code = quoteNo.Trim().ToUpperInvariant();
        var q = await db.Quotations.FirstOrDefaultAsync(x => x.OrgId == Org && x.QuoteNo == code);
        if (q is null) return null;
        if (q.Status is QuotationStatus.Converted or QuotationStatus.Expired)
            throw new InvalidOperationException($"Báo giá {q.QuoteNo} ở trạng thái {q.Status} — không thể chuyển hợp đồng.");
        var order = new SalesOrder
        {
            OrgId = Org, Code = "SO" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99),
            CustomerName = q.CustomerName, Phone = q.Phone, Vin = dto?.Vin?.Trim().ToUpperInvariant(),
            Model = q.Model, DealerCode = q.DealerCode,
            ListPrice = q.ListPrice, Discount = q.Discount + q.PromoAmount, NetPrice = q.TotalPrice, Status = SalesStatus.Draft
        };
        db.Orders.Add(order);
        q.Status = QuotationStatus.Converted;
        if (!string.IsNullOrWhiteSpace(q.LeadCode))
        {
            var lead = await db.Leads.FirstOrDefaultAsync(l => l.OrgId == Org && l.Code == q.LeadCode);
            if (lead != null) lead.Status = LeadStatus.Converted;
        }
        await db.SaveChangesAsync();
        return new { q.QuoteNo, orderCode = order.Code, order.NetPrice, status = order.Status.ToString() };
    }

    // ===== Invoice =====
    public async Task<object> ListInvoicesAsync()
    {
        var items = await db.Invoices.Where(i => i.OrgId == Org).OrderByDescending(i => i.Id).Take(300).Select(i => new
        {
            i.InvoiceNo, i.OrderCode, i.CustomerName, i.TaxCode, i.Address, i.Model, i.Vin,
            i.Subtotal, i.VatAmount, i.TotalAmount, status = i.Status.ToString(), i.IssuedAt
        }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> IssueInvoiceAsync(string orderCode, IssueInvoiceDto? dto)
    {
        var o = await Get(orderCode);
        if (o is null) return null;
        if (o.Status is not (SalesStatus.Paid or SalesStatus.Delivered))
            throw new InvalidOperationException($"Hợp đồng {o.Code} phải thanh toán đủ (Paid/Delivered) mới được xuất hóa đơn.");
        if (await db.Invoices.AnyAsync(i => i.OrgId == Org && i.OrderId == o.Id && i.Status == InvoiceStatus.Issued))
            throw new InvalidOperationException($"Hợp đồng {o.Code} đã được xuất hóa đơn trước đó.");
        var sub = Math.Round(o.NetPrice / 1.1m, 0);
        var inv = new SalesInvoice
        {
            OrgId = Org, InvoiceNo = "HD" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99),
            OrderId = o.Id, OrderCode = o.Code, CustomerName = o.CustomerName,
            TaxCode = dto?.TaxCode?.Trim(), Address = dto?.Address?.Trim(),
            Model = o.Model, Vin = o.Vin, Subtotal = sub, VatAmount = o.NetPrice - sub, TotalAmount = o.NetPrice,
            Status = InvoiceStatus.Issued, IssuedAt = DateTime.Now
        };
        db.Invoices.Add(inv);
        await db.SaveChangesAsync();
        return new { inv.InvoiceNo, inv.OrderCode, inv.TotalAmount, inv.VatAmount, status = inv.Status.ToString(), inv.IssuedAt };
    }
}
