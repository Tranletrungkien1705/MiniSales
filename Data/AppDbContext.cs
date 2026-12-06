using Microsoft.EntityFrameworkCore;
using MiniSales.Models;

namespace MiniSales.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> opt) : DbContext(opt)
{
    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<SalesOrder> Orders => Set<SalesOrder>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<DeliveryOrder> DeliveryOrders => Set<DeliveryOrder>();
    public DbSet<DealerOrder> DealerOrders => Set<DealerOrder>();
    public DbSet<DealerOrderItem> DealerOrderItems => Set<DealerOrderItem>();
    public DbSet<SalesLead> Leads => Set<SalesLead>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<SalesInvoice> Invoices => Set<SalesInvoice>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<SalesOrder>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<SalesOrder>().Property(x => x.Status).HasConversion<int>();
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
        b.Entity<SalesInvoice>().HasIndex(x => new { x.OrgId, x.InvoiceNo }).IsUnique();
        b.Entity<SalesInvoice>().Property(x => x.Status).HasConversion<int>();
    }
}
