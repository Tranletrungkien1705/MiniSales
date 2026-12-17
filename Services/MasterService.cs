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
public record UpsertVehicleColorDto(string ColorCode, string ColorName, string ColorCategory, string HexCode, string InteriorColorName, decimal SurchargeAmount, int EstimatedLeadDays = 7, bool IsActive = true);
public record UpsertPromotionDto(string PromoCode, string PromoName, string PromoType, string DiscountType, decimal DiscountValue, decimal MaxCapAmount, string ApplicableChannels, bool IsStackable, decimal TotalBudget, int MaxRedemptions = 100, DateTime? ValidFrom = null, DateTime? ValidTo = null, bool IsActive = true);
public record UpsertWarehouseDto(string WarehouseCode, string WarehouseName, string WarehouseType, string DealerCode, string Province, string? Address, int CapacityUnits = 80, string? ManagerName = null, string? ManagerPhone = null, bool IsActive = true);
public record UpsertTransporterDto(string TransporterCode, string TransporterName, string ServiceType, string? TaxCode, string? ContactPerson, string? Phone, string? DefaultPlateNos, decimal BaseFeePerKm = 28000m, int SlaHoursIntraCity = 12, int SlaHoursInterProvince = 48, bool IsActive = true);
public record UpsertBankPartnerDto(string BankCode, string BankName, decimal MaxLtvPercent = 80m, int MaxTenorMonths = 84, decimal PreferentialRate = 7.9m, int SlaApprovalDays = 2, string? ContactRmName = null, string? ContactRmPhone = null, bool IsActive = true);
public record UpsertPaymentMethodDto(string MethodCode, string MethodName, string MethodType, string? BankAccountNo, string? BankName, decimal GatewayFeePercent = 0m, bool AutoVerifyEnabled = false, bool IsActive = true);
public record UpsertInvoiceSeriesDto(string TemplateCode, string SeriesCode, int StartNumber = 1, int CurrentNumber = 100, int EndNumber = 999999, decimal DefaultTaxRate = 10m, string TvanProvider = "Hilo", bool IsDefault = true, bool IsActive = true);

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

    Task<object> ListColorsAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateColorAsync(UpsertVehicleColorDto dto);
    Task<object?> UpdateColorAsync(long id, UpsertVehicleColorDto dto);
    Task<bool> DeleteColorAsync(long id);

    Task<object> ListPromotionsAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreatePromotionAsync(UpsertPromotionDto dto);
    Task<object?> UpdatePromotionAsync(long id, UpsertPromotionDto dto);
    Task<bool> DeletePromotionAsync(long id);

    Task<object> ListWarehousesAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateWarehouseAsync(UpsertWarehouseDto dto);
    Task<object?> UpdateWarehouseAsync(long id, UpsertWarehouseDto dto);
    Task<bool> DeleteWarehouseAsync(long id);

    Task<object> ListTransportersAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateTransporterAsync(UpsertTransporterDto dto);
    Task<object?> UpdateTransporterAsync(long id, UpsertTransporterDto dto);
    Task<bool> DeleteTransporterAsync(long id);

    Task<object> ListBanksAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateBankAsync(UpsertBankPartnerDto dto);
    Task<object?> UpdateBankAsync(long id, UpsertBankPartnerDto dto);
    Task<bool> DeleteBankAsync(long id);

    Task<object> ListPaymentMethodsAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreatePaymentMethodAsync(UpsertPaymentMethodDto dto);
    Task<object?> UpdatePaymentMethodAsync(long id, UpsertPaymentMethodDto dto);
    Task<bool> DeletePaymentMethodAsync(long id);

    Task<object> ListInvoiceSeriesAsync(string? q, int page = 1, int pageSize = 25);
    Task<object> CreateInvoiceSeriesAsync(UpsertInvoiceSeriesDto dto);
    Task<object?> UpdateInvoiceSeriesAsync(long id, UpsertInvoiceSeriesDto dto);
    Task<bool> DeleteInvoiceSeriesAsync(long id);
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
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Skip((pg - 1) * sz).Take(sz).ToListAsync();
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
        var items = await query.AsNoTracking().OrderBy(x => x.ModelCode).ThenBy(x => x.SpecCode).Skip((pg - 1) * sz).Take(sz).ToListAsync();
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
        var items = await query.AsNoTracking().OrderBy(x => x.DealerCode).Skip((pg - 1) * sz).Take(sz).ToListAsync();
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
        var items = await query.AsNoTracking().OrderBy(x => x.StaffCode).Skip((pg - 1) * sz).Take(sz).ToListAsync();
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
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Skip((pg - 1) * sz).Take(sz).ToListAsync();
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
        var items = await query.AsNoTracking().OrderByDescending(x => x.Id).Skip((pg - 1) * sz).Take(sz).ToListAsync();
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

    // ===== Vehicle Colors =====
    public async Task<object> ListColorsAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.MasterVehicleColors.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.ColorCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(x => x.ColorCode.Contains(term, StringComparison.OrdinalIgnoreCase) || x.ColorName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        return PageResult(list.Skip((pg - 1) * sz).Take(sz).ToList(), list.Count, pg, sz);
    }

    public async Task<object> CreateColorAsync(UpsertVehicleColorDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.ColorCode) || string.IsNullOrWhiteSpace(dto.ColorName))
            throw new InvalidOperationException("Cần Mã màu và Tên màu.");
        var code = dto.ColorCode.Trim().ToUpperInvariant();
        if (await db.MasterVehicleColors.AnyAsync(x => x.OrgId == Org && x.ColorCode == code))
            throw new InvalidOperationException($"Mã màu '{code}' đã tồn tại.");
        var e = new MasterVehicleColor
        {
            OrgId = Org, ColorCode = code, ColorName = dto.ColorName.Trim(),
            ColorCategory = dto.ColorCategory, HexCode = string.IsNullOrWhiteSpace(dto.HexCode) ? "#FFFFFF" : dto.HexCode.Trim(),
            InteriorColorName = dto.InteriorColorName.Trim(), SurchargeAmount = dto.SurchargeAmount,
            EstimatedLeadDays = dto.EstimatedLeadDays, IsActive = dto.IsActive
        };
        db.MasterVehicleColors.Add(e);
        Audit("MasterVehicleColor", code, "Create", $"Thêm màu {e.ColorName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<object?> UpdateColorAsync(long id, UpsertVehicleColorDto dto)
    {
        var e = await db.MasterVehicleColors.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return null;
        e.ColorName = dto.ColorName.Trim(); e.ColorCategory = dto.ColorCategory; e.HexCode = dto.HexCode.Trim();
        e.InteriorColorName = dto.InteriorColorName.Trim(); e.SurchargeAmount = dto.SurchargeAmount;
        e.EstimatedLeadDays = dto.EstimatedLeadDays; e.IsActive = dto.IsActive;
        Audit("MasterVehicleColor", e.ColorCode, "Update", $"Cập nhật màu {e.ColorName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteColorAsync(long id)
    {
        var e = await db.MasterVehicleColors.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return false;
        db.MasterVehicleColors.Remove(e);
        Audit("MasterVehicleColor", e.ColorCode, "Delete", $"Xóa màu {e.ColorCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Promotions =====
    public async Task<object> ListPromotionsAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.MasterPromotions.AsNoTracking().Where(x => x.OrgId == Org).OrderByDescending(x => x.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(x => x.PromoCode.Contains(term, StringComparison.OrdinalIgnoreCase) || x.PromoName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        return PageResult(list.Skip((pg - 1) * sz).Take(sz).ToList(), list.Count, pg, sz);
    }

    public async Task<object> CreatePromotionAsync(UpsertPromotionDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.PromoCode) || string.IsNullOrWhiteSpace(dto.PromoName))
            throw new InvalidOperationException("Cần Mã CTKM và Tên chương trình.");
        var code = dto.PromoCode.Trim().ToUpperInvariant();
        if (await db.MasterPromotions.AnyAsync(x => x.OrgId == Org && x.PromoCode == code))
            throw new InvalidOperationException($"Mã CTKM '{code}' đã tồn tại.");
        var e = new MasterPromotion
        {
            OrgId = Org, PromoCode = code, PromoName = dto.PromoName.Trim(), PromoType = dto.PromoType,
            DiscountType = dto.DiscountType, DiscountValue = dto.DiscountValue, MaxCapAmount = dto.MaxCapAmount,
            ApplicableChannels = dto.ApplicableChannels, IsStackable = dto.IsStackable,
            TotalBudget = dto.TotalBudget, MaxRedemptions = dto.MaxRedemptions,
            ValidFrom = dto.ValidFrom ?? DateTime.Today.AddDays(-15), ValidTo = dto.ValidTo ?? DateTime.Today.AddDays(180),
            IsActive = dto.IsActive
        };
        db.MasterPromotions.Add(e);
        Audit("MasterPromotion", code, "Create", $"Thêm CTKM {e.PromoName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<object?> UpdatePromotionAsync(long id, UpsertPromotionDto dto)
    {
        var e = await db.MasterPromotions.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return null;
        e.PromoName = dto.PromoName.Trim(); e.PromoType = dto.PromoType; e.DiscountType = dto.DiscountType;
        e.DiscountValue = dto.DiscountValue; e.MaxCapAmount = dto.MaxCapAmount; e.ApplicableChannels = dto.ApplicableChannels;
        e.IsStackable = dto.IsStackable; e.TotalBudget = dto.TotalBudget; e.MaxRedemptions = dto.MaxRedemptions;
        if (dto.ValidFrom.HasValue) e.ValidFrom = dto.ValidFrom.Value;
        if (dto.ValidTo.HasValue) e.ValidTo = dto.ValidTo.Value;
        e.IsActive = dto.IsActive;
        Audit("MasterPromotion", e.PromoCode, "Update", $"Cập nhật CTKM {e.PromoName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeletePromotionAsync(long id)
    {
        var e = await db.MasterPromotions.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return false;
        db.MasterPromotions.Remove(e);
        Audit("MasterPromotion", e.PromoCode, "Delete", $"Xóa CTKM {e.PromoCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Warehouses =====
    public async Task<object> ListWarehousesAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.MasterWarehouses.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.WarehouseCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(x => x.WarehouseCode.Contains(term, StringComparison.OrdinalIgnoreCase) || x.WarehouseName.Contains(term, StringComparison.OrdinalIgnoreCase) || x.Province.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        return PageResult(list.Skip((pg - 1) * sz).Take(sz).ToList(), list.Count, pg, sz);
    }

    public async Task<object> CreateWarehouseAsync(UpsertWarehouseDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.WarehouseCode) || string.IsNullOrWhiteSpace(dto.WarehouseName))
            throw new InvalidOperationException("Cần Mã kho và Tên kho.");
        var code = dto.WarehouseCode.Trim().ToUpperInvariant();
        if (await db.MasterWarehouses.AnyAsync(x => x.OrgId == Org && x.WarehouseCode == code))
            throw new InvalidOperationException($"Mã kho '{code}' đã tồn tại.");
        var e = new MasterWarehouse
        {
            OrgId = Org, WarehouseCode = code, WarehouseName = dto.WarehouseName.Trim(), WarehouseType = dto.WarehouseType,
            DealerCode = dto.DealerCode.Trim().ToUpperInvariant(), Province = dto.Province.Trim(), Address = dto.Address?.Trim(),
            CapacityUnits = dto.CapacityUnits, ManagerName = dto.ManagerName?.Trim(), ManagerPhone = dto.ManagerPhone?.Trim(), IsActive = dto.IsActive
        };
        db.MasterWarehouses.Add(e);
        Audit("MasterWarehouse", code, "Create", $"Thêm kho {e.WarehouseName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<object?> UpdateWarehouseAsync(long id, UpsertWarehouseDto dto)
    {
        var e = await db.MasterWarehouses.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return null;
        e.WarehouseName = dto.WarehouseName.Trim(); e.WarehouseType = dto.WarehouseType; e.DealerCode = dto.DealerCode.Trim().ToUpperInvariant();
        e.Province = dto.Province.Trim(); e.Address = dto.Address?.Trim(); e.CapacityUnits = dto.CapacityUnits;
        e.ManagerName = dto.ManagerName?.Trim(); e.ManagerPhone = dto.ManagerPhone?.Trim(); e.IsActive = dto.IsActive;
        Audit("MasterWarehouse", e.WarehouseCode, "Update", $"Cập nhật kho {e.WarehouseName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteWarehouseAsync(long id)
    {
        var e = await db.MasterWarehouses.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return false;
        db.MasterWarehouses.Remove(e);
        Audit("MasterWarehouse", e.WarehouseCode, "Delete", $"Xóa kho {e.WarehouseCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Transporters =====
    public async Task<object> ListTransportersAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.MasterTransporters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.TransporterCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(x => x.TransporterCode.Contains(term, StringComparison.OrdinalIgnoreCase) || x.TransporterName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        return PageResult(list.Skip((pg - 1) * sz).Take(sz).ToList(), list.Count, pg, sz);
    }

    public async Task<object> CreateTransporterAsync(UpsertTransporterDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.TransporterCode) || string.IsNullOrWhiteSpace(dto.TransporterName))
            throw new InvalidOperationException("Cần Mã vận tải và Tên đơn vị vận tải.");
        var code = dto.TransporterCode.Trim().ToUpperInvariant();
        if (await db.MasterTransporters.AnyAsync(x => x.OrgId == Org && x.TransporterCode == code))
            throw new InvalidOperationException($"Mã vận tải '{code}' đã tồn tại.");
        var e = new MasterTransporter
        {
            OrgId = Org, TransporterCode = code, TransporterName = dto.TransporterName.Trim(), ServiceType = dto.ServiceType,
            TaxCode = dto.TaxCode?.Trim(), ContactPerson = dto.ContactPerson?.Trim(), Phone = dto.Phone?.Trim(),
            DefaultPlateNos = dto.DefaultPlateNos?.Trim(), BaseFeePerKm = dto.BaseFeePerKm,
            SlaHoursIntraCity = dto.SlaHoursIntraCity, SlaHoursInterProvince = dto.SlaHoursInterProvince, IsActive = dto.IsActive
        };
        db.MasterTransporters.Add(e);
        Audit("MasterTransporter", code, "Create", $"Thêm đơn vị vận tải {e.TransporterName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<object?> UpdateTransporterAsync(long id, UpsertTransporterDto dto)
    {
        var e = await db.MasterTransporters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return null;
        e.TransporterName = dto.TransporterName.Trim(); e.ServiceType = dto.ServiceType; e.TaxCode = dto.TaxCode?.Trim();
        e.ContactPerson = dto.ContactPerson?.Trim(); e.Phone = dto.Phone?.Trim(); e.DefaultPlateNos = dto.DefaultPlateNos?.Trim();
        e.BaseFeePerKm = dto.BaseFeePerKm; e.SlaHoursIntraCity = dto.SlaHoursIntraCity; e.SlaHoursInterProvince = dto.SlaHoursInterProvince; e.IsActive = dto.IsActive;
        Audit("MasterTransporter", e.TransporterCode, "Update", $"Cập nhật vận tải {e.TransporterName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteTransporterAsync(long id)
    {
        var e = await db.MasterTransporters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return false;
        db.MasterTransporters.Remove(e);
        Audit("MasterTransporter", e.TransporterCode, "Delete", $"Xóa vận tải {e.TransporterCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Bank Partners =====
    public async Task<object> ListBanksAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.MasterBankPartners.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.BankCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(x => x.BankCode.Contains(term, StringComparison.OrdinalIgnoreCase) || x.BankName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        return PageResult(list.Skip((pg - 1) * sz).Take(sz).ToList(), list.Count, pg, sz);
    }

    public async Task<object> CreateBankAsync(UpsertBankPartnerDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.BankCode) || string.IsNullOrWhiteSpace(dto.BankName))
            throw new InvalidOperationException("Cần Mã ngân hàng và Tên ngân hàng.");
        var code = dto.BankCode.Trim().ToUpperInvariant();
        if (await db.MasterBankPartners.AnyAsync(x => x.OrgId == Org && x.BankCode == code))
            throw new InvalidOperationException($"Ngân hàng '{code}' đã tồn tại.");
        var e = new MasterBankPartner
        {
            OrgId = Org, BankCode = code, BankName = dto.BankName.Trim(), MaxLtvPercent = dto.MaxLtvPercent,
            MaxTenorMonths = dto.MaxTenorMonths, PreferentialRate = dto.PreferentialRate,
            SlaApprovalDays = dto.SlaApprovalDays, ContactRmName = dto.ContactRmName?.Trim(),
            ContactRmPhone = dto.ContactRmPhone?.Trim(), IsActive = dto.IsActive
        };
        db.MasterBankPartners.Add(e);
        Audit("MasterBankPartner", code, "Create", $"Thêm ngân hàng {e.BankName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<object?> UpdateBankAsync(long id, UpsertBankPartnerDto dto)
    {
        var e = await db.MasterBankPartners.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return null;
        e.BankName = dto.BankName.Trim(); e.MaxLtvPercent = dto.MaxLtvPercent; e.MaxTenorMonths = dto.MaxTenorMonths;
        e.PreferentialRate = dto.PreferentialRate; e.SlaApprovalDays = dto.SlaApprovalDays;
        e.ContactRmName = dto.ContactRmName?.Trim(); e.ContactRmPhone = dto.ContactRmPhone?.Trim(); e.IsActive = dto.IsActive;
        Audit("MasterBankPartner", e.BankCode, "Update", $"Cập nhật ngân hàng {e.BankName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteBankAsync(long id)
    {
        var e = await db.MasterBankPartners.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return false;
        db.MasterBankPartners.Remove(e);
        Audit("MasterBankPartner", e.BankCode, "Delete", $"Xóa ngân hàng {e.BankCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Payment Methods =====
    public async Task<object> ListPaymentMethodsAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.MasterPaymentMethods.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.MethodCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(x => x.MethodCode.Contains(term, StringComparison.OrdinalIgnoreCase) || x.MethodName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        return PageResult(list.Skip((pg - 1) * sz).Take(sz).ToList(), list.Count, pg, sz);
    }

    public async Task<object> CreatePaymentMethodAsync(UpsertPaymentMethodDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.MethodCode) || string.IsNullOrWhiteSpace(dto.MethodName))
            throw new InvalidOperationException("Cần Mã phương thức và Tên phương thức.");
        var code = dto.MethodCode.Trim();
        if (await db.MasterPaymentMethods.AnyAsync(x => x.OrgId == Org && x.MethodCode == code))
            throw new InvalidOperationException($"Phương thức '{code}' đã tồn tại.");
        var e = new MasterPaymentMethod
        {
            OrgId = Org, MethodCode = code, MethodName = dto.MethodName.Trim(), MethodType = dto.MethodType,
            BankAccountNo = dto.BankAccountNo?.Trim(), BankName = dto.BankName?.Trim(),
            GatewayFeePercent = dto.GatewayFeePercent, AutoVerifyEnabled = dto.AutoVerifyEnabled, IsActive = dto.IsActive
        };
        db.MasterPaymentMethods.Add(e);
        Audit("MasterPaymentMethod", code, "Create", $"Thêm PTTT {e.MethodName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<object?> UpdatePaymentMethodAsync(long id, UpsertPaymentMethodDto dto)
    {
        var e = await db.MasterPaymentMethods.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return null;
        e.MethodName = dto.MethodName.Trim(); e.MethodType = dto.MethodType; e.BankAccountNo = dto.BankAccountNo?.Trim();
        e.BankName = dto.BankName?.Trim(); e.GatewayFeePercent = dto.GatewayFeePercent; e.AutoVerifyEnabled = dto.AutoVerifyEnabled; e.IsActive = dto.IsActive;
        Audit("MasterPaymentMethod", e.MethodCode, "Update", $"Cập nhật PTTT {e.MethodName}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeletePaymentMethodAsync(long id)
    {
        var e = await db.MasterPaymentMethods.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return false;
        db.MasterPaymentMethods.Remove(e);
        Audit("MasterPaymentMethod", e.MethodCode, "Delete", $"Xóa PTTT {e.MethodCode}");
        await db.SaveChangesAsync();
        return true;
    }

    // ===== Invoice Series =====
    public async Task<object> ListInvoiceSeriesAsync(string? q, int page = 1, int pageSize = 25)
    {
        var list = await db.MasterInvoiceSeries.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.SeriesCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            list = list.Where(x => x.SeriesCode.Contains(term, StringComparison.OrdinalIgnoreCase) || x.TvanProvider.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        var (pg, sz) = NormalizePage(page, pageSize);
        return PageResult(list.Skip((pg - 1) * sz).Take(sz).ToList(), list.Count, pg, sz);
    }

    public async Task<object> CreateInvoiceSeriesAsync(UpsertInvoiceSeriesDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.SeriesCode))
            throw new InvalidOperationException("Cần Ký hiệu hóa đơn (SeriesCode).");
        var code = dto.SeriesCode.Trim().ToUpperInvariant();
        if (await db.MasterInvoiceSeries.AnyAsync(x => x.OrgId == Org && x.SeriesCode == code))
            throw new InvalidOperationException($"Ký hiệu '{code}' đã tồn tại.");
        var e = new MasterInvoiceSeries
        {
            OrgId = Org, TemplateCode = dto.TemplateCode.Trim(), SeriesCode = code, StartNumber = dto.StartNumber,
            CurrentNumber = dto.CurrentNumber, EndNumber = dto.EndNumber, DefaultTaxRate = dto.DefaultTaxRate,
            TvanProvider = dto.TvanProvider, IsDefault = dto.IsDefault, IsActive = dto.IsActive
        };
        db.MasterInvoiceSeries.Add(e);
        Audit("MasterInvoiceSeries", code, "Create", $"Thêm dải số {code}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<object?> UpdateInvoiceSeriesAsync(long id, UpsertInvoiceSeriesDto dto)
    {
        var e = await db.MasterInvoiceSeries.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return null;
        e.TemplateCode = dto.TemplateCode.Trim(); e.StartNumber = dto.StartNumber; e.CurrentNumber = dto.CurrentNumber;
        e.EndNumber = dto.EndNumber; e.DefaultTaxRate = dto.DefaultTaxRate; e.TvanProvider = dto.TvanProvider;
        e.IsDefault = dto.IsDefault; e.IsActive = dto.IsActive;
        Audit("MasterInvoiceSeries", e.SeriesCode, "Update", $"Cập nhật dải số {e.SeriesCode}");
        await db.SaveChangesAsync();
        return e;
    }

    public async Task<bool> DeleteInvoiceSeriesAsync(long id)
    {
        var e = await db.MasterInvoiceSeries.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (e is null) return false;
        db.MasterInvoiceSeries.Remove(e);
        Audit("MasterInvoiceSeries", e.SeriesCode, "Delete", $"Xóa dải số {e.SeriesCode}");
        await db.SaveChangesAsync();
        return true;
    }
}
