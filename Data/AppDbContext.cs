using Microsoft.EntityFrameworkCore;
using MiniSales.Models;

namespace MiniSales.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> opt) : DbContext(opt)
{
    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<SalesOrder> Orders => Set<SalesOrder>();
    public DbSet<SalesOrderItem> OrderItems => Set<SalesOrderItem>();
    public DbSet<SalesContract> Contracts => Set<SalesContract>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<DeliveryOrder> DeliveryOrders => Set<DeliveryOrder>();
    public DbSet<DealerOrder> DealerOrders => Set<DealerOrder>();
    public DbSet<DealerOrderItem> DealerOrderItems => Set<DealerOrderItem>();
    public DbSet<SalesLead> Leads => Set<SalesLead>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationItem> QuotationItems => Set<QuotationItem>();
    public DbSet<SalesInvoice> Invoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceItem> InvoiceItems => Set<SalesInvoiceItem>();
    public DbSet<BankLoanProfile> BankLoans => Set<BankLoanProfile>();
    public DbSet<RefundVoucher> RefundVouchers => Set<RefundVoucher>();
    public DbSet<SlaAlert> SlaAlerts => Set<SlaAlert>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Master Data (10+ screens)
    public DbSet<MasterCustomer> MasterCustomers => Set<MasterCustomer>();
    public DbSet<MasterModel> MasterModels => Set<MasterModel>();
    public DbSet<MasterDealer> MasterDealers => Set<MasterDealer>();
    public DbSet<MasterSalesRep> MasterSalesReps => Set<MasterSalesRep>();
    public DbSet<MasterPriceRule> MasterPriceRules => Set<MasterPriceRule>();
    public DbSet<MasterVinUnit> MasterVinUnits => Set<MasterVinUnit>();
    public DbSet<MasterVehicleColor> MasterVehicleColors => Set<MasterVehicleColor>();
    public DbSet<MasterPromotion> MasterPromotions => Set<MasterPromotion>();
    public DbSet<MasterWarehouse> MasterWarehouses => Set<MasterWarehouse>();
    public DbSet<MasterTransporter> MasterTransporters => Set<MasterTransporter>();
    public DbSet<MasterBankPartner> MasterBankPartners => Set<MasterBankPartner>();
    public DbSet<MasterPaymentMethod> MasterPaymentMethods => Set<MasterPaymentMethod>();
    public DbSet<MasterInvoiceSeries> MasterInvoiceSeries => Set<MasterInvoiceSeries>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<SalesOrder>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<SalesOrder>().Property(x => x.Status).HasConversion<int>();
        b.Entity<SalesOrder>().HasMany(x => x.Items).WithOne().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<SalesContract>().HasIndex(x => new { x.OrgId, x.ContractNo }).IsUnique();
        b.Entity<SalesContract>().Property(x => x.Status).HasConversion<int>();
        b.Entity<DeliveryOrder>().HasIndex(x => new { x.OrgId, x.DeliveryOrderNo }).IsUnique();
        b.Entity<DeliveryOrder>().Property(x => x.Status).HasConversion<int>();
        b.Entity<DealerOrder>().HasIndex(x => new { x.OrgId, x.OrderNo }).IsUnique();
        b.Entity<DealerOrder>().Property(x => x.OrderType).HasConversion<int>();
        b.Entity<DealerOrder>().Property(x => x.Status).HasConversion<int>();
        b.Entity<DealerOrder>().HasMany(x => x.Items).WithOne().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<SalesLead>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<SalesLead>().Property(x => x.Status).HasConversion<int>();
        b.Entity<Quotation>().HasIndex(x => new { x.OrgId, x.QuoteNo }).IsUnique();
        b.Entity<Quotation>().Property(x => x.Status).HasConversion<int>();
        b.Entity<Quotation>().HasMany(x => x.Items).WithOne().HasForeignKey(x => x.QuotationId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<SalesInvoice>().HasIndex(x => new { x.OrgId, x.InvoiceNo }).IsUnique();
        b.Entity<SalesInvoice>().Property(x => x.Status).HasConversion<int>();
        b.Entity<SalesInvoice>().HasMany(x => x.Items).WithOne().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<BankLoanProfile>().HasIndex(x => new { x.OrgId, x.LoanNo }).IsUnique();
        b.Entity<RefundVoucher>().HasIndex(x => new { x.OrgId, x.VoucherNo }).IsUnique();
        b.Entity<SlaAlert>().HasIndex(x => new { x.OrgId, x.AlertCode }).IsUnique();
        b.Entity<AuditLog>().HasIndex(x => new { x.OrgId, x.EntityType, x.EntityCode });

        b.Entity<MasterCustomer>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<MasterModel>().HasIndex(x => new { x.OrgId, x.SpecCode }).IsUnique();
        b.Entity<MasterDealer>().HasIndex(x => new { x.OrgId, x.DealerCode }).IsUnique();
        b.Entity<MasterSalesRep>().HasIndex(x => new { x.OrgId, x.StaffCode }).IsUnique();
        b.Entity<MasterPriceRule>().HasIndex(x => new { x.OrgId, x.RuleCode }).IsUnique();
        b.Entity<MasterVinUnit>().HasIndex(x => new { x.OrgId, x.Vin }).IsUnique();
        b.Entity<MasterVehicleColor>().HasIndex(x => new { x.OrgId, x.ColorCode }).IsUnique();
        b.Entity<MasterPromotion>().HasIndex(x => new { x.OrgId, x.PromoCode }).IsUnique();
        b.Entity<MasterWarehouse>().HasIndex(x => new { x.OrgId, x.WarehouseCode }).IsUnique();
        b.Entity<MasterTransporter>().HasIndex(x => new { x.OrgId, x.TransporterCode }).IsUnique();
        b.Entity<MasterBankPartner>().HasIndex(x => new { x.OrgId, x.BankCode }).IsUnique();
        b.Entity<MasterPaymentMethod>().HasIndex(x => new { x.OrgId, x.MethodCode }).IsUnique();
        b.Entity<MasterInvoiceSeries>().HasIndex(x => new { x.OrgId, x.SeriesCode }).IsUnique();
    }
}
