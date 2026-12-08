using Microsoft.EntityFrameworkCore;
using MiniSales.Models;

namespace MiniSales.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> opt) : DbContext(opt)
{
    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<SalesOrder> Orders => Set<SalesOrder>();
    public DbSet<SalesContract> Contracts => Set<SalesContract>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<DeliveryOrder> DeliveryOrders => Set<DeliveryOrder>();
    public DbSet<DealerOrder> DealerOrders => Set<DealerOrder>();
    public DbSet<DealerOrderItem> DealerOrderItems => Set<DealerOrderItem>();
    public DbSet<SalesLead> Leads => Set<SalesLead>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationItem> QuotationItems => Set<QuotationItem>();
    public DbSet<SalesInvoice> Invoices => Set<SalesInvoice>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Master Data
    public DbSet<MasterCustomer> MasterCustomers => Set<MasterCustomer>();
    public DbSet<MasterModel> MasterModels => Set<MasterModel>();
    public DbSet<MasterDealer> MasterDealers => Set<MasterDealer>();
    public DbSet<MasterSalesRep> MasterSalesReps => Set<MasterSalesRep>();
    public DbSet<MasterPriceRule> MasterPriceRules => Set<MasterPriceRule>();
    public DbSet<MasterVinUnit> MasterVinUnits => Set<MasterVinUnit>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<SalesOrder>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<SalesOrder>().Property(x => x.Status).HasConversion<int>();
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
        b.Entity<AuditLog>().HasIndex(x => new { x.OrgId, x.EntityType, x.EntityCode });

        b.Entity<MasterCustomer>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<MasterModel>().HasIndex(x => new { x.OrgId, x.SpecCode }).IsUnique();
        b.Entity<MasterDealer>().HasIndex(x => new { x.OrgId, x.DealerCode }).IsUnique();
        b.Entity<MasterSalesRep>().HasIndex(x => new { x.OrgId, x.StaffCode }).IsUnique();
        b.Entity<MasterPriceRule>().HasIndex(x => new { x.OrgId, x.RuleCode }).IsUnique();
        b.Entity<MasterVinUnit>().HasIndex(x => new { x.OrgId, x.Vin }).IsUnique();
    }
}
