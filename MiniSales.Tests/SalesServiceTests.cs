using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;
using MiniSales.Services;
using Xunit;

namespace MiniSales.Tests;

public class SalesServiceTests
{
    private static (AppDbContext db, ISalesService sales, IDeliveryOrderService dos, IDealerOrderService dealer, SqliteConnection conn) NewSvcs()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        db.Database.EnsureCreated();
        var tc = new TenantContext();
        return (db, new SalesService(db, tc), new DeliveryOrderService(db, tc), new DealerOrderService(db, tc), conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task Lead_Quotation_Order_Pay_Deliver_Invoice_FullPipeline()
    {
        var (_, sales, dos, _, conn) = NewSvcs();
        using (conn)
        {
            var lead = J(await sales.CreateLeadAsync(new CreateLeadDto("Phạm Tuấn", "0901234567", null, "Tucson 2.0", "VN001", "Showroom", "Hải", null)));
            string leadCode = lead.GetProperty("Code").GetString()!;

            var q = J(await sales.ConvertLeadToQuoteAsync(leadCode, 900_000_000m, 20_000_000m));
            string quoteNo = q.GetProperty("QuoteNo").GetString()!;
            await sales.SendQuotationAsync(quoteNo);

            var ord = J(await sales.ConvertQuotationToOrderAsync(quoteNo, new ConvertQuoteDto("KMHCT41TEST0001")));
            string orderCode = ord.GetProperty("orderCode").GetString()!;

            // Chưa thanh toán đủ không thể giao hoặc xuất hóa đơn
            await Assert.ThrowsAsync<InvalidOperationException>(() => sales.DeliverAsync(orderCode));
            await Assert.ThrowsAsync<InvalidOperationException>(() => sales.IssueInvoiceAsync(orderCode, null));

            // Đặt cọc 50tr -> Deposited, vượt số phải trả -> throw
            var dep = J(await sales.PayAsync(orderCode, "Deposit", 50_000_000m, "DEP-1"));
            Assert.Equal("Deposited", dep.GetProperty("status").GetString());
            await Assert.ThrowsAsync<InvalidOperationException>(() => sales.PayAsync(orderCode, "Payment", 900_000_000m, null));

            // Thanh toán nốt 830tr -> Paid
            var paid = J(await sales.PayAsync(orderCode, "Payment", 830_000_000m, "PAY-2"));
            Assert.Equal("Paid", paid.GetProperty("status").GetString());

            // Lệnh giao xe: Create -> Approve -> Complete (đồng bộ Order -> Delivered)
            var dOrder = J(await dos.CreateAsync(new CreateDeliveryOrderDto(orderCode, "Tài xế A", "0912", "Hà Nội", null, null, null, null)));
            string doNo = dOrder.GetProperty("deliveryOrderNo").GetString()!;
            await dos.ApproveAsync(doNo);
            var comp = J(await dos.CompleteAsync(doNo, new CompleteDeliveryOrderDto("Đã bàn giao", null)));
            Assert.Equal("Delivered", comp.GetProperty("orderStatus").GetString());

            // Xuất hóa đơn GTGT và chặn xuất trùng
            var inv = J(await sales.IssueInvoiceAsync(orderCode, new IssueInvoiceDto("0101234567", "Hà Nội")));
            Assert.Equal(880_000_000m, inv.GetProperty("TotalAmount").GetDecimal());
            await Assert.ThrowsAsync<InvalidOperationException>(() => sales.IssueInvoiceAsync(orderCode, null));
        }
    }

    [Fact]
    public async Task DealerOrder_TwoLevelApproval_And_Guards()
    {
        var (_, _, _, dealer, conn) = NewSvcs();
        using (conn)
        {
            var ord = J(await dealer.CreateAsync(new CreateDealerOrderDto("VN001", "Hyundai Đông Đô", "Plan", "2026-04", "CSC", null,
                new List<CreateDealerOrderItemDto> { new("Santa Fe", "SF25", "Trắng", 4, 1_300_000_000m, null) })));
            string orderNo = ord.GetProperty("orderNo").GetString()!;

            // Chưa duyệt C1 không thể duyệt C2
            await Assert.ThrowsAsync<InvalidOperationException>(() => dealer.Approve2Async(orderNo));

            await dealer.Approve1Async(orderNo, new ApproveDealerOrderDto(new List<ApproveItemQtyDto> { new("Santa Fe", "Trắng", 3) }, "Duyệt 3 xe"));
            var a2 = J(await dealer.Approve2Async(orderNo));
            Assert.Equal("Approved2", a2.GetProperty("status").GetString());
            Assert.Equal(3, a2.GetProperty("totalQuantity").GetInt32());

            // Đã chốt C2 không thể hủy
            await Assert.ThrowsAsync<InvalidOperationException>(() => dealer.CancelAsync(orderNo, null));
        }
    }

    [Fact]
    public async Task Seeder_IsIdempotent_AndBackfillsRichData()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using (conn)
        {
            var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
            var db = new AppDbContext(opt);
            await Seeder.SeedAsync(db);
            await Seeder.SeedAsync(db);
            Assert.Equal(20, await db.Orders.CountAsync());
            Assert.Equal(18, await db.DeliveryOrders.CountAsync());
            Assert.Equal(18, await db.DealerOrders.CountAsync());
            Assert.Equal(18, await db.Leads.CountAsync());
            Assert.Equal(16, await db.Quotations.CountAsync());
            Assert.Equal(10, await db.Invoices.CountAsync());
        }
    }
}
