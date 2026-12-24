using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;
using MiniSales.Services;
using Xunit;

namespace MiniSales.Tests;

public class EnterpriseFlowAndMasterTests : IClassFixture<ExportWebApplicationFactory>
{
    private readonly ExportWebApplicationFactory _factory;

    public EnterpriseFlowAndMasterTests(ExportWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static (AppDbContext db, ISalesService sales, IDeliveryOrderService dos, IDealerOrderService dealer, IMasterService master, IBiReportService bi, SqliteConnection conn) NewSvcs()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        db.Database.EnsureCreated();
        var tc = new TenantContext();
        return (db, new SalesService(db, tc), new DeliveryOrderService(db, tc), new DealerOrderService(db, tc), new MasterService(db, tc), new BiReportService(db, tc), conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task DeepStateMachine_DiscountGuardOver10Percent_Contract_VinUnique_DO_TT78_Close()
    {
        var (db, sales, dos, _, _, _, conn) = NewSvcs();
        using (conn)
        {
            await Seeder.SeedAsync(db);

            // 1. Lead -> Contacted -> Qualified
            var ld = J(await sales.CreateLeadAsync(new CreateLeadDto("Nguyễn Văn Test", "0905551122", "test@vn.vn", "Santa Fe 2.5 HTRAC", "VN001", "Website", "Phạm Văn Hải", null)));
            var leadCode = ld.GetProperty("Code").GetString()!;
            await sales.ContactLeadAsync(leadCode, "Đã gọi tư vấn");
            var qual = J(await sales.QualifyLeadAsync(leadCode, "Đủ điều kiện"));
            Assert.Equal("Qualified", qual.GetProperty("status").GetString());

            // 2. Multi-line Quotation with >10% discount -> Discount Approval Guard blocks Send until Approved
            var q = J(await sales.CreateQuotationAsync(new CreateQuotationDto(
                leadCode, "Nguyễn Văn Test", "0905551122", "Santa Fe 2.5 HTRAC", "SF25-PRE", "Trắng", "VN001",
                1_365_000_000m, 150_000_000m, 0m, "Giảm >10%", "Phạm Văn Hải",
                new List<CreateQuotationItemDto>
                {
                    new("Santa Fe 2.5 HTRAC", "SF25-PRE", "Trắng", 1, 1_365_000_000m, 150_000_000m, 0m, null)
                })));
            var quoteNo = q.GetProperty("QuoteNo").GetString()!;
            Assert.True(q.GetProperty("RequiresApproval").GetBoolean());
            Assert.True(q.GetProperty("DiscountPercent").GetDecimal() > 10m);

            // Blocked send before approval
            await Assert.ThrowsAsync<InvalidOperationException>(() => sales.SendQuotationAsync(quoteNo));
            await Assert.ThrowsAsync<InvalidOperationException>(() => sales.ConvertQuotationToOrderAsync(quoteNo, null));

            // Submit -> Approve -> Send -> Accept -> Convert
            await sales.SubmitQuotationApprovalAsync(quoteNo);
            var appQ = J(await sales.ApproveQuotationAsync(quoteNo, "director@minisales.local"));
            Assert.Equal("Approved", appQ.GetProperty("status").GetString());

            await sales.SendQuotationAsync(quoteNo);
            await sales.AcceptQuotationAsync(quoteNo);

            var vin = "KMHS26VIN00000101";
            var conv = J(await sales.ConvertQuotationToOrderAsync(quoteNo, new ConvertQuoteDto(vin, "Website")));
            var orderCode = conv.GetProperty("orderCode").GetString()!;

            // VIN Uniqueness Guard blocks assigning same VIN to another active order
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                sales.CreateAsync(new CreateOrderDto("Khách Trùng VIN", "0911223344", vin, "Santa Fe 2.5 HTRAC", "VN001", 1_365_000_000m, 0m)));

            // Backdoor direct deliver is blocked
            await Assert.ThrowsAsync<InvalidOperationException>(() => sales.DeliverAsync(orderCode));

            // Pay 100% -> DO Create -> Approve -> Dispatch -> Complete -> Invoice -> Close
            await sales.PayAsync(orderCode, "Payment", 1_215_000_000m, "PAY-FULL-TEST", "VietQR");
            var dOrder = J(await dos.CreateAsync(new CreateDeliveryOrderDto(orderCode, "Nguyễn Văn Test", "0905551122", "Hà Nội", "Xe lồng HN", "29C-999.88", null, null)));
            var doNo = dOrder.GetProperty("deliveryOrderNo").GetString()!;
            await dos.ApproveAsync(doNo);
            var disp = J(await dos.DispatchAsync(doNo));
            Assert.Equal("InTransit", disp.GetProperty("status").GetString());
            await dos.CompleteAsync(doNo, new CompleteDeliveryOrderDto("Bàn giao đủ 2 chìa", null, 15, 2));

            // Issue Invoice + TT78 Validate
            var inv = J(await sales.IssueInvoiceAsync(orderCode, new IssueInvoiceDto("0109998887", "Hà Nội", 10m)));
            var invNo = inv.GetProperty("InvoiceNo").GetString()!;
            var xml = await sales.GetInvoiceXmlAsync(invNo);
            Assert.NotNull(xml);
            Assert.Contains("<HDon>", xml!);
            Assert.Contains("<TgTTTBChu>", xml!);

            var val = J(await sales.ValidateTt78Async(invNo));
            // 10 tiêu chí nội dung đạt; chữ ký số và mã cơ quan thuế chưa có vì app chưa nối cổng
            Assert.Equal(10, val.GetProperty("passedCount").GetInt32());
            Assert.All(val.GetProperty("checks").EnumerateArray(), c => Assert.Equal(c.GetProperty("id").GetInt32() <= 10, c.GetProperty("passed").GetBoolean()));

            // Close Order
            var closed = J(await sales.CloseOrderAsync(orderCode));
            Assert.Equal("Closed", closed.GetProperty("status").GetString());
        }
    }

    [Fact]
    public async Task CancelDepositedOrder_ComputesRefund_ReleasesVin_AndCancelsOpenDO()
    {
        var (db, sales, dos, _, _, _, conn) = NewSvcs();
        using (conn)
        {
            await Seeder.SeedAsync(db);
            var vin = "KMHS26VIN00000102";
            var ord = J(await sales.CreateAsync(new CreateOrderDto("Khách Hủy Cọc", "0912000999", vin, "Santa Fe Hybrid", "VN001", 1_369_000_000m, 0m)));
            var orderCode = ord.GetProperty("Code").GetString()!;
            await sales.PayAsync(orderCode, "Deposit", 100_000_000m, "DEP-CANCEL-1");

            var dOrder = J(await dos.CreateAsync(new CreateDeliveryOrderDto(orderCode, "Tài xế", "0901", "Kho HN", null, null, null, null)));
            var doNo = dOrder.GetProperty("deliveryOrderNo").GetString()!;

            var cancelled = J(await sales.CancelAsync(orderCode, "Khách đổi kế hoạch", 20_000_000m));
            Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
            Assert.Equal(20_000_000m, cancelled.GetProperty("ForfeitFee").GetDecimal());
            Assert.Equal(80_000_000m, cancelled.GetProperty("RefundAmount").GetDecimal());

            // VIN is released back to Available
            var masterVin = await db.MasterVinUnits.FirstAsync(v => v.Vin == vin);
            Assert.Equal("Available", masterVin.UnitStatus);

            // Linked DO was cancelled automatically
            var doRow = await db.DeliveryOrders.FirstAsync(d => d.DeliveryOrderNo == doNo);
            Assert.Equal(DeliveryOrderStatus.Cancelled, doRow.Status);
        }
    }

    [Fact]
    public async Task DealerOrder_Approve1AndApprove2_PersistsRecalculatedTotalsToDb()
    {
        var (db, _, _, dealer, _, _, conn) = NewSvcs();
        using (conn)
        {
            var ord = J(await dealer.CreateAsync(new CreateDealerOrderDto("VN001", "Hyundai Đông Đô", "Plan", "2026-05", "CSC", null,
                new List<CreateDealerOrderItemDto> { new("Santa Fe 2.5 HTRAC", "SF25-PRE", "Trắng", 5, 1_300_000_000m, null) })));
            var orderNo = ord.GetProperty("orderNo").GetString()!;

            await dealer.Approve1Async(orderNo, new ApproveDealerOrderDto(
                new List<ApproveItemQtyDto> { new("Santa Fe 2.5 HTRAC", "Trắng", 3) }, "Cắt giảm 3 xe"));
            await dealer.Approve2Async(orderNo);

            var dbOrder = await db.DealerOrders.Include(x => x.Items).FirstAsync(x => x.OrderNo == orderNo);
            Assert.Equal(3, dbOrder.TotalQuantity);
            Assert.Equal(3_900_000_000m, dbOrder.TotalAmount);
            Assert.Equal(3_900_000_000m, dbOrder.Items[0].TotalAmount);
        }
    }

    [Fact]
    public async Task MasterEndpoints_CrudPagination_And_ExportEndpoints_Return200()
    {
        using var client = _factory.CreateAuthenticatedClient();

        // List paginated models
        var modelsResp = await client.GetAsync("/api/v1/masters/models?page=1&pageSize=15");
        Assert.Equal(HttpStatusCode.OK, modelsResp.StatusCode);
        var modelsJson = await modelsResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(modelsJson.GetProperty("totalCount").GetInt32() >= 12);
        Assert.Equal(15, modelsJson.GetProperty("pageSize").GetInt32());

        // Create & Delete customer
        var createCust = await client.PostAsJsonAsync("/api/v1/masters/customers", new
        {
            code = "KH-TEST-01",
            customerType = "Corporate",
            fullName = "Công ty Test CRUD",
            phone = "0909111222",
            email = "crud@test.vn",
            taxCode = "0109876543",
            province = "Hà Nội",
            tier = "VIP",
            creditLimit = 1_000_000_000m,
            currentDebt = 0m
        });
        Assert.Equal(HttpStatusCode.OK, createCust.StatusCode);
        var created = await createCust.Content.ReadFromJsonAsync<JsonElement>();
        long id = created.GetProperty("id").GetInt64();

        var delResp = await client.DeleteAsync($"/api/v1/masters/customers/{id}");
        Assert.Equal(HttpStatusCode.OK, delResp.StatusCode);

        // Export Master Excel & PDF
        var mXlsx = await client.GetAsync("/api/v1/masters/dealers/export.xlsx");
        Assert.Equal(HttpStatusCode.OK, mXlsx.StatusCode);
        var xBytes = await mXlsx.Content.ReadAsByteArrayAsync();
        Assert.Equal((byte)'P', xBytes[0]);
        Assert.Equal((byte)'K', xBytes[1]);

        var mPdf = await client.GetAsync("/api/v1/masters/dealers/export.pdf");
        Assert.Equal(HttpStatusCode.OK, mPdf.StatusCode);
        var pBytes = await mPdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pBytes, 0, 5));
    }

    [Fact]
    public async Task BiReportEndpoint_And_BiExports_Return200_WithValidBinaries()
    {
        using var client = _factory.CreateAuthenticatedClient();

        var biResp = await client.GetAsync("/api/v1/reports/sales-bi");
        Assert.Equal(HttpStatusCode.OK, biResp.StatusCode);
        var biJson = await biResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(biJson.GetProperty("summary").GetProperty("netRevenue").GetDecimal() > 0m);
        Assert.True(biJson.GetProperty("funnel").GetProperty("stages").GetArrayLength() >= 5);
        Assert.True(biJson.GetProperty("byDealer").GetArrayLength() > 0);
        Assert.True(biJson.GetProperty("arBuckets").GetArrayLength() == 4);

        var biXlsx = await client.GetAsync("/api/v1/export/sales-bi.xlsx");
        Assert.Equal(HttpStatusCode.OK, biXlsx.StatusCode);
        var xb = await biXlsx.Content.ReadAsByteArrayAsync();
        using (var ms = new MemoryStream(xb))
        using (var wb = new XLWorkbook(ms))
        {
            Assert.True(wb.Worksheets.Contains("TongQuan_BI"));
            Assert.True(wb.Worksheets.Contains("DoanhThu_DaiLy"));
            Assert.True(wb.Worksheets.Contains("TuoiNo_AR"));
        }

        var biPdf = await client.GetAsync("/api/v1/export/sales-bi.pdf");
        Assert.Equal(HttpStatusCode.OK, biPdf.StatusCode);
        var pb = await biPdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pb, 0, 5));
    }
}
