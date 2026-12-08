namespace MiniSales.Models;

public sealed class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Hợp đồng bán xe (DMS.Sales): Draft -> Signed -> Deposited -> BankPending -> Paid -> Delivered -> Closed | CancelRequested -> Cancelled | ReturnRequested -> Returned.</summary>
public enum SalesStatus { Draft = 0, Deposited = 1, Paid = 2, Delivered = 3, Cancelled = 4, Signed = 5, Closed = 6, BankPending = 7, CancelRequested = 8, ReturnRequested = 9, Returned = 10 }

public sealed class SalesOrder
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Vin { get; set; }
    public string Model { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public string Channel { get; set; } = "Showroom"; // Showroom | Website | TikTok | Shopee | B2B_Fleet
    public string? SalesConsultant { get; set; }
    public string? ContractNo { get; set; }
    public string? QuotationNo { get; set; }
    public decimal ListPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal NetPrice { get; set; }
    public decimal Paid { get; set; }
    public decimal VatRate { get; set; } = 10m;
    public decimal ForfeitFee { get; set; }
    public decimal RefundAmount { get; set; }
    public string? CancelReason { get; set; }
    public bool HasBankGuarantee { get; set; }
    public string? AppliedPromoCode { get; set; }
    public decimal PromoDiscount { get; set; }
    public decimal PlatformFee { get; set; }
    public decimal FreightCost { get; set; }
    public SalesStatus Status { get; set; } = SalesStatus.Draft;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? SignedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public DateTime? CancelledAt { get; set; }

    public List<SalesOrderItem> Items { get; set; } = new();
}

/// <summary>Dòng chi tiết hợp đồng bán lẻ đa SKU / lô xe B2B Fleet.</summary>
public sealed class SalesOrderItem
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public string SkuType { get; set; } = "Vehicle"; // Vehicle | Accessory | Warranty
    public string Model { get; set; } = "";
    public string? SpecCode { get; set; }
    public string? ColorCode { get; set; }
    public string? Vin { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal VatRate { get; set; } = 10m;
    public decimal LineTotal { get; set; }
    public string? Note { get; set; }
}

/// <summary>Hợp đồng nguyên tắc / HĐMB ký trước khi sinh đơn bán hàng (SalesContract).</summary>
public enum SalesContractStatus { Draft = 0, Signed = 1, Converted = 2, Cancelled = 3 }

public sealed class SalesContract
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string ContractNo { get; set; } = "";
    public string? QuoteNo { get; set; }
    public string? OrderCode { get; set; }
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? TaxCode { get; set; }
    public string DealerCode { get; set; } = "VN001";
    public string? SalesConsultant { get; set; }
    public string Model { get; set; } = "";
    public string? SpecCode { get; set; }
    public string? ColorCode { get; set; }
    public decimal ListPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal TotalValue { get; set; }
    public decimal DepositRequired { get; set; }
    public SalesContractStatus Status { get; set; } = SalesContractStatus.Draft;
    public string? Note { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? SignedAt { get; set; }
}

/// <summary>Phiếu thu (cọc / thanh toán / hoàn cọc) gắn hợp đồng.</summary>
public sealed class Payment
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long OrderId { get; set; }
    public string Kind { get; set; } = "Deposit";   // Deposit | Payment | Refund
    public string MethodCode { get; set; } = "BankTransfer"; // BankTransfer | Cash | VietQR | MiniPay | BankLoan
    public decimal Amount { get; set; }
    public string? RefNo { get; set; }               // mã giao dịch MiniPay
    public string VerificationStatus { get; set; } = "Verified"; // Pending | Verified
    public string? Notes { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
}

/// <summary>Trạng thái lệnh xuất/giao xe: Pending -> Approved -> InTransit -> Delivered | DeliveryFailed -> Rescheduled | Cancelled.</summary>
public enum DeliveryOrderStatus { Pending = 0, Approved = 1, Delivered = 2, Cancelled = 3, InTransit = 4, DeliveryFailed = 5, Rescheduled = 6 }

/// <summary>Lệnh giao xe / Lệnh xuất xe.</summary>
public sealed class DeliveryOrder
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string DeliveryOrderNo { get; set; } = "";
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Vin { get; set; }
    public string Model { get; set; } = "";
    public string RecipientName { get; set; } = "";
    public string RecipientPhone { get; set; } = "";
    public string DeliveryAddress { get; set; } = "";
    public string? TransporterName { get; set; }
    public string? PlateNo { get; set; }
    public bool PdiPassed { get; set; } = true;
    public int OdoKm { get; set; }
    public int KeyCount { get; set; } = 2;
    public DateTime? DeliveryExpectedDate { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DeliveryOrderStatus Status { get; set; } = DeliveryOrderStatus.Pending;
    public string? Remark { get; set; }
    public string? HandoverNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ApprovedAt { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
}

/// <summary>Loại đơn đặt hàng xe đại lý (P = Plan theo kế hoạch tháng, U = Unplan ngoài kế hoạch).</summary>
public enum DealerOrderType { Plan = 0, Unplan = 1 }

/// <summary>Trạng thái đơn đặt hàng xe đại lý.</summary>
public enum DealerOrderStatus { Pending = 0, Approved1 = 1, Approved2 = 2, Rejected = 3, Cancelled = 4, CreditHold = 5, VinAllocated = 6, Dispatched = 7, Completed = 8 }

/// <summary>Đơn đặt hàng xe của Đại lý gửi Nhà phân phối.</summary>
public sealed class DealerOrder
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string OrderNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public string DealerName { get; set; } = "";
    public DealerOrderType OrderType { get; set; } = DealerOrderType.Plan;
    public string OrderMonth { get; set; } = ""; // yyyy-MM
    public string? SalesPolicyCode { get; set; } // CSC / STANDARD / FLEET / OMNI-B2C
    public DealerOrderStatus Status { get; set; } = DealerOrderStatus.Pending;
    public int TotalQuantity { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Remark { get; set; }
    public string? RejectReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? Approved1At { get; set; }
    public DateTime? Approved2At { get; set; }
    public DateTime? CancelledAt { get; set; }

    public List<DealerOrderItem> Items { get; set; } = new();
}

/// <summary>Chi tiết dòng xe trong đơn đặt hàng đại lý.</summary>
public sealed class DealerOrderItem
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public string Model { get; set; } = "";
    public string? SpecCode { get; set; }
    public string? ColorCode { get; set; }
    public int RequestedQuantity { get; set; }
    public int ApprovedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Remark { get; set; }
}

/// <summary>Trạng thái khách hàng tiềm năng: New -> Contacted -> Qualified -> Quoted -> Converted | Lost.</summary>
public enum LeadStatus { New = 0, Contacted = 1, Quoted = 2, Converted = 3, Lost = 4, Qualified = 5 }

/// <summary>Khách hàng tiềm năng mua xe.</summary>
public sealed class SalesLead
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string InterestedModel { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string Source { get; set; } = "Showroom"; // Showroom | Website | TikTok | Shopee | Hotline | Event
    public string? SalesConsultant { get; set; }
    public LeadStatus Status { get; set; } = LeadStatus.New;
    public string? LostReasonCode { get; set; }
    public string? Note { get; set; }
    public DateTime? FirstContactedAt { get; set; }
    public DateTime? QualifiedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Trạng thái báo giá bán xe (có Discount Approval Guard > 10%).</summary>
public enum QuotationStatus { Draft = 0, Sent = 1, Accepted = 2, Converted = 3, Expired = 4, PendingApproval = 5, Approved = 6, Rejected = 7 }

/// <summary>Báo giá bán xe đa dòng cho khách hàng.</summary>
public sealed class Quotation
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string QuoteNo { get; set; } = "";
    public string? LeadCode { get; set; }
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Model { get; set; } = "";
    public string? SpecCode { get; set; }
    public string? ColorCode { get; set; }
    public string DealerCode { get; set; } = "VN001";
    public string? SalesConsultant { get; set; }
    public decimal ListPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal PromoAmount { get; set; }
    public decimal TotalPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public bool RequiresApproval { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }
    public QuotationStatus Status { get; set; } = QuotationStatus.Draft;
    public DateTime ValidUntil { get; set; } = DateTime.Today.AddDays(15);
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<QuotationItem> Items { get; set; } = new();
}

/// <summary>Dòng chi tiết xe / phụ kiện trên Báo giá đa dòng.</summary>
public sealed class QuotationItem
{
    public long Id { get; set; }
    public long QuotationId { get; set; }
    public string Model { get; set; } = "";
    public string? SpecCode { get; set; }
    public string? ColorCode { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal PromoAmount { get; set; }
    public decimal LineTotal { get; set; }
    public string? Note { get; set; }
}

/// <summary>Trạng thái hóa đơn bán xe (TT78 2.1.0 &amp; NĐ 70/2025).</summary>
public enum InvoiceStatus { Issued = 0, Cancelled = 1, Adjusted = 2, Replaced = 3, CancelledWithMinute = 4 }

/// <summary>Hóa đơn GTGT bán xe chuẩn TT78 2.1.0.</summary>
public sealed class SalesInvoice
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string? TaxCode { get; set; }
    public string? Address { get; set; }
    public string Model { get; set; } = "";
    public string? Vin { get; set; }
    public decimal VatRate { get; set; } = 10m;
    public decimal Subtotal { get; set; }
    public decimal VatAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string TemplateCode { get; set; } = "1";
    public string SeriesCode { get; set; } = "C26TAA";
    public string? AmountInWords { get; set; }
    public string? XmlContent { get; set; }
    public bool IsSignedXml { get; set; }
    public string? CqtCode { get; set; }
    public string? LookupUrl { get; set; }
    public string? CancelReason { get; set; }
    public string ActionType { get; set; } = "Original"; // Original | Adjust | Replace | CancelWithMinute
    public string? RefInvoiceNo { get; set; }
    public string? AdjustmentNote { get; set; }
    public string? MinuteNo { get; set; }
    public decimal AdjustAmount { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Issued;
    public DateTime IssuedAt { get; set; } = DateTime.Now;

    public List<SalesInvoiceItem> Items { get; set; } = new();
}

/// <summary>Dòng hàng hóa dịch vụ đa thuế suất (0% / 5% / 8% / 10% / KCT) trên HĐĐT TT78.</summary>
public sealed class SalesInvoiceItem
{
    public long Id { get; set; }
    public long InvoiceId { get; set; }
    public int LineNo { get; set; } = 1;
    public string ItemName { get; set; } = "";
    public string Unit { get; set; } = "Chiếc";
    public decimal Quantity { get; set; } = 1m;
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; } = 10m; // 0, 5, 8, 10, -1 (KCT)
    public decimal Subtotal { get; set; }
    public decimal VatAmount { get; set; }
    public decimal LineTotal { get; set; }
}

/// <summary>Nhật ký kiểm toán chuyển trạng thái & thao tác nghiệp vụ.</summary>
public sealed class AuditLog
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string EntityType { get; set; } = "";
    public string EntityCode { get; set; } = "";
    public string Action { get; set; } = "";
    public string? FromStatus { get; set; }
    public string? ToStatus { get; set; }
    public string Actor { get; set; } = "system";
    public string? Detail { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

// ===== MASTER DATA ENTITIES (Full 1:1 Enterprise Columns) =====

public sealed class MasterCustomer
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string CustomerType { get; set; } = "Individual"; // Individual | Corporate | Fleet
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? IdentityNo { get; set; }
    public string? TaxCode { get; set; }
    public string? CompanyName { get; set; }
    public string Province { get; set; } = "Hà Nội";
    public string? Address { get; set; }
    public string Tier { get; set; } = "Standard"; // Standard | Silver | Gold | VIP | Fleet
    public decimal CreditLimit { get; set; }
    public decimal CurrentDebt { get; set; }
    public bool MarketingConsent { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterModel
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string ModelCode { get; set; } = "";
    public string ModelName { get; set; } = "";
    public string SpecCode { get; set; } = "";
    public string VariantName { get; set; } = "";
    public string Segment { get; set; } = "SUV"; // Sedan | SUV | MPV | EV | Hatchback
    public string FuelType { get; set; } = "Gasoline"; // Gasoline | Hybrid | EV | Diesel
    public string Transmission { get; set; } = "AT";
    public int ModelYear { get; set; } = 2026;
    public decimal BaseListPrice { get; set; }
    public decimal FloorPrice { get; set; }
    public decimal CostPrice { get; set; }
    public decimal DefaultVatRate { get; set; } = 10m;
    public decimal RegistrationFeeRate { get; set; } = 10m;
    public int WarrantyMonths { get; set; } = 60;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterDealer
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string DealerCode { get; set; } = "";
    public string DealerName { get; set; } = "";
    public string ChannelType { get; set; } = "Showroom"; // Showroom | Website | Marketplace | B2B_Fleet
    public string Region { get; set; } = "North"; // North | Central | South
    public string Tier { get; set; } = "3S"; // 3S | 2S | 1S | Hub
    public string? TaxCode { get; set; }
    public string? Hotline { get; set; }
    public string? ManagerName { get; set; }
    public string? Address { get; set; }
    public decimal CreditLimit { get; set; }
    public decimal CurrentReceivable { get; set; }
    public decimal MinDepositPercent { get; set; } = 10m;
    public bool IsCreditBlocked { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterSalesRep
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string StaffCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string DealerCode { get; set; } = "VN001";
    public string Title { get; set; } = "TVBH"; // TVBH | TeamLead | SalesManager | B2B_AM
    public string CommissionTier { get; set; } = "Tier1_Standard"; // Tier1_Standard | Tier2_Senior | Tier3_Elite
    public decimal BaseCommissionRate { get; set; } = 1.2m;
    public decimal AcceleratorBonusRate { get; set; } = 0.5m;
    public int MonthlyUnitQuota { get; set; } = 6;
    public decimal MonthlyRevenueQuota { get; set; } = 5_000_000_000m;
    public decimal MaxDiscountPercent { get; set; } = 5m;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterPriceRule
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string RuleCode { get; set; } = "";
    public string RuleName { get; set; } = "";
    public string PolicyCode { get; set; } = "STANDARD"; // STANDARD | CSC | FLEET | OMNI-B2C
    public string ModelCode { get; set; } = "";
    public string ChannelType { get; set; } = "Showroom";
    public decimal RetailListPrice { get; set; }
    public decimal WholesalePrice { get; set; }
    public decimal MaxRepDiscountPercent { get; set; } = 5m;
    public decimal MaxManagerDiscountPercent { get; set; } = 10m;
    public decimal MinDepositPercent { get; set; } = 10m;
    public DateTime EffectiveFrom { get; set; } = DateTime.Today.AddDays(-30);
    public DateTime EffectiveTo { get; set; } = DateTime.Today.AddDays(180);
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterVinUnit
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Vin { get; set; } = "";
    public string? EngineNo { get; set; }
    public string ModelCode { get; set; } = "";
    public string ModelName { get; set; } = "";
    public string ColorName { get; set; } = "Trắng";
    public string WarehouseName { get; set; } = "Kho Trung tâm Hà Nội";
    public int ManufactureYear { get; set; } = 2026;
    public string UnitStatus { get; set; } = "Available"; // Available | Reserved | InDelivery | Sold
    public string PdiStatus { get; set; } = "Passed"; // Pending | Passed | Failed
    public string? ReservedOrderCode { get; set; }
    public decimal CostPrice { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterVehicleColor
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string ColorCode { get; set; } = "";
    public string ColorName { get; set; } = "";
    public string ColorCategory { get; set; } = "Standard"; // Standard | Metallic | Special | TwoTone
    public string HexCode { get; set; } = "#FFFFFF";
    public string InteriorColorName { get; set; } = "Đen";
    public decimal SurchargeAmount { get; set; }
    public int EstimatedLeadDays { get; set; } = 7;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterPromotion
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PromoCode { get; set; } = "";
    public string PromoName { get; set; } = "";
    public string PromoType { get; set; } = "CashDiscount"; // CashDiscount | RegistrationSupport | AccessoryGift | InsuranceGift | EvCharging | MarketplaceVoucher
    public string DiscountType { get; set; } = "FixedAmount"; // FixedAmount | Percentage
    public decimal DiscountValue { get; set; }
    public decimal MaxCapAmount { get; set; }
    public string ApplicableChannels { get; set; } = "Showroom,Website,TikTok,Shopee,B2B_Fleet";
    public bool IsStackable { get; set; }
    public decimal TotalBudget { get; set; }
    public decimal UsedBudget { get; set; }
    public int MaxRedemptions { get; set; } = 100;
    public int UsedRedemptions { get; set; }
    public DateTime ValidFrom { get; set; } = DateTime.Today.AddDays(-30);
    public DateTime ValidTo { get; set; } = DateTime.Today.AddDays(180);
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterWarehouse
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string WarehouseCode { get; set; } = "";
    public string WarehouseName { get; set; } = "";
    public string WarehouseType { get; set; } = "ShowroomLot"; // CentralFactory | PortYard | RegionalHub | ShowroomLot
    public string DealerCode { get; set; } = "VN001";
    public string Province { get; set; } = "Hà Nội";
    public string? Address { get; set; }
    public int CapacityUnits { get; set; } = 80;
    public string? ManagerName { get; set; }
    public string? ManagerPhone { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterTransporter
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string TransporterCode { get; set; } = "";
    public string TransporterName { get; set; } = "";
    public string ServiceType { get; set; } = "CarCarrier"; // CarCarrier | Flatbed | ThirdParty3PL | SelfPickup
    public string? TaxCode { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? DefaultPlateNos { get; set; }
    public decimal BaseFeePerKm { get; set; } = 28_000m;
    public int SlaHoursIntraCity { get; set; } = 12;
    public int SlaHoursInterProvince { get; set; } = 48;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterBankPartner
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string BankCode { get; set; } = "";
    public string BankName { get; set; } = "";
    public decimal MaxLtvPercent { get; set; } = 80m;
    public int MaxTenorMonths { get; set; } = 84;
    public decimal PreferentialRate { get; set; } = 7.9m;
    public int SlaApprovalDays { get; set; } = 2;
    public string? ContactRmName { get; set; }
    public string? ContactRmPhone { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterPaymentMethod
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string MethodCode { get; set; } = "";
    public string MethodName { get; set; } = "";
    public string MethodType { get; set; } = "BankTransfer"; // Cash | BankTransfer | VietQR | MiniPay | POS | BankDisbursement | MarketplaceEscrow
    public string? BankAccountNo { get; set; }
    public string? BankName { get; set; }
    public decimal GatewayFeePercent { get; set; }
    public bool AutoVerifyEnabled { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class MasterInvoiceSeries
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string TemplateCode { get; set; } = "1";
    public string SeriesCode { get; set; } = "C26TAA";
    public int StartNumber { get; set; } = 1;
    public int CurrentNumber { get; set; } = 100;
    public int EndNumber { get; set; } = 999999;
    public decimal DefaultTaxRate { get; set; } = 10m;
    public string TvanProvider { get; set; } = "Hilo"; // Hilo | QinvoiceLite
    public bool IsDefault { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

// ===== WAVE 2-3 WORKFLOW ENTITIES (Bank Loans, Refunds, SLA Automation) =====

public sealed class BankLoanProfile
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string LoanNo { get; set; } = "";
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string BankCode { get; set; } = "TCB";
    public string BankName { get; set; } = "Techcombank";
    public decimal LoanAmount { get; set; }
    public decimal LtvPercent { get; set; } = 75m;
    public int TenorMonths { get; set; } = 60;
    public decimal InterestRate { get; set; } = 7.9m;
    public string Status { get; set; } = "Submitted"; // Draft | Submitted | Appraised | GuaranteeIssued | Disbursed | Rejected
    public string? GuaranteeNo { get; set; }
    public string? RejectReason { get; set; }
    public string? Note { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.Now;
    public DateTime? ApprovedAt { get; set; }
    public DateTime? DisbursedAt { get; set; }
}

public sealed class RefundVoucher
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string VoucherNo { get; set; } = "";
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public decimal PaidTotal { get; set; }
    public decimal ForfeitFee { get; set; }
    public decimal RefundAmount { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "Pending"; // Pending | Approved | Paid | Rejected
    public string MethodCode { get; set; } = "BankTransfer";
    public string? BankAccountNo { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ApprovedAt { get; set; }
    public DateTime? PaidAt { get; set; }
}

public sealed class SlaAlert
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string AlertCode { get; set; } = "";
    public string RuleId { get; set; } = "AUTO-01"; // AUTO-01..AUTO-08
    public string Severity { get; set; } = "High"; // High | Medium | Low
    public string EntityType { get; set; } = "";
    public string EntityCode { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? AssignedTo { get; set; }
    public string Status { get; set; } = "Open"; // Open | Acknowledged | Resolved
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ResolvedAt { get; set; }
}
