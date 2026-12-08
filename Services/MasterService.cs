using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;

namespace MiniSales.Services;

public record UpsertCustomerDto(string Code, string CustomerType, string FullName, string Phone, string? Email, string? IdentityNo, string? TaxCode, string? CompanyName, string Province, string? Address, string Tier, decimal CreditLimit, decimal CurrentDebt, bool MarketingConsent = true, bool IsActive = true);
public record UpsertModelDto(string ModelCode, string ModelName, string SpecCode, string VariantName, string Segment, string FuelType, string Transmission, int ModelYear, decimal BaseListPrice, decimal FloorPrice, decimal CostPrice, decimal DefaultVatRate = 10m, decimal RegistrationFeeRate = 10m, int WarrantyMonths = 60, bool IsActive = true);
public record UpsertDealerDto(string DealerCode, string DealerName, string ChannelType, string Region, string Tier, string? TaxCode, string? Hotline, string? ManagerName, string? Address, decimal CreditLimit, decimal CurrentReceivable, decimal MinDepositPercent = 10m, bool IsCreditBlocked = false, bool IsActive = true);
public record UpsertSalesRepDto(string StaffCode, string FullName, string Email, string Phone, string DealerCode, string Title, string CommissionTier, decimal BaseCommissionRate, decimal AcceleratorBonusRate, int MonthlyUnitQuota, decimal MonthlyRevenueQuota, decimal MaxDiscountPercent = 5m, bool IsActive = true);
public record UpsertPriceRuleDto(string RuleCode, string RuleName, string PolicyCode, string ModelCode, string ChannelType, decimal RetailListPrice, decimal WholesalePrice, decimal MaxRepDiscountPercent, decimal MaxManagerDiscountPercent, decimal MinDepositPercent, DateTime? EffectiveFrom = null, DateTime? EffectiveTo = null, bool IsActive = true);
public record UpsertVinUnitDto(string Vin, string? EngineNo, string ModelCode, string ModelName, string ColorName, string WarehouseName, int ManufactureYear, string UnitStatus, string PdiStatus, decimal CostPrice, bool IsActive = true);

public interface IMasterService
{
    Task<object> ListCustomersAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateCustomerAsync(UpsertCustomerDto dto);
    Task<object?> UpdateCustomerAsync(long id, UpsertCustomerDto dto);
    Task<bool> DeleteCustomerAsync(long id);

    Task<object> ListModelsAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateModelAsync(UpsertModelDto dto);
    Task<object?> UpdateModelAsync(long id, UpsertModelDto dto);
    Task<bool> DeleteModelAsync(long id);

    Task<object> ListDealersAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateDealerAsync(UpsertDealerDto dto);
    Task<object?> UpdateDealerAsync(long id, UpsertDealerDto dto);
    Task<bool> DeleteDealerAsync(long id);

    Task<object> ListSalesRepsAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateSalesRepAsync(UpsertSalesRepDto dto);
    Task<object?> UpdateSalesRepAsync(long id, UpsertSalesRepDto dto);
    Task<bool> DeleteSalesRepAsync(long id);

    Task<object> ListPriceRulesAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreatePriceRuleAsync(UpsertPriceRuleDto dto);
    Task<object?> UpdatePriceRuleAsync(long id, UpsertPriceRuleDto dto);
    Task<bool> DeletePriceRuleAsync(long id);

    Task<object> ListVinUnitsAsync(string? q, string? status, int page = 1, int pageSize = 25);
    Task<object> CreateVinUnitAsync(UpsertVinUnitDto dto);
    Task<object?> UpdateVinUnitAsync(long id, UpsertVinUnitDto dto);
    Task<bool> DeleteVinUnitAsync(long id);
}

public sealed class MasterService(AppDbContext db, ITenantContext tenant) : IMasterService
{
    private Guid Org => tenant.OrgId;

    private static (int page, int size) NormalizePage(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, 200));

    private static object PageResult<T>(List<T> items, int totalCount, int page, int size) => new
    {
        items,
        totalCount,
        page,
        pageSize = size,
        totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)size))
    };

    private void Audit(string type, string code, string action, string detail)
    {
        db.AuditLogs.Add(new AuditLog
        {
            OrgId = Org, EntityType = type, EntityCode = code, Action = action,
            Actor = "admin", Detail = detail, CreatedAt = DateTime.Now
        });
    }

    // ===== Customers =====
    public async Task<object> ListCustomersAsync(string? q, int page = 1, int pageSize = 25)
    {
        var query = db.MasterCustomers.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.Code, kw) || EF.Functions.ILike(x.FullName, kw) || EF.Functions.ILike(x.Phone, kw) || (x.TaxCode != null && EF.Functions.ILike(x.TaxCode, kw)))
                : query.Where(x => EF.Functions.Like(x.Code, kw) || EF.Functions.Like(x.FullName, kw) || EF.Functions.Like(x.Phone, kw) || (x.TaxCode != null && EF.Functions.Like(x.TaxCode, kw)));
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.Id).Skip((pg - 1) * sz).Take(sz).ToListAsync();
        return PageResult(items, total, pg, sz);
    }

    public async Task<object> CreateCustomerAsync(UpsertCustomerDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.FullName) || string.IsNullOrWhiteSpace(dto.Phone))
            throw new InvalidOperationException("Cần Họ tên và Số điện thoại khách hàng.");
        var code = string.IsNullOrWhiteSpace(dto.Code) ? CodeGen.Next("KH") : dto.Code.Trim().ToUpperInvariant();
        if (await db.MasterCustomers.AnyAsync(x => x.OrgId == Org && x.Code == code))
            throw new InvalidOperationException($"Mã khách hàng '{code}' đã tồn tại.");
        var entity = new MasterCustomer
        {
            OrgId = Org, Code = code, CustomerType = dto.CustomerType, FullName = dto.FullName.Trim(),
            Phone = dto.Phone.Trim(), Email = dto.Email?.Trim(), IdentityNo = dto.IdentityNo?.Trim(),
            TaxCode = dto.TaxCode?.Trim(), CompanyName = dto.CompanyName?.Trim(),
            Province = string.IsNullOrWhiteSpace(dto.Province) ? "Hà Nội" : dto.Province.Trim(),
            Address = dto.Address?.Trim(), Tier = dto.Tier, CreditLimit = dto.CreditLimit, CurrentDebt = dto.CurrentDebt,
            MarketingConsent = dto.MarketingConsent, IsActive = dto.IsActive
        };
        db.MasterCustomers.Add(entity);
        Audit("MasterCustomer", code, "Create", $"Thêm khách hàng {entity.FullName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<object?> UpdateCustomerAsync(long id, UpsertCustomerDto dto)
    {
        var entity = await db.MasterCustomers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return null;
        entity.CustomerType = dto.CustomerType;
        entity.FullName = dto.FullName.Trim();
        entity.Phone = dto.Phone.Trim();
        entity.Email = dto.Email?.Trim();
        entity.IdentityNo = dto.IdentityNo?.Trim();
        entity.TaxCode = dto.TaxCode?.Trim();
        entity.CompanyName = dto.CompanyName?.Trim();
        entity.Province = dto.Province.Trim();
        entity.Address = dto.Address?.Trim();
        entity.Tier = dto.Tier;
        entity.CreditLimit = dto.CreditLimit;
        entity.CurrentDebt = dto.CurrentDebt;
        entity.MarketingConsent = dto.MarketingConsent;
        entity.IsActive = dto.IsActive;
        Audit("MasterCustomer", entity.Code, "Update", $"Cập nhật khách hàng {entity.FullName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeleteCustomerAsync(long id)
    {
        var entity = await db.MasterCustomers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return false;
        db.MasterCustomers.Remove(entity);
        Audit("MasterCustomer", entity.Code, "Delete", $"Xóa khách hàng {entity.FullName}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Vehicle Models & Specs =====
    public async Task<object> ListModelsAsync(string? q, int page = 1, int pageSize = 25)
    {
        var query = db.MasterModels.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.ModelCode, kw) || EF.Functions.ILike(x.ModelName, kw) || EF.Functions.ILike(x.SpecCode, kw) || EF.Functions.ILike(x.VariantName, kw))
                : query.Where(x => EF.Functions.Like(x.ModelCode, kw) || EF.Functions.Like(x.ModelName, kw) || EF.Functions.Like(x.SpecCode, kw) || EF.Functions.Like(x.VariantName, kw));
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.OrderBy(x => x.ModelCode).ThenBy(x => x.SpecCode).Skip((pg - 1) * sz).Take(sz).ToListAsync();
        return PageResult(items, total, pg, sz);
    }

    public async Task<object> CreateModelAsync(UpsertModelDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.ModelName) || string.IsNullOrWhiteSpace(dto.SpecCode))
            throw new InvalidOperationException("Cần Tên dòng xe và Mã phiên bản (SpecCode).");
        var spec = dto.SpecCode.Trim().ToUpperInvariant();
        if (await db.MasterModels.AnyAsync(x => x.OrgId == Org && x.SpecCode == spec))
            throw new InvalidOperationException($"Mã phiên bản '{spec}' đã tồn tại.");
        var entity = new MasterModel
        {
            OrgId = Org, ModelCode = dto.ModelCode.Trim().ToUpperInvariant(), ModelName = dto.ModelName.Trim(),
            SpecCode = spec, VariantName = dto.VariantName.Trim(), Segment = dto.Segment, FuelType = dto.FuelType,
            Transmission = dto.Transmission, ModelYear = dto.ModelYear > 0 ? dto.ModelYear : 2026,
            BaseListPrice = dto.BaseListPrice, FloorPrice = dto.FloorPrice, CostPrice = dto.CostPrice,
            DefaultVatRate = dto.DefaultVatRate, RegistrationFeeRate = dto.RegistrationFeeRate,
            WarrantyMonths = dto.WarrantyMonths, IsActive = dto.IsActive
        };
        db.MasterModels.Add(entity);
        Audit("MasterModel", spec, "Create", $"Thêm dòng xe {entity.ModelName} ({spec})");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<object?> UpdateModelAsync(long id, UpsertModelDto dto)
    {
        var entity = await db.MasterModels.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return null;
        entity.ModelCode = dto.ModelCode.Trim().ToUpperInvariant();
        entity.ModelName = dto.ModelName.Trim();
        entity.VariantName = dto.VariantName.Trim();
        entity.Segment = dto.Segment;
        entity.FuelType = dto.FuelType;
        entity.Transmission = dto.Transmission;
        entity.ModelYear = dto.ModelYear;
        entity.BaseListPrice = dto.BaseListPrice;
        entity.FloorPrice = dto.FloorPrice;
        entity.CostPrice = dto.CostPrice;
        entity.DefaultVatRate = dto.DefaultVatRate;
        entity.RegistrationFeeRate = dto.RegistrationFeeRate;
        entity.WarrantyMonths = dto.WarrantyMonths;
        entity.IsActive = dto.IsActive;
        Audit("MasterModel", entity.SpecCode, "Update", $"Cập nhật {entity.ModelName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeleteModelAsync(long id)
    {
        var entity = await db.MasterModels.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return false;
        db.MasterModels.Remove(entity);
        Audit("MasterModel", entity.SpecCode, "Delete", $"Xóa phiên bản {entity.SpecCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Dealers & Showrooms =====
    public async Task<object> ListDealersAsync(string? q, int page = 1, int pageSize = 25)
    {
        var query = db.MasterDealers.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.DealerCode, kw) || EF.Functions.ILike(x.DealerName, kw) || EF.Functions.ILike(x.Region, kw))
                : query.Where(x => EF.Functions.Like(x.DealerCode, kw) || EF.Functions.Like(x.DealerName, kw) || EF.Functions.Like(x.Region, kw));
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.OrderBy(x => x.DealerCode).Skip((pg - 1) * sz).Take(sz).ToListAsync();
        return PageResult(items, total, pg, sz);
    }

    public async Task<object> CreateDealerAsync(UpsertDealerDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.DealerCode) || string.IsNullOrWhiteSpace(dto.DealerName))
            throw new InvalidOperationException("Cần Mã đại lý và Tên đại lý.");
        var code = dto.DealerCode.Trim().ToUpperInvariant();
        if (await db.MasterDealers.AnyAsync(x => x.OrgId == Org && x.DealerCode == code))
            throw new InvalidOperationException($"Mã đại lý '{code}' đã tồn tại.");
        var entity = new MasterDealer
        {
            OrgId = Org, DealerCode = code, DealerName = dto.DealerName.Trim(), ChannelType = dto.ChannelType,
            Region = dto.Region, Tier = dto.Tier, TaxCode = dto.TaxCode?.Trim(), Hotline = dto.Hotline?.Trim(),
            ManagerName = dto.ManagerName?.Trim(), Address = dto.Address?.Trim(),
            CreditLimit = dto.CreditLimit, CurrentReceivable = dto.CurrentReceivable,
            MinDepositPercent = dto.MinDepositPercent, IsCreditBlocked = dto.IsCreditBlocked, IsActive = dto.IsActive
        };
        db.MasterDealers.Add(entity);
        Audit("MasterDealer", code, "Create", $"Thêm đại lý {entity.DealerName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<object?> UpdateDealerAsync(long id, UpsertDealerDto dto)
    {
        var entity = await db.MasterDealers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return null;
        entity.DealerName = dto.DealerName.Trim();
        entity.ChannelType = dto.ChannelType;
        entity.Region = dto.Region;
        entity.Tier = dto.Tier;
        entity.TaxCode = dto.TaxCode?.Trim();
        entity.Hotline = dto.Hotline?.Trim();
        entity.ManagerName = dto.ManagerName?.Trim();
        entity.Address = dto.Address?.Trim();
        entity.CreditLimit = dto.CreditLimit;
        entity.CurrentReceivable = dto.CurrentReceivable;
        entity.MinDepositPercent = dto.MinDepositPercent;
        entity.IsCreditBlocked = dto.IsCreditBlocked;
        entity.IsActive = dto.IsActive;
        Audit("MasterDealer", entity.DealerCode, "Update", $"Cập nhật đại lý {entity.DealerName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeleteDealerAsync(long id)
    {
        var entity = await db.MasterDealers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return false;
        db.MasterDealers.Remove(entity);
        Audit("MasterDealer", entity.DealerCode, "Delete", $"Xóa đại lý {entity.DealerCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Sales Reps & Commission Tiers =====
    public async Task<object> ListSalesRepsAsync(string? q, int page = 1, int pageSize = 25)
    {
        var query = db.MasterSalesReps.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.StaffCode, kw) || EF.Functions.ILike(x.FullName, kw) || EF.Functions.ILike(x.DealerCode, kw))
                : query.Where(x => EF.Functions.Like(x.StaffCode, kw) || EF.Functions.Like(x.FullName, kw) || EF.Functions.Like(x.DealerCode, kw));
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.OrderBy(x => x.StaffCode).Skip((pg - 1) * sz).Take(sz).ToListAsync();
        return PageResult(items, total, pg, sz);
    }

    public async Task<object> CreateSalesRepAsync(UpsertSalesRepDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.StaffCode) || string.IsNullOrWhiteSpace(dto.FullName))
            throw new InvalidOperationException("Cần Mã nhân viên và Họ tên TVBH.");
        var code = dto.StaffCode.Trim().ToUpperInvariant();
        if (await db.MasterSalesReps.AnyAsync(x => x.OrgId == Org && x.StaffCode == code))
            throw new InvalidOperationException($"Mã TVBH '{code}' đã tồn tại.");
        var entity = new MasterSalesRep
        {
            OrgId = Org, StaffCode = code, FullName = dto.FullName.Trim(), Email = dto.Email.Trim(),
            Phone = dto.Phone.Trim(), DealerCode = dto.DealerCode.Trim().ToUpperInvariant(), Title = dto.Title,
            CommissionTier = dto.CommissionTier, BaseCommissionRate = dto.BaseCommissionRate,
            AcceleratorBonusRate = dto.AcceleratorBonusRate, MonthlyUnitQuota = dto.MonthlyUnitQuota,
            MonthlyRevenueQuota = dto.MonthlyRevenueQuota, MaxDiscountPercent = dto.MaxDiscountPercent, IsActive = dto.IsActive
        };
        db.MasterSalesReps.Add(entity);
        Audit("MasterSalesRep", code, "Create", $"Thêm TVBH {entity.FullName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<object?> UpdateSalesRepAsync(long id, UpsertSalesRepDto dto)
    {
        var entity = await db.MasterSalesReps.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return null;
        entity.FullName = dto.FullName.Trim();
        entity.Email = dto.Email.Trim();
        entity.Phone = dto.Phone.Trim();
        entity.DealerCode = dto.DealerCode.Trim().ToUpperInvariant();
        entity.Title = dto.Title;
        entity.CommissionTier = dto.CommissionTier;
        entity.BaseCommissionRate = dto.BaseCommissionRate;
        entity.AcceleratorBonusRate = dto.AcceleratorBonusRate;
        entity.MonthlyUnitQuota = dto.MonthlyUnitQuota;
        entity.MonthlyRevenueQuota = dto.MonthlyRevenueQuota;
        entity.MaxDiscountPercent = dto.MaxDiscountPercent;
        entity.IsActive = dto.IsActive;
        Audit("MasterSalesRep", entity.StaffCode, "Update", $"Cập nhật TVBH {entity.FullName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeleteSalesRepAsync(long id)
    {
        var entity = await db.MasterSalesReps.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return false;
        db.MasterSalesReps.Remove(entity);
        Audit("MasterSalesRep", entity.StaffCode, "Delete", $"Xóa TVBH {entity.StaffCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Price Lists & Discount Rules =====
    public async Task<object> ListPriceRulesAsync(string? q, int page = 1, int pageSize = 25)
    {
        var query = db.MasterPriceRules.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.RuleCode, kw) || EF.Functions.ILike(x.RuleName, kw) || EF.Functions.ILike(x.ModelCode, kw) || EF.Functions.ILike(x.PolicyCode, kw))
                : query.Where(x => EF.Functions.Like(x.RuleCode, kw) || EF.Functions.Like(x.RuleName, kw) || EF.Functions.Like(x.ModelCode, kw) || EF.Functions.Like(x.PolicyCode, kw));
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.Id).Skip((pg - 1) * sz).Take(sz).ToListAsync();
        return PageResult(items, total, pg, sz);
    }

    public async Task<object> CreatePriceRuleAsync(UpsertPriceRuleDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.RuleCode) || string.IsNullOrWhiteSpace(dto.RuleName))
            throw new InvalidOperationException("Cần Mã chính sách và Tên bảng giá.");
        var code = dto.RuleCode.Trim().ToUpperInvariant();
        if (await db.MasterPriceRules.AnyAsync(x => x.OrgId == Org && x.RuleCode == code))
            throw new InvalidOperationException($"Mã bảng giá '{code}' đã tồn tại.");
        var entity = new MasterPriceRule
        {
            OrgId = Org, RuleCode = code, RuleName = dto.RuleName.Trim(), PolicyCode = dto.PolicyCode.Trim().ToUpperInvariant(),
            ModelCode = dto.ModelCode.Trim().ToUpperInvariant(), ChannelType = dto.ChannelType,
            RetailListPrice = dto.RetailListPrice, WholesalePrice = dto.WholesalePrice,
            MaxRepDiscountPercent = dto.MaxRepDiscountPercent, MaxManagerDiscountPercent = dto.MaxManagerDiscountPercent,
            MinDepositPercent = dto.MinDepositPercent,
            EffectiveFrom = dto.EffectiveFrom ?? DateTime.Today.AddDays(-15),
            EffectiveTo = dto.EffectiveTo ?? DateTime.Today.AddDays(180),
            IsActive = dto.IsActive
        };
        db.MasterPriceRules.Add(entity);
        Audit("MasterPriceRule", code, "Create", $"Thêm quy tắc giá {entity.RuleName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<object?> UpdatePriceRuleAsync(long id, UpsertPriceRuleDto dto)
    {
        var entity = await db.MasterPriceRules.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return null;
        entity.RuleName = dto.RuleName.Trim();
        entity.PolicyCode = dto.PolicyCode.Trim().ToUpperInvariant();
        entity.ModelCode = dto.ModelCode.Trim().ToUpperInvariant();
        entity.ChannelType = dto.ChannelType;
        entity.RetailListPrice = dto.RetailListPrice;
        entity.WholesalePrice = dto.WholesalePrice;
        entity.MaxRepDiscountPercent = dto.MaxRepDiscountPercent;
        entity.MaxManagerDiscountPercent = dto.MaxManagerDiscountPercent;
        entity.MinDepositPercent = dto.MinDepositPercent;
        if (dto.EffectiveFrom.HasValue) entity.EffectiveFrom = dto.EffectiveFrom.Value;
        if (dto.EffectiveTo.HasValue) entity.EffectiveTo = dto.EffectiveTo.Value;
        entity.IsActive = dto.IsActive;
        Audit("MasterPriceRule", entity.RuleCode, "Update", $"Cập nhật quy tắc giá {entity.RuleName}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeletePriceRuleAsync(long id)
    {
        var entity = await db.MasterPriceRules.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return false;
        db.MasterPriceRules.Remove(entity);
        Audit("MasterPriceRule", entity.RuleCode, "Delete", $"Xóa quy tắc giá {entity.RuleCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== VIN Units Stock =====
    public async Task<object> ListVinUnitsAsync(string? q, string? status, int page = 1, int pageSize = 25)
    {
        var query = db.MasterVinUnits.Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.UnitStatus == status.Trim());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(x => EF.Functions.ILike(x.Vin, kw) || EF.Functions.ILike(x.ModelName, kw) || EF.Functions.ILike(x.WarehouseName, kw))
                : query.Where(x => EF.Functions.Like(x.Vin, kw) || EF.Functions.Like(x.ModelName, kw) || EF.Functions.Like(x.WarehouseName, kw));
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.Id).Skip((pg - 1) * sz).Take(sz).ToListAsync();
        return PageResult(items, total, pg, sz);
    }

    public async Task<object> CreateVinUnitAsync(UpsertVinUnitDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Vin) || string.IsNullOrWhiteSpace(dto.ModelName))
            throw new InvalidOperationException("Cần Số khung (VIN) và Tên dòng xe.");
        var vin = dto.Vin.Trim().ToUpperInvariant();
        if (await db.MasterVinUnits.AnyAsync(x => x.OrgId == Org && x.Vin == vin))
            throw new InvalidOperationException($"Số khung VIN '{vin}' đã tồn tại trong kho.");
        var entity = new MasterVinUnit
        {
            OrgId = Org, Vin = vin, EngineNo = dto.EngineNo?.Trim().ToUpperInvariant(),
            ModelCode = dto.ModelCode.Trim().ToUpperInvariant(), ModelName = dto.ModelName.Trim(),
            ColorName = dto.ColorName.Trim(), WarehouseName = dto.WarehouseName.Trim(),
            ManufactureYear = dto.ManufactureYear > 0 ? dto.ManufactureYear : 2026,
            UnitStatus = string.IsNullOrWhiteSpace(dto.UnitStatus) ? "Available" : dto.UnitStatus.Trim(),
            PdiStatus = string.IsNullOrWhiteSpace(dto.PdiStatus) ? "Passed" : dto.PdiStatus.Trim(),
            CostPrice = dto.CostPrice, IsActive = dto.IsActive
        };
        db.MasterVinUnits.Add(entity);
        Audit("MasterVinUnit", vin, "Create", $"Nhập kho VIN {vin} ({entity.ModelName})");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<object?> UpdateVinUnitAsync(long id, UpsertVinUnitDto dto)
    {
        var entity = await db.MasterVinUnits.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return null;
        entity.EngineNo = dto.EngineNo?.Trim().ToUpperInvariant();
        entity.ModelCode = dto.ModelCode.Trim().ToUpperInvariant();
        entity.ModelName = dto.ModelName.Trim();
        entity.ColorName = dto.ColorName.Trim();
        entity.WarehouseName = dto.WarehouseName.Trim();
        entity.ManufactureYear = dto.ManufactureYear;
        entity.UnitStatus = dto.UnitStatus;
        entity.PdiStatus = dto.PdiStatus;
        entity.CostPrice = dto.CostPrice;
        entity.IsActive = dto.IsActive;
        Audit("MasterVinUnit", entity.Vin, "Update", $"Cập nhật VIN {entity.Vin}");
        await db.SaveChangesAsync();
        return entity;
    }

    public async Task<bool> DeleteVinUnitAsync(long id)
    {
        var entity = await db.MasterVinUnits.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (entity is null) return false;
        db.MasterVinUnits.Remove(entity);
        Audit("MasterVinUnit", entity.Vin, "Delete", $"Xóa VIN {entity.Vin}");
        await db.SaveChangesAsync();
        return true;
    }
}
