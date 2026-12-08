using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using MiniSales.Models;
using Xunit;

namespace MiniSales.Tests;

public class Wave2And3Tests : IClassFixture<ExportWebApplicationFactory>
{
    private readonly ExportWebApplicationFactory _factory;

    public Wave2And3Tests(ExportWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("colors")]
    [InlineData("promotions")]
    [InlineData("warehouses")]
    [InlineData("transporters")]
    [InlineData("banks")]
    [InlineData("payment-methods")]
    [InlineData("invoice-series")]
    public async Task Wave2MasterResources_ListAndExports_Return200_WithValidBinaries(string resource)
    {
        using var client = _factory.CreateAuthenticatedClient();

        var listResp = await client.GetAsync($"/api/v1/masters/{resource}?page=1&pageSize=15");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var listJson = await listResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(listJson.GetProperty("totalCount").GetInt32() >= 1);

        var xlsxResp = await client.GetAsync($"/api/v1/masters/{resource}/export.xlsx");
        Assert.Equal(HttpStatusCode.OK, xlsxResp.StatusCode);
        var xb = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.True(xb.Length > 100);
        Assert.Equal((byte)'P', xb[0]);
        Assert.Equal((byte)'K', xb[1]);

        var pdfResp = await client.GetAsync($"/api/v1/masters/{resource}/export.pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pb = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pb.Length > 500);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pb, 0, 5));
    }

    [Fact]
    public async Task Wave2MasterCrud_CreateUpdateDelete_ColorAndPromo()
    {
        using var client = _factory.CreateAuthenticatedClient();

        var createColor = await client.PostAsJsonAsync("/api/v1/masters/colors", new
        {
            colorCode = "M-TEST-99",
            colorName = "Xanh Lục Bảo Test",
            colorCategory = "Special",
            hexCode = "#065F46",
            interiorColorName = "Nâu Da",
            surchargeAmount = 12_000_000m,
            estimatedLeadDays = 10,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, createColor.StatusCode);
        var colorJson = await createColor.Content.ReadFromJsonAsync<JsonElement>();
        var id = colorJson.GetProperty("id").GetInt64();

        var updateColor = await client.PutAsJsonAsync($"/api/v1/masters/colors/{id}", new
        {
            colorCode = "M-TEST-99",
            colorName = "Xanh Lục Bảo Sửa",
            colorCategory = "Special",
            hexCode = "#047857",
            interiorColorName = "Đen",
            surchargeAmount = 15_000_000m,
            estimatedLeadDays = 12,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, updateColor.StatusCode);

        var delColor = await client.DeleteAsync($"/api/v1/masters/colors/{id}");
        Assert.Equal(HttpStatusCode.OK, delColor.StatusCode);
    }

    [Fact]
    public async Task BankLoan_GuaranteeUnlocksDelivery_DisbursementPaysOrder()
    {
        using var client = _factory.CreateAuthenticatedClient();

        var ordResp = await client.PostAsJsonAsync("/api/orders", new
        {
            customerName = "Khách Vay Ngân Hàng",
            phone = "0903334455",
            vin = "KMHS26VINW2000101",
            model = "Tucson 2.0 Đặc Biệt",
            dealerCode = "VN001",
            listPrice = 939_000_000m,
            discount = 0m,
            channel = "Showroom"
        });
        Assert.Equal(HttpStatusCode.OK, ordResp.StatusCode);
        var ord = await ordResp.Content.ReadFromJsonAsync<JsonElement>();
        var orderCode = ord.GetProperty("code").GetString()!;

        await client.PostAsJsonAsync($"/api/orders/{orderCode}/deposit", new { amount = 200_000_000m, refNo = "DEP-BANK-1" });

        // Submit Bank Loan for remaining 739M
        var loanResp = await client.PostAsJsonAsync("/api/v1/bank-loans", new
        {
            orderCode,
            bankCode = "VCB",
            loanAmount = 739_000_000m,
            tenorMonths = 60,
            interestRate = 7.9m,
            note = "Vay 78%"
        });
        Assert.Equal(HttpStatusCode.OK, loanResp.StatusCode);
        var loanJson = await loanResp.Content.ReadFromJsonAsync<JsonElement>();
        var loanNo = loanJson.GetProperty("loanNo").GetString()!;

        // Issue Guarantee -> HasBankGuarantee = true
        var guarResp = await client.PostAsJsonAsync($"/api/v1/bank-loans/{loanNo}/transition", new
        {
            status = "GuaranteeIssued",
            guaranteeNo = "BL-VCB-999"
        });
        Assert.Equal(HttpStatusCode.OK, guarResp.StatusCode);

        // Create DO -> Approve -> Complete should succeed because GuaranteeIssued unlocked DO delivery!
        var doResp = await client.PostAsJsonAsync("/api/delivery-orders", new
        {
            orderCode,
            recipientName = "Khách Vay Ngân Hàng",
            recipientPhone = "0903334455",
            deliveryAddress = "Hà Nội"
        });
        Assert.Equal(HttpStatusCode.OK, doResp.StatusCode);
        var doNo = (await doResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("deliveryOrderNo").GetString()!;
        await client.PostAsync($"/api/delivery-orders/{doNo}/approve", null);
        var completeResp = await client.PostAsJsonAsync($"/api/delivery-orders/{doNo}/complete", new { handoverNote = "Giao theo BL", odoKm = 10, keyCount = 2 });
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);

        // Disburse loan -> order.Paid reaches 939M
        var disbResp = await client.PostAsJsonAsync($"/api/v1/bank-loans/{loanNo}/transition", new { status = "Disbursed" });
        Assert.Equal(HttpStatusCode.OK, disbResp.StatusCode);

        var detailResp = await client.GetAsync($"/api/orders/{orderCode}");
        var detail = await detailResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(939_000_000m, detail.GetProperty("paid").GetDecimal());
    }

    [Fact]
    public async Task RequestCancel_RefundVoucher_And_DeliveryFailReschedule_And_DealerAllocation()
    {
        using var client = _factory.CreateAuthenticatedClient();

        // 1. Order -> Deposit -> RequestCancel -> RefundVoucher Pay -> Cancelled
        var oResp = await client.PostAsJsonAsync("/api/orders", new
        {
            customerName = "Khách Hoàn Cọc Wave2",
            phone = "0907778899",
            model = "Creta 1.5 Cao Cấp",
            dealerCode = "VN001",
            listPrice = 740_000_000m,
            discount = 10_000_000m
        });
        var oCode = (await oResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
        await client.PostAsJsonAsync($"/api/orders/{oCode}/deposit", new { amount = 50_000_000m, refNo = "DEP-REF-1" });

        var reqCancel = await client.PostAsJsonAsync($"/api/v1/orders/{oCode}/request-cancel", new { reason = "Chuyển sang xe khác", forfeitFee = 5_000_000m });
        Assert.Equal(HttpStatusCode.OK, reqCancel.StatusCode);
        var rcJson = await reqCancel.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CancelRequested", rcJson.GetProperty("status").GetString());
        var voucherNo = rcJson.GetProperty("voucherNo").GetString()!;

        var payVoucher = await client.PostAsJsonAsync($"/api/v1/refunds/{voucherNo}/action", new { action = "Pay", methodCode = "BankTransfer" });
        Assert.Equal(HttpStatusCode.OK, payVoucher.StatusCode);
        var oDetail = await (await client.GetAsync($"/api/orders/{oCode}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Cancelled", oDetail.GetProperty("status").GetString());

        // 2. DeliveryOrder Fail & Reschedule
        var o2Resp = await client.PostAsJsonAsync("/api/orders", new { customerName = "Khách Giao Lại", phone = "0908887766", vin = "KMHS26VINW2000102", model = "Accent 1.5 AT", dealerCode = "VN001", listPrice = 529_000_000m, discount = 0m });
        var o2Code = (await o2Resp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
        await client.PostAsJsonAsync($"/api/orders/{o2Code}/deposit", new { amount = 50_000_000m, refNo = "DEP-W2-DO" });
        var do2Resp = await client.PostAsJsonAsync("/api/delivery-orders", new { orderCode = o2Code, recipientName = "Khách Giao Lại", recipientPhone = "0908", deliveryAddress = "Đà Nẵng" });
        Assert.Equal(HttpStatusCode.OK, do2Resp.StatusCode);
        var do2 = await do2Resp.Content.ReadFromJsonAsync<JsonElement>();
        var do2No = do2.GetProperty("deliveryOrderNo").GetString()!;
        await client.PostAsync($"/api/delivery-orders/{do2No}/approve", null);
        await client.PostAsync($"/api/v1/delivery-orders/{do2No}/dispatch", null);
        var failResp = await client.PostAsJsonAsync($"/api/v1/delivery-orders/{do2No}/fail", new { reason = "Khách bận công tác đột xuất" });
        Assert.Equal(HttpStatusCode.OK, failResp.StatusCode);
        Assert.Equal("DeliveryFailed", (await failResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var reschResp = await client.PostAsJsonAsync($"/api/v1/delivery-orders/{do2No}/reschedule", new { newExpectedDate = DateTime.Today.AddDays(3), note = "Hẹn giao T6" });
        Assert.Equal(HttpStatusCode.OK, reschResp.StatusCode);
        Assert.Equal("Rescheduled", (await reschResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        // 3. Invoice NĐ 70/2025 Adjust & SLA Sweep
        await client.PostAsJsonAsync($"/api/orders/{o2Code}/pay", new { amount = 479_000_000m, refNo = "PAY-INV-W2" });
        var inv = await (await client.PostAsJsonAsync($"/api/orders/{o2Code}/invoice", new { taxCode = "0105556667", address = "Đà Nẵng", vatRate = 10m })).Content.ReadFromJsonAsync<JsonElement>();
        var invNo = inv.GetProperty("invoiceNo").GetString()!;
        var nd70 = await client.PostAsJsonAsync($"/api/v1/invoices/{invNo}/nd70", new { actionType = "Adjust", reason = "Điều chỉnh đơn giá phụ kiện", adjustAmount = 11_000_000m, minuteNo = "BB-70-2026" });
        Assert.Equal(HttpStatusCode.OK, nd70.StatusCode);
        var nd70Json = await nd70.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Adjusted", nd70Json.GetProperty("originalStatus").GetString());

        var slaResp = await client.PostAsync("/api/v1/sla-alerts/sweep", null);
        Assert.Equal(HttpStatusCode.OK, slaResp.StatusCode);

        // 4. Dealer Order CreditOverride + AllocateVins + Dispatch + Complete
        var blockedDealer = await client.PostAsJsonAsync("/api/v1/masters/dealers", new
        {
            dealerCode = "VN-HOLD",
            dealerName = "Đại lý Test CreditHold",
            channelType = "Showroom",
            region = "Miền Bắc",
            tier = "Standard",
            creditLimit = 100_000_000m,
            currentReceivable = 0m,
            minDepositPercent = 10m,
            isCreditBlocked = false,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, blockedDealer.StatusCode);

        var dOrd = await (await client.PostAsJsonAsync("/api/dealer-orders", new
        {
            dealerCode = "VN-HOLD",
            dealerName = "Đại lý Test CreditHold",
            orderType = "Plan",
            orderMonth = "2026-06",
            salesPolicyCode = "STANDARD",
            items = new[] { new { model = "Accent 1.5 AT", specCode = "ACC-AT", colorCode = "Trắng", requestedQuantity = 1, unitPrice = 480_000_000m } }
        })).Content.ReadFromJsonAsync<JsonElement>();
        var dNo = dOrd.GetProperty("orderNo").GetString()!;

        var app1 = await (await client.PostAsJsonAsync($"/api/dealer-orders/{dNo}/approve1", new { })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("CreditHold", app1.GetProperty("status").GetString());

        var ovr = await client.PostAsJsonAsync($"/api/v1/dealer-orders/{dNo}/credit-override", new { reason = "Đã nộp bảo lãnh NH" });
        Assert.Equal(HttpStatusCode.OK, ovr.StatusCode);
        Assert.Equal("Approved1", (await ovr.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        await client.PostAsync($"/api/dealer-orders/{dNo}/approve2", null);
        var alloc = await client.PostAsJsonAsync($"/api/v1/dealer-orders/{dNo}/allocate-vins", new { vins = new[] { "KMH-TEST-ALLOC-01" } });
        Assert.Equal(HttpStatusCode.OK, alloc.StatusCode);
        Assert.Equal("VinAllocated", (await alloc.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        var dDisp = await client.PostAsync($"/api/v1/dealer-orders/{dNo}/dispatch", null);
        Assert.Equal(HttpStatusCode.OK, dDisp.StatusCode);
        var dComp = await client.PostAsync($"/api/v1/dealer-orders/{dNo}/complete", null);
        Assert.Equal(HttpStatusCode.OK, dComp.StatusCode);
        Assert.Equal("Completed", (await dComp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task BiReport_Wave2And3Views_And_ExportSheets_ArePopulated()
    {
        using var client = _factory.CreateAuthenticatedClient();

        var bi = await (await client.GetAsync("/api/v1/reports/sales-bi")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(bi.TryGetProperty("dealerAllocations", out _));
        Assert.True(bi.TryGetProperty("channelLogistics", out var channels));
        Assert.True(channels.GetArrayLength() >= 1);
        Assert.True(bi.TryGetProperty("bankLoanPipeline", out _));
        Assert.True(bi.TryGetProperty("taxAudit", out _));

        var xlsx = await (await client.GetAsync("/api/v1/export/sales-bi.xlsx")).Content.ReadAsByteArrayAsync();
        using var ms = new MemoryStream(xlsx);
        using var wb = new XLWorkbook(ms);
        Assert.True(wb.Worksheets.Contains("PhanBo_DaiLy_TinDung"));
        Assert.True(wb.Worksheets.Contains("Kenh_Omnichannel_OTD"));
    }
}
