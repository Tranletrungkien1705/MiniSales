using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;

namespace MiniSales.Services;

public record CreateDealerOrderItemDto(
    string Model,
    string? SpecCode,
    string? ColorCode,
    int RequestedQuantity,
    decimal UnitPrice,
    string? Remark
);

public record CreateDealerOrderDto(
    string DealerCode,
    string? DealerName,
    string? OrderType,
    string OrderMonth,
    string? SalesPolicyCode,
    string? Remark,
    List<CreateDealerOrderItemDto>? Items
);

public record ApproveItemQtyDto(
    string Model,
    string? ColorCode,
    int ApprovedQuantity
);

public record ApproveDealerOrderDto(
    List<ApproveItemQtyDto>? ItemQuantities,
    string? Remark
);

public record RejectDealerOrderDto(string Reason);
public record CancelDealerOrderDto(string? Reason);

public interface IDealerOrderService
{
    Task<object> CreateAsync(CreateDealerOrderDto dto);
    Task<object> ListAsync(string? status, string? dealer, string? orderType, string? month, int page = 1, int pageSize = 500);
    Task<object?> DetailAsync(string orderNo);
    Task<object?> Approve1Async(string orderNo, ApproveDealerOrderDto? dto);
    Task<object?> CreditOverrideAsync(string orderNo, string reason, string? actor = null);
    Task<object?> Approve2Async(string orderNo);
    Task<object?> AllocateVinsAsync(string orderNo, List<string> vins);
    Task<object?> DispatchAsync(string orderNo);
    Task<object?> CompleteAsync(string orderNo);
    Task<object?> RejectAsync(string orderNo, RejectDealerOrderDto dto);
    Task<object?> CancelAsync(string orderNo, CancelDealerOrderDto? dto);
    Task<object> StatsAsync();
}

public sealed class DealerOrderService(AppDbContext db, ITenantContext tenant) : IDealerOrderService
{
    private Guid Org => tenant.OrgId;

    private void AddAudit(string code, string action, string? fromSt, string? toSt, string detail)
    {
        db.AuditLogs.Add(new AuditLog
        {
            OrgId = Org, EntityType = "DealerOrder", EntityCode = code, Action = action,
            FromStatus = fromSt, ToStatus = toSt, Actor = "b2b-planner", Detail = detail, CreatedAt = DateTime.Now
        });
    }

    public async Task<object> CreateAsync(CreateDealerOrderDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.DealerCode))
            throw new InvalidOperationException("DealerCode không được để trống.");
        if (string.IsNullOrWhiteSpace(dto.OrderMonth))
            throw new InvalidOperationException("OrderMonth (tháng đặt xe, định dạng yyyy-MM) không được để trống.");
        if (dto.Items is null || dto.Items.Count == 0)
            throw new InvalidOperationException("Đơn đặt hàng phải có ít nhất 1 dòng xe đặt.");

        var orderMonth = dto.OrderMonth.Trim();
        var orderType = string.Equals(dto.OrderType, "Unplan", StringComparison.OrdinalIgnoreCase)
            ? DealerOrderType.Unplan
            : DealerOrderType.Plan;

        var policy = dto.SalesPolicyCode?.Trim();
        if (string.IsNullOrWhiteSpace(policy))
            policy = orderType == DealerOrderType.Plan ? "CSC" : "STANDARD";

        var orderNo = CodeGen.Next("ORD");
        var items = new List<DealerOrderItem>();
        int totalQty = 0;
        decimal totalAmount = 0m;

        foreach (var it in dto.Items)
        {
            if (string.IsNullOrWhiteSpace(it.Model))
                throw new InvalidOperationException("Tên model xe trong danh sách không được để trống.");
            if (it.RequestedQuantity <= 0)
                throw new InvalidOperationException($"Số lượng đặt cho xe {it.Model} phải lớn hơn 0 (nhập: {it.RequestedQuantity}).");
            if (it.UnitPrice < 0)
                throw new InvalidOperationException($"Đơn giá xe {it.Model} không được âm.");

            var lineAmount = it.RequestedQuantity * it.UnitPrice;
            totalQty += it.RequestedQuantity;
            totalAmount += lineAmount;

            items.Add(new DealerOrderItem
            {
                Model = it.Model.Trim(),
                SpecCode = it.SpecCode?.Trim(),
                ColorCode = it.ColorCode?.Trim(),
                RequestedQuantity = it.RequestedQuantity,
                ApprovedQuantity = 0,
                UnitPrice = it.UnitPrice,
                TotalAmount = lineAmount,
                Remark = it.Remark?.Trim()
            });
        }

        var dealerCode = dto.DealerCode.Trim().ToUpperInvariant();
        var masterDealer = await db.MasterDealers.FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == dealerCode);

        var order = new DealerOrder
        {
            OrgId = Org,
            OrderNo = orderNo,
            DealerCode = dealerCode,
            DealerName = !string.IsNullOrWhiteSpace(dto.DealerName) ? dto.DealerName.Trim() : (masterDealer?.DealerName ?? dealerCode),
            OrderType = orderType,
            OrderMonth = orderMonth,
            SalesPolicyCode = policy,
            Status = DealerOrderStatus.Pending,
            TotalQuantity = totalQty,
            TotalAmount = totalAmount,
            Remark = dto.Remark?.Trim(),
            CreatedAt = DateTime.Now,
            Items = items
        };

        db.DealerOrders.Add(order);
        AddAudit(orderNo, "Create", null, order.Status.ToString(), $"Đại lý {dealerCode} đặt {totalQty} xe ({totalAmount:N0} đ)");
        await db.SaveChangesAsync();

        return new
        {
            orderNo = order.OrderNo,
            dealerCode = order.DealerCode,
            dealerName = order.DealerName,
            orderType = order.OrderType.ToString(),
            orderMonth = order.OrderMonth,
            salesPolicyCode = order.SalesPolicyCode,
            status = order.Status.ToString(),
            totalQuantity = order.TotalQuantity,
            totalAmount = order.TotalAmount,
            itemCount = order.Items.Count,
            createdAt = order.CreatedAt
        };
    }

    public async Task<object> ListAsync(string? status, string? dealer, string? orderType, string? month, int page = 1, int pageSize = 500)
    {
        var q = db.DealerOrders.Where(x => x.OrgId == Org);

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<DealerOrderStatus>(status, true, out var st))
            q = q.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer))
            q = q.Where(x => x.DealerCode == dealer.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(orderType) && Enum.TryParse<DealerOrderType>(orderType, true, out var ot))
            q = q.Where(x => x.OrderType == ot);
        if (!string.IsNullOrWhiteSpace(month))
            q = q.Where(x => x.OrderMonth == month.Trim());

        var totalCount = await q.CountAsync();
        var size = Math.Clamp(pageSize, 1, 500);
        var pg = Math.Max(1, page);

        var items = await q.OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size).Select(x => new
        {
            x.OrderNo,
            x.DealerCode,
            x.DealerName,
            orderType = x.OrderType.ToString(),
            x.OrderMonth,
            x.SalesPolicyCode,
            status = x.Status.ToString(),
            x.TotalQuantity,
            x.TotalAmount,
            x.CreatedAt,
            x.Approved1At,
            x.Approved2At
        }).AsNoTracking().ToListAsync();

        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }

    private async Task<DealerOrder?> GetByNo(string orderNo)
    {
        var code = orderNo.Trim().ToUpperInvariant();
        return await db.DealerOrders
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.OrgId == Org && x.OrderNo == code);
    }

    public async Task<object?> DetailAsync(string orderNo)
    {
        var item = await GetByNo(orderNo);
        if (item is null) return null;

        return new
        {
            item.OrderNo,
            item.DealerCode,
            item.DealerName,
            orderType = item.OrderType.ToString(),
            item.OrderMonth,
            item.SalesPolicyCode,
            status = item.Status.ToString(),
            item.TotalQuantity,
            item.TotalAmount,
            item.Remark,
            item.RejectReason,
            item.CreatedAt,
            item.Approved1At,
            item.Approved2At,
            item.CancelledAt,
            items = item.Items.Select(it => new
            {
                it.Id,
                it.Model,
                it.SpecCode,
                it.ColorCode,
                it.RequestedQuantity,
                it.ApprovedQuantity,
                it.UnitPrice,
                it.TotalAmount,
                it.Remark
            }).ToList()
        };
    }

    public async Task<object?> Approve1Async(string orderNo, ApproveDealerOrderDto? dto)
    {
        var item = await GetByNo(orderNo);
        if (item is null) return null;

        if (item.Status != DealerOrderStatus.Pending)
            throw new InvalidOperationException($"Đơn hàng {item.OrderNo} không ở trạng thái Chờ duyệt (hiện tại: {item.Status}).");

        if (dto?.ItemQuantities is not null && dto.ItemQuantities.Count > 0)
        {
            foreach (var line in item.Items)
                line.ApprovedQuantity = line.RequestedQuantity;

            foreach (var approvedLine in dto.ItemQuantities)
            {
                var matched = item.Items.FirstOrDefault(i =>
                    string.Equals(i.Model, approvedLine.Model, StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrEmpty(approvedLine.ColorCode) || string.Equals(i.ColorCode, approvedLine.ColorCode, StringComparison.OrdinalIgnoreCase)));
                if (matched != null)
                {
                    if (approvedLine.ApprovedQuantity < 0)
                        throw new InvalidOperationException($"Số lượng duyệt cho xe {matched.Model} không được âm.");
                    if (approvedLine.ApprovedQuantity > matched.RequestedQuantity)
                        throw new InvalidOperationException($"Số lượng duyệt ({approvedLine.ApprovedQuantity}) vượt quá số lượng đặt ({matched.RequestedQuantity}) cho xe {matched.Model}.");
                    matched.ApprovedQuantity = approvedLine.ApprovedQuantity;
                }
            }
        }
        else
        {
            foreach (var line in item.Items)
                line.ApprovedQuantity = line.RequestedQuantity;
        }

        // Recalculate item & header totals immediately in DB
        foreach (var line in item.Items)
            line.TotalAmount = line.ApprovedQuantity * line.UnitPrice;

        item.TotalQuantity = item.Items.Sum(i => i.ApprovedQuantity);
        item.TotalAmount = item.Items.Sum(i => i.TotalAmount);

        var dealer = await db.MasterDealers.FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == item.DealerCode);
        var availableCredit = dealer != null ? Math.Max(0m, dealer.CreditLimit - dealer.CurrentReceivable) : decimal.MaxValue;
        var overCredit = dealer != null && (dealer.IsCreditBlocked || (dealer.CreditLimit > 0 && item.TotalAmount > availableCredit));

        item.Status = overCredit ? DealerOrderStatus.CreditHold : DealerOrderStatus.Approved1;
        item.Approved1At = DateTime.Now;
        if (overCredit)
        {
            var holdReason = dealer!.IsCreditBlocked
                ? "[CreditHold: đại lý đang bị khóa tín dụng]"
                : $"[CreditHold: vượt hạn mức khả dụng {availableCredit:N0} đ]";
            item.Remark = string.IsNullOrWhiteSpace(item.Remark)
                ? holdReason
                : $"{item.Remark} | {holdReason}";
        }
        else if (!string.IsNullOrWhiteSpace(dto?.Remark))
        {
            item.Remark = string.IsNullOrWhiteSpace(item.Remark)
                ? dto.Remark.Trim()
                : $"{item.Remark} | Duyệt C1: {dto.Remark.Trim()}";
        }

        AddAudit(item.OrderNo, "Approve1", "Pending", item.Status.ToString(), $"Duyệt C1: {item.TotalQuantity} xe ({item.TotalAmount:N0} đ)");
        await db.SaveChangesAsync();

        return new
        {
            item.OrderNo,
            item.DealerCode,
            status = item.Status.ToString(),
            item.Approved1At,
            item.TotalQuantity,
            item.TotalAmount,
            creditHold = overCredit,
            availableCredit = dealer?.CreditLimit - dealer?.CurrentReceivable,
            approvedItems = item.Items.Select(i => new
            {
                i.Model,
                i.ColorCode,
                i.RequestedQuantity,
                i.ApprovedQuantity,
                i.TotalAmount
            }).ToList()
        };
    }

    public async Task<object?> CreditOverrideAsync(string orderNo, string reason, string? actor = null)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Cần nhập lý do mở khóa CreditHold.");
        var item = await GetByNo(orderNo);
        if (item is null) return null;
        if (item.Status != DealerOrderStatus.CreditHold)
            throw new InvalidOperationException($"Đơn hàng {item.OrderNo} không ở trạng thái CreditHold.");

        item.Status = DealerOrderStatus.Approved1;
        item.Remark = $"{item.Remark} | [CreditOverride ({actor ?? "cfo@minisales.local"}): {reason.Trim()}]";
        AddAudit(item.OrderNo, "CreditOverride", "CreditHold", "Approved1", reason.Trim());
        await db.SaveChangesAsync();
        return new { item.OrderNo, status = item.Status.ToString(), item.Remark };
    }

    public async Task<object?> Approve2Async(string orderNo)
    {
        var item = await GetByNo(orderNo);
        if (item is null) return null;

        if (item.Status != DealerOrderStatus.Approved1)
            throw new InvalidOperationException($"Đơn hàng {item.OrderNo} phải qua Duyệt cấp 1 (Approved1) trước khi chốt duyệt cấp 2 (hiện tại: {item.Status}).");

        foreach (var line in item.Items)
            line.TotalAmount = line.ApprovedQuantity * line.UnitPrice;

        item.TotalQuantity = item.Items.Sum(i => i.ApprovedQuantity);
        item.TotalAmount = item.Items.Sum(i => i.TotalAmount);
        if (item.TotalQuantity <= 0) throw new InvalidOperationException($"Đơn hàng {item.OrderNo} không còn xe nào được duyệt.");
        var dealer = await db.MasterDealers.FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == item.DealerCode);
        // Đơn khác của đại lý có thể đã dùng hết hạn mức sau khi đơn này qua cấp 1.
        if (dealer is { CreditLimit: > 0 } && item.Remark?.Contains("[CreditOverride") != true && (dealer.IsCreditBlocked || item.TotalAmount > dealer.CreditLimit - dealer.CurrentReceivable))
            throw new InvalidOperationException($"Đại lý {item.DealerCode} chỉ còn hạn mức {Math.Max(0m, dealer.CreditLimit - dealer.CurrentReceivable):N0} đ, đơn này {item.TotalAmount:N0} đ. Thu bớt nợ hoặc duyệt lại hạn mức.");
        item.Status = DealerOrderStatus.Approved2;
        item.Approved2At = DateTime.Now;

        if (dealer != null) dealer.CurrentReceivable += item.TotalAmount;

        AddAudit(item.OrderNo, "Approve2", "Approved1", "Approved2", $"Chốt duyệt C2: {item.TotalQuantity} xe ({item.TotalAmount:N0} đ)");
        await db.SaveChangesAsync();

        return new
        {
            item.OrderNo,
            item.DealerCode,
            status = item.Status.ToString(),
            item.Approved2At,
            totalQuantity = item.TotalQuantity,
            totalAmount = item.TotalAmount
        };
    }

    public async Task<object?> AllocateVinsAsync(string orderNo, List<string> vins)
    {
        var item = await GetByNo(orderNo);
        if (item is null) return null;
        if (item.Status != DealerOrderStatus.Approved2)
            throw new InvalidOperationException($"Đơn Đại lý phải chốt Approved2 trước khi phân bổ VIN.");
        if (vins is null || vins.Count == 0)
            throw new InvalidOperationException("Cần chọn ít nhất 1 số khung VIN phân bổ.");

        var normVins = vins.Select(v => v.Trim().ToUpperInvariant()).Where(v => v.Length > 0).Distinct().ToList();
        if (normVins.Count == 0 || normVins.Count > item.TotalQuantity)
            throw new InvalidOperationException($"Đơn {item.OrderNo} được duyệt {item.TotalQuantity} xe, không thể phân bổ {normVins.Count} số khung.");
        var taken = await db.Orders.Where(o => o.OrgId == Org && o.Vin != null && normVins.Contains(o.Vin) && o.Status != SalesStatus.Cancelled && o.Status != SalesStatus.Returned).Select(o => o.Vin).FirstOrDefaultAsync();
        if (taken is not null) throw new InvalidOperationException($"VIN {taken} đang gắn với một đơn bán lẻ.");
        var stockVins = await db.MasterVinUnits.Where(v => v.OrgId == Org && normVins.Contains(v.Vin)).ToListAsync();
        foreach (var v in stockVins)
        {
            if (v.UnitStatus != "Available") throw new InvalidOperationException($"VIN {v.Vin} đang ở trạng thái {v.UnitStatus}.");
            v.UnitStatus = "Reserved";
            v.ReservedOrderCode = item.OrderNo;
        }
        item.Status = DealerOrderStatus.VinAllocated;
        item.Remark = $"{item.Remark} | [VIN: {string.Join(", ", normVins)}]";
        AddAudit(item.OrderNo, "AllocateVins", "Approved2", "VinAllocated", $"Phân bổ {normVins.Count} VIN: {string.Join(", ", normVins)}");
        await db.SaveChangesAsync();
        return new { item.OrderNo, status = item.Status.ToString(), allocatedVins = normVins };
    }

    public async Task<object?> DispatchAsync(string orderNo)
    {
        var item = await GetByNo(orderNo);
        if (item is null) return null;
        if (item.Status is not (DealerOrderStatus.Approved2 or DealerOrderStatus.VinAllocated))
            throw new InvalidOperationException($"Chỉ đơn Approved2/VinAllocated mới được xuất kho B2B.");
        var prev = item.Status.ToString();
        item.Status = DealerOrderStatus.Dispatched;
        var linkedVins = await db.MasterVinUnits.Where(v => v.OrgId == Org && v.ReservedOrderCode == item.OrderNo).ToListAsync();
        foreach (var v in linkedVins) v.UnitStatus = "InDelivery";
        AddAudit(item.OrderNo, "Dispatch", prev, "Dispatched", "Xuất kho lô xe đại lý B2B");
        await db.SaveChangesAsync();
        return new { item.OrderNo, status = item.Status.ToString() };
    }

    public async Task<object?> CompleteAsync(string orderNo)
    {
        var item = await GetByNo(orderNo);
        if (item is null) return null;
        if (item.Status is not (DealerOrderStatus.Dispatched or DealerOrderStatus.VinAllocated))
            throw new InvalidOperationException($"Đơn phải ở trạng thái Dispatched hoặc VinAllocated mới được hoàn tất.");
        var prev = item.Status.ToString();
        item.Status = DealerOrderStatus.Completed;
        var linkedVins = await db.MasterVinUnits.Where(v => v.OrgId == Org && v.ReservedOrderCode == item.OrderNo).ToListAsync();
        foreach (var v in linkedVins) v.UnitStatus = "Sold";
        AddAudit(item.OrderNo, "Complete", prev, "Completed", "Đại lý đã nhận đủ lô xe B2B");
        await db.SaveChangesAsync();
        return new { item.OrderNo, status = item.Status.ToString() };
    }

    public async Task<object?> RejectAsync(string orderNo, RejectDealerOrderDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new InvalidOperationException("Cần cung cấp lý do từ chối duyệt đơn hàng.");

        var item = await GetByNo(orderNo);
        if (item is null) return null;

        if (item.Status is not (DealerOrderStatus.Pending or DealerOrderStatus.Approved1 or DealerOrderStatus.CreditHold))
            throw new InvalidOperationException($"Đơn hàng {item.OrderNo} ở trạng thái {item.Status} — không thể từ chối.");

        var prev = item.Status.ToString();
        item.Status = DealerOrderStatus.Rejected;
        item.RejectReason = dto.Reason.Trim();
        AddAudit(item.OrderNo, "Reject", prev, "Rejected", item.RejectReason);
        await db.SaveChangesAsync();

        return new
        {
            item.OrderNo,
            status = item.Status.ToString(),
            item.RejectReason
        };
    }

    public async Task<object?> CancelAsync(string orderNo, CancelDealerOrderDto? dto)
    {
        var item = await GetByNo(orderNo);
        if (item is null) return null;

        if (item.Status is DealerOrderStatus.Approved2 or DealerOrderStatus.VinAllocated or DealerOrderStatus.Dispatched or DealerOrderStatus.Completed or DealerOrderStatus.Rejected)
            throw new InvalidOperationException($"Đơn hàng {item.OrderNo} ở trạng thái {item.Status} — không thể hủy.");
        if (item.Status == DealerOrderStatus.Cancelled)
            throw new InvalidOperationException($"Đơn hàng {item.OrderNo} đã bị hủy trước đó.");

        var prev = item.Status.ToString();
        item.Status = DealerOrderStatus.Cancelled;
        item.CancelledAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(dto?.Reason))
            item.Remark = string.IsNullOrWhiteSpace(item.Remark)
                ? $"[Hủy: {dto.Reason.Trim()}]"
                : $"{item.Remark} [Hủy: {dto.Reason.Trim()}]";

        AddAudit(item.OrderNo, "Cancel", prev, "Cancelled", dto?.Reason ?? "Hủy đơn đặt hàng đại lý");
        await db.SaveChangesAsync();

        return new
        {
            item.OrderNo,
            status = item.Status.ToString(),
            item.CancelledAt,
            item.Remark
        };
    }

    public async Task<object> StatsAsync()
    {
        var q = db.DealerOrders.Where(x => x.OrgId == Org);
        return new
        {
            total = await q.CountAsync(),
            pending = await q.CountAsync(x => x.Status == DealerOrderStatus.Pending),
            approved1 = await q.CountAsync(x => x.Status == DealerOrderStatus.Approved1),
            approved2 = await q.CountAsync(x => x.Status == DealerOrderStatus.Approved2),
            rejected = await q.CountAsync(x => x.Status == DealerOrderStatus.Rejected),
            cancelled = await q.CountAsync(x => x.Status == DealerOrderStatus.Cancelled),
            totalAmount = (await q.Where(x => x.Status == DealerOrderStatus.Approved2).Select(x => x.TotalAmount).ToListAsync()).Sum()
        };
    }
}
