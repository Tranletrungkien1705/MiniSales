using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;

namespace MiniSales.Services;

public record CreateDeliveryOrderDto(
    string OrderCode,
    string RecipientName,
    string RecipientPhone,
    string DeliveryAddress,
    string? TransporterName,
    string? PlateNo,
    DateTime? DeliveryExpectedDate,
    string? Remark
);

public record CompleteDeliveryOrderDto(
    string? HandoverNote,
    DateTime? ActualDeliveredAt,
    int OdoKm = 10,
    int KeyCount = 2
);

public record CancelDeliveryOrderDto(
    string? Reason
);

public interface IDeliveryOrderService
{
    Task<object> CreateAsync(CreateDeliveryOrderDto dto);
    Task<object> ListAsync(string? status, string? dealer, string? orderCode, int page = 1, int pageSize = 500);
    Task<object?> DetailAsync(string doNo);
    Task<object?> ApproveAsync(string doNo);
    Task<object?> DispatchAsync(string doNo);
    Task<object?> CompleteAsync(string doNo, CompleteDeliveryOrderDto dto);
    Task<object?> MarkFailedAsync(string doNo, string reason);
    Task<object?> RescheduleAsync(string doNo, DateTime? newExpectedDate, string? note);
    Task<object?> CancelAsync(string doNo, string? reason);
    Task<object> StatsAsync();
}

public sealed class DeliveryOrderService(AppDbContext db, ITenantContext tenant) : IDeliveryOrderService
{
    private Guid Org => tenant.OrgId;

    private void AddAudit(string code, string action, string? fromSt, string? toSt, string detail)
    {
        db.AuditLogs.Add(new AuditLog
        {
            OrgId = Org, EntityType = "DeliveryOrder", EntityCode = code, Action = action,
            FromStatus = fromSt, ToStatus = toSt, Actor = "logistics", Detail = detail, CreatedAt = DateTime.Now
        });
    }

    public async Task<object> CreateAsync(CreateDeliveryOrderDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.OrderCode))
            throw new InvalidOperationException("OrderCode không được để trống.");
        if (string.IsNullOrWhiteSpace(dto.RecipientName))
            throw new InvalidOperationException("RecipientName (tên người nhận/tài xế) không được để trống.");
        if (string.IsNullOrWhiteSpace(dto.RecipientPhone))
            throw new InvalidOperationException("RecipientPhone (SĐT người nhận) không được để trống.");
        if (string.IsNullOrWhiteSpace(dto.DeliveryAddress))
            throw new InvalidOperationException("DeliveryAddress (địa điểm giao/kho xuất) không được để trống.");

        var orderCode = dto.OrderCode.Trim().ToUpperInvariant();
        var order = await db.Orders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == orderCode);
        if (order is null)
            throw new InvalidOperationException($"Không tìm thấy hợp đồng bán xe mã '{dto.OrderCode}'.");

        if (order.Status is SalesStatus.Cancelled or SalesStatus.CancelRequested or SalesStatus.Closed or SalesStatus.ReturnRequested or SalesStatus.Returned)
            throw new InvalidOperationException($"Hợp đồng đang ở trạng thái {order.Status} — không thể lập lệnh giao xe.");
        if (order.Status == SalesStatus.Delivered)
            throw new InvalidOperationException("Hợp đồng đã hoàn thành giao xe trước đó.");
        if (order.Status is SalesStatus.Draft or SalesStatus.Signed)
            throw new InvalidOperationException("Hợp đồng chưa đặt cọc hoặc thanh toán — không thể lập lệnh giao xe.");
        if (string.IsNullOrWhiteSpace(order.Vin))
            throw new InvalidOperationException("Hợp đồng chưa được gán số khung VIN — không thể lập lệnh giao xe.");

        var masterVin = await db.MasterVinUnits.FirstOrDefaultAsync(v => v.OrgId == Org && v.Vin == order.Vin);
        if (masterVin is not null && masterVin.PdiStatus == "Failed")
            throw new InvalidOperationException($"Xe số khung {order.Vin} chưa đạt kiểm định PDI — không thể lập lệnh xuất kho.");

        var hasActive = await db.DeliveryOrders.AnyAsync(x =>
            x.OrgId == Org && x.OrderId == order.Id &&
            (x.Status == DeliveryOrderStatus.Pending || x.Status == DeliveryOrderStatus.Approved || x.Status == DeliveryOrderStatus.InTransit || x.Status == DeliveryOrderStatus.Rescheduled));
        if (hasActive)
            throw new InvalidOperationException($"Hợp đồng {order.Code} đã có lệnh giao xe đang chờ xử lý.");

        var doNo = CodeGen.Next("DO");
        var item = new DeliveryOrder
        {
            OrgId = Org,
            DeliveryOrderNo = doNo,
            OrderId = order.Id,
            OrderCode = order.Code,
            DealerCode = order.DealerCode,
            CustomerName = order.CustomerName,
            Phone = order.Phone,
            Vin = order.Vin,
            Model = order.Model,
            RecipientName = dto.RecipientName.Trim(),
            RecipientPhone = dto.RecipientPhone.Trim(),
            DeliveryAddress = dto.DeliveryAddress.Trim(),
            TransporterName = dto.TransporterName?.Trim(),
            PlateNo = dto.PlateNo?.Trim().ToUpperInvariant(),
            PdiPassed = masterVin?.PdiStatus != "Failed",
            DeliveryExpectedDate = dto.DeliveryExpectedDate,
            Status = DeliveryOrderStatus.Pending,
            Remark = dto.Remark?.Trim(),
            CreatedAt = DateTime.Now
        };

        db.DeliveryOrders.Add(item);
        AddAudit(doNo, "Create", null, item.Status.ToString(), $"Lập lệnh giao xe cho HĐ {order.Code}, VIN {order.Vin}");
        await db.SaveChangesAsync();

        return new
        {
            deliveryOrderNo = item.DeliveryOrderNo,
            orderCode = item.OrderCode,
            customerName = item.CustomerName,
            vin = item.Vin,
            model = item.Model,
            recipientName = item.RecipientName,
            deliveryAddress = item.DeliveryAddress,
            status = item.Status.ToString(),
            createdAt = item.CreatedAt
        };
    }

    public async Task<object> ListAsync(string? status, string? dealer, string? orderCode, int page = 1, int pageSize = 500)
    {
        var q = db.DeliveryOrders.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<DeliveryOrderStatus>(status, true, out var st))
            q = q.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer))
            q = q.Where(x => x.DealerCode == dealer.Trim());
        if (!string.IsNullOrWhiteSpace(orderCode))
        {
            var code = orderCode.Trim().ToUpperInvariant();
            q = q.Where(x => x.OrderCode == code);
        }

        var totalCount = await q.CountAsync();
        var size = Math.Clamp(pageSize, 1, 500);
        var pg = Math.Max(1, page);

        var items = await q.OrderByDescending(x => x.Id).Skip((pg - 1) * size).Take(size).Select(x => new
        {
            x.DeliveryOrderNo,
            x.OrderCode,
            x.DealerCode,
            x.CustomerName,
            x.Phone,
            x.Vin,
            x.Model,
            x.RecipientName,
            x.RecipientPhone,
            x.DeliveryAddress,
            x.TransporterName,
            x.PlateNo,
            x.PdiPassed,
            x.OdoKm,
            x.KeyCount,
            status = x.Status.ToString(),
            x.DeliveryExpectedDate,
            x.DeliveredAt,
            x.CreatedAt,
            x.ApprovedAt,
            x.DispatchedAt
        }).AsNoTracking().ToListAsync();

        return new { count = items.Count, totalCount, page = pg, pageSize = size, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size)), items };
    }

    private async Task<DeliveryOrder?> GetByNo(string doNo)
    {
        var code = doNo.Trim().ToUpperInvariant();
        return await db.DeliveryOrders.FirstOrDefaultAsync(x => x.OrgId == Org && x.DeliveryOrderNo == code);
    }

    public async Task<object?> DetailAsync(string doNo)
    {
        var item = await GetByNo(doNo);
        if (item is null) return null;

        var order = await db.Orders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == item.OrderId);

        return new
        {
            item.DeliveryOrderNo,
            item.OrderCode,
            item.DealerCode,
            item.CustomerName,
            item.Phone,
            item.Vin,
            item.Model,
            item.RecipientName,
            item.RecipientPhone,
            item.DeliveryAddress,
            item.TransporterName,
            item.PlateNo,
            item.PdiPassed,
            item.OdoKm,
            item.KeyCount,
            item.DeliveryExpectedDate,
            item.DeliveredAt,
            status = item.Status.ToString(),
            item.Remark,
            item.HandoverNote,
            item.CreatedAt,
            item.ApprovedAt,
            item.DispatchedAt,
            item.CancelledAt,
            orderInfo = order is null ? null : new
            {
                order.NetPrice,
                order.Paid,
                outstanding = order.NetPrice - order.Paid,
                orderStatus = order.Status.ToString()
            }
        };
    }

    public async Task<object?> ApproveAsync(string doNo)
    {
        var item = await GetByNo(doNo);
        if (item is null) return null;

        if (item.Status != DeliveryOrderStatus.Pending)
            throw new InvalidOperationException($"Lệnh giao xe {item.DeliveryOrderNo} không ở trạng thái Chờ duyệt (hiện tại: {item.Status}).");

        var prev = item.Status.ToString();
        item.Status = DeliveryOrderStatus.Approved;
        item.ApprovedAt = DateTime.Now;
        AddAudit(item.DeliveryOrderNo, "Approve", prev, item.Status.ToString(), "Duyệt xuất kho lệnh giao xe");
        await db.SaveChangesAsync();

        return new
        {
            item.DeliveryOrderNo,
            item.OrderCode,
            status = item.Status.ToString(),
            item.ApprovedAt
        };
    }

    public async Task<object?> DispatchAsync(string doNo)
    {
        var item = await GetByNo(doNo);
        if (item is null) return null;

        if (item.Status is not (DeliveryOrderStatus.Approved or DeliveryOrderStatus.Rescheduled))
            throw new InvalidOperationException($"Lệnh giao xe {item.DeliveryOrderNo} phải ở trạng thái Đã duyệt (Approved) hoặc Hẹn giao lại (Rescheduled) mới có thể xuất bãi.");

        var prev = item.Status.ToString();
        item.Status = DeliveryOrderStatus.InTransit;
        item.DispatchedAt = DateTime.Now;

        if (!string.IsNullOrWhiteSpace(item.Vin))
        {
            var mv = await db.MasterVinUnits.FirstOrDefaultAsync(v => v.OrgId == Org && v.Vin == item.Vin);
            if (mv != null) mv.UnitStatus = "InDelivery";
        }

        AddAudit(item.DeliveryOrderNo, "Dispatch", prev, item.Status.ToString(), "Xuất bãi vận chuyển xe");
        await db.SaveChangesAsync();

        return new
        {
            item.DeliveryOrderNo,
            item.OrderCode,
            status = item.Status.ToString(),
            item.DispatchedAt
        };
    }

    public async Task<object?> CompleteAsync(string doNo, CompleteDeliveryOrderDto dto)
    {
        var item = await GetByNo(doNo);
        if (item is null) return null;

        if (item.Status is not (DeliveryOrderStatus.Approved or DeliveryOrderStatus.InTransit or DeliveryOrderStatus.Rescheduled))
            throw new InvalidOperationException($"Lệnh giao xe {item.DeliveryOrderNo} phải được Duyệt (Approved), Đang vận chuyển (InTransit) hoặc Hẹn giao lại (Rescheduled) trước khi bàn giao xe (hiện tại: {item.Status}).");

        var order = await db.Orders.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == item.OrderId);
        if (order is null)
            throw new InvalidOperationException("Không tìm thấy hợp đồng bán xe liên kết.");

        if (order.Status is SalesStatus.Cancelled or SalesStatus.CancelRequested or SalesStatus.Closed or SalesStatus.ReturnRequested or SalesStatus.Returned)
            throw new InvalidOperationException($"Hợp đồng {order.Code} đang ở trạng thái {order.Status} — không thể hoàn tất bàn giao xe.");

        if (order.Status != SalesStatus.Paid && order.Paid < order.NetPrice && !order.HasBankGuarantee)
            throw new InvalidOperationException($"Hợp đồng {order.Code} chưa thanh toán đủ (đã nộp {order.Paid:N0}/{order.NetPrice:N0} đ) và chưa có Thư bảo lãnh Ngân hàng — chưa đủ điều kiện xuất kho bàn giao xe.");

        var deliveredTime = dto.ActualDeliveredAt ?? DateTime.Now;
        var prev = item.Status.ToString();
        item.Status = DeliveryOrderStatus.Delivered;
        item.DeliveredAt = deliveredTime;
        item.OdoKm = dto.OdoKm;
        item.KeyCount = dto.KeyCount;
        item.HandoverNote = string.IsNullOrWhiteSpace(dto.HandoverNote) ? "Đã bàn giao xe và hồ sơ" : dto.HandoverNote.Trim();

        order.Status = SalesStatus.Delivered;
        order.DeliveredAt = deliveredTime;

        if (!string.IsNullOrWhiteSpace(order.Vin))
        {
            var units = await db.MasterVinUnits.Where(v => v.OrgId == Org && (v.Vin == order.Vin || v.ReservedOrderCode == order.Code)).ToListAsync();
            foreach (var mv in units) mv.UnitStatus = "Sold";
        }

        AddAudit(item.DeliveryOrderNo, "Complete", prev, item.Status.ToString(), $"Bàn giao thành công cho HĐ {order.Code} (ODO {item.OdoKm} km)");
        await db.SaveChangesAsync();

        return new
        {
            item.DeliveryOrderNo,
            item.OrderCode,
            orderStatus = order.Status.ToString(),
            status = item.Status.ToString(),
            item.Vin,
            item.DeliveredAt,
            item.HandoverNote
        };
    }

    public async Task<object?> MarkFailedAsync(string doNo, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Cần nhập lý do giao xe thất bại / khách từ chối nhận.");
        var item = await GetByNo(doNo);
        if (item is null) return null;
        if (item.Status is not (DeliveryOrderStatus.Approved or DeliveryOrderStatus.InTransit or DeliveryOrderStatus.Rescheduled))
            throw new InvalidOperationException($"Chỉ lệnh đang Approved/InTransit/Rescheduled mới ghi nhận Giao thất bại (hiện tại: {item.Status}).");

        var prev = item.Status.ToString();
        item.Status = DeliveryOrderStatus.DeliveryFailed;
        item.Remark = string.IsNullOrWhiteSpace(item.Remark) ? $"[Thất bại: {reason.Trim()}]" : $"{item.Remark} | [Thất bại: {reason.Trim()}]";
        if (!string.IsNullOrWhiteSpace(item.Vin))
        {
            var mv = await db.MasterVinUnits.FirstOrDefaultAsync(v => v.OrgId == Org && v.Vin == item.Vin);
            if (mv != null) mv.UnitStatus = "Reserved";
        }
        AddAudit(item.DeliveryOrderNo, "DeliveryFailed", prev, item.Status.ToString(), reason.Trim());
        await db.SaveChangesAsync();
        return new { item.DeliveryOrderNo, status = item.Status.ToString(), item.Remark };
    }

    public async Task<object?> RescheduleAsync(string doNo, DateTime? newExpectedDate, string? note)
    {
        var item = await GetByNo(doNo);
        if (item is null) return null;
        if (item.Status != DeliveryOrderStatus.DeliveryFailed)
            throw new InvalidOperationException($"Chỉ lệnh Giao thất bại (DeliveryFailed) mới được hẹn lịch giao lại.");

        var prev = item.Status.ToString();
        item.Status = DeliveryOrderStatus.Rescheduled;
        item.DeliveryExpectedDate = newExpectedDate ?? DateTime.Now.AddDays(2);
        if (!string.IsNullOrWhiteSpace(note))
            item.Remark = string.IsNullOrWhiteSpace(item.Remark) ? $"[Hẹn lại: {note.Trim()}]" : $"{item.Remark} | [Hẹn lại: {note.Trim()}]";
        AddAudit(item.DeliveryOrderNo, "Reschedule", prev, item.Status.ToString(), $"Hẹn giao lại ngày {item.DeliveryExpectedDate:dd/MM/yyyy}");
        await db.SaveChangesAsync();
        return new { item.DeliveryOrderNo, status = item.Status.ToString(), item.DeliveryExpectedDate, item.Remark };
    }

    public async Task<object?> CancelAsync(string doNo, string? reason)
    {
        var item = await GetByNo(doNo);
        if (item is null) return null;

        if (item.Status == DeliveryOrderStatus.Delivered)
            throw new InvalidOperationException($"Lệnh giao xe {item.DeliveryOrderNo} đã hoàn thành bàn giao — không thể hủy.");
        if (item.Status == DeliveryOrderStatus.Cancelled)
            throw new InvalidOperationException($"Lệnh giao xe {item.DeliveryOrderNo} đã bị hủy trước đó.");

        var prev = item.Status.ToString();
        item.Status = DeliveryOrderStatus.Cancelled;
        item.CancelledAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(reason))
            item.Remark = string.IsNullOrWhiteSpace(item.Remark)
                ? $"[Hủy: {reason.Trim()}]"
                : $"{item.Remark} [Hủy: {reason.Trim()}]";

        if (!string.IsNullOrWhiteSpace(item.Vin))
        {
            var mv = await db.MasterVinUnits.FirstOrDefaultAsync(v => v.OrgId == Org && v.Vin == item.Vin);
            if (mv != null && string.Equals(mv.UnitStatus, "InDelivery", StringComparison.OrdinalIgnoreCase))
                mv.UnitStatus = "Reserved";
        }

        AddAudit(item.DeliveryOrderNo, "Cancel", prev, item.Status.ToString(), reason ?? "Hủy lệnh giao xe");
        await db.SaveChangesAsync();

        return new
        {
            item.DeliveryOrderNo,
            status = item.Status.ToString(),
            item.CancelledAt,
            item.Remark
        };
    }

    public async Task<object> StatsAsync()
    {
        var q = db.DeliveryOrders.Where(x => x.OrgId == Org);
        return new
        {
            total = await q.CountAsync(),
            pending = await q.CountAsync(x => x.Status == DeliveryOrderStatus.Pending),
            approved = await q.CountAsync(x => x.Status == DeliveryOrderStatus.Approved),
            inTransit = await q.CountAsync(x => x.Status == DeliveryOrderStatus.InTransit),
            delivered = await q.CountAsync(x => x.Status == DeliveryOrderStatus.Delivered),
            cancelled = await q.CountAsync(x => x.Status == DeliveryOrderStatus.Cancelled)
        };
    }
}
