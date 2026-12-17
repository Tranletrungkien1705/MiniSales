using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using Xunit;

namespace MiniSales.Tests;

public class DomainWorkflowE2ETests : IClassFixture<ExportWebApplicationFactory>
{
    private readonly ExportWebApplicationFactory _factory;

    public DomainWorkflowE2ETests(ExportWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task EndToEnd_LeadToQuotationToOrder_DepositCancel_PipelineKpi_AndExports()
    {
        using var guest = _factory.CreateClient();
        var guestRes = await guest.GetAsync("/api/orders");
        Assert.Equal(HttpStatusCode.Unauthorized, guestRes.StatusCode);

        using var client = _factory.CreateAuthenticatedClient();

        // 0. Create an Available VIN for the test flow
        var vin = "KMH81E2E" + Guid.NewGuid().ToString("N")[..9].ToUpperInvariant();
        var vinCreate = await client.PostAsJsonAsync("/api/v1/masters/vins", new
        {
            vin,
            engineNo = "ENG-" + vin[^6..],
            modelCode = "TC20-DB",
            modelName = "Tucson 2.0 Đặc Biệt",
            colorName = "Trắng",
            warehouseName = "Kho Đông Đô",
            manufactureYear = 2026,
            unitStatus = "Available",
            pdiStatus = "Passed",
            costPrice = 820_000_000m,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.OK, vinCreate.StatusCode);

        // 1. Lead -> Contact -> Qualify -> Convert to Quotation
        var leadRes = await client.PostAsJsonAsync("/api/leads", new
        {
            customerName = "Phạm Minh Tuấn E2E",
            phone = "0909888777",
            email = "tuan.e2e@minisales.local",
            interestedModel = "Tucson 2.0 Đặc Biệt",
            dealerCode = "VN001",
            source = "Showroom",
            salesConsultant = "Nguyễn Văn A",
            note = "Khách xem xe cuối tuần"
        });
        Assert.Equal(HttpStatusCode.OK, leadRes.StatusCode);
        var leadJson = await leadRes.Content.ReadFromJsonAsync<JsonElement>();
        var leadCode = leadJson.GetProperty("code").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(leadCode));

        var contactRes = await client.PostAsJsonAsync($"/api/v1/leads/{leadCode}/contact", new { note = "Đã gọi tư vấn" });
        Assert.Equal(HttpStatusCode.OK, contactRes.StatusCode);

        var qualifyRes = await client.PostAsJsonAsync($"/api/v1/leads/{leadCode}/qualify", new { note = "Đủ tài chính" });
        Assert.Equal(HttpStatusCode.OK, qualifyRes.StatusCode);
        var qualifyJson = await qualifyRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Qualified", qualifyJson.GetProperty("status").GetString());

        // 2. Convert Lead -> Quotation -> Send -> Accept
        var convertQuoteRes = await client.PostAsJsonAsync($"/api/leads/{leadCode}/convert-quote", new
        {
            listPrice = 939_000_000m,
            discount = 20_000_000m
        });
        Assert.Equal(HttpStatusCode.OK, convertQuoteRes.StatusCode);
        var quoteJson = await convertQuoteRes.Content.ReadFromJsonAsync<JsonElement>();
        var quoteNo = quoteJson.GetProperty("quoteNo").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(quoteNo));

        var sendQuoteRes = await client.PostAsync($"/api/quotations/{quoteNo}/send", null);
        Assert.Equal(HttpStatusCode.OK, sendQuoteRes.StatusCode);

        var acceptQuoteRes = await client.PostAsync($"/api/v1/quotations/{quoteNo}/accept", null);
        Assert.Equal(HttpStatusCode.OK, acceptQuoteRes.StatusCode);

        // 3. Convert Quotation -> Sales Order (with VIN)
        var convertOrderRes = await client.PostAsJsonAsync($"/api/quotations/{quoteNo}/convert-order", new
        {
            vin,
            channel = "Showroom"
        });
        Assert.Equal(HttpStatusCode.OK, convertOrderRes.StatusCode);
        var orderConvJson = await convertOrderRes.Content.ReadFromJsonAsync<JsonElement>();
        var orderCode = orderConvJson.GetProperty("orderCode").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(orderCode));

        // 4. Deposit -> Verify Paid -> Cancel -> Verify Refund & VIN Release
        var depRes = await client.PostAsJsonAsync($"/api/orders/{orderCode}/deposit", new
        {
            amount = 50_000_000m,
            refNo = "DEP-E2E-001",
            methodCode = "VietQR",
            notes = "Đặt cọc giữ xe E2E"
        });
        Assert.Equal(HttpStatusCode.OK, depRes.StatusCode);
        var depJson = await depRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Deposited", depJson.GetProperty("status").GetString());
        Assert.Equal(50_000_000m, depJson.GetProperty("paid").GetDecimal());

        var detailRes = await client.GetAsync($"/api/orders/{orderCode}");
        Assert.Equal(HttpStatusCode.OK, detailRes.StatusCode);
        var detailJson = await detailRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(50_000_000m, detailJson.GetProperty("paid").GetDecimal());

        var cancelRes = await client.PostAsJsonAsync($"/api/orders/{orderCode}/cancel", new
        {
            reason = "Khách đổi sang dòng SUV khác",
            forfeitFee = 10_000_000m
        });
        Assert.Equal(HttpStatusCode.OK, cancelRes.StatusCode);
        var cancelJson = await cancelRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Cancelled", cancelJson.GetProperty("status").GetString());
        Assert.Equal(10_000_000m, cancelJson.GetProperty("forfeitFee").GetDecimal());
        Assert.Equal(40_000_000m, cancelJson.GetProperty("refundAmount").GetDecimal());

        // Verify VIN was released back to Available
        var vinListRes = await client.GetAsync($"/api/v1/masters/vins?q={vin}");
        Assert.Equal(HttpStatusCode.OK, vinListRes.StatusCode);
        var vinListJson = await vinListRes.Content.ReadFromJsonAsync<JsonElement>();
        var vinItem = Assert.Single(vinListJson.GetProperty("items").EnumerateArray());
        Assert.Equal("Available", vinItem.GetProperty("unitStatus").GetString());

        // 5. Pipeline KPI & BI Report
        var statsRes = await client.GetAsync("/api/stats");
        Assert.Equal(HttpStatusCode.OK, statsRes.StatusCode);
        var statsJson = await statsRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(statsJson.GetProperty("total").GetInt32() >= 1);
        Assert.True(statsJson.GetProperty("leads").GetInt32() >= 1);
        Assert.True(statsJson.GetProperty("quotations").GetInt32() >= 1);
        Assert.True(statsJson.GetProperty("vinsAvailable").GetInt32() >= 1);

        var biRes = await client.GetAsync("/api/v1/reports/sales-bi");
        Assert.Equal(HttpStatusCode.OK, biRes.StatusCode);

        // 6. Export Excel (.xlsx) & PDF (.pdf)
        var xlsxRes = await client.GetAsync("/api/v1/export/sales.xlsx");
        Assert.Equal(HttpStatusCode.OK, xlsxRes.StatusCode);
        var xlsxBytes = await xlsxRes.Content.ReadAsByteArrayAsync();
        Assert.True(xlsxBytes.Length > 100);
        Assert.Equal((byte)'P', xlsxBytes[0]);
        Assert.Equal((byte)'K', xlsxBytes[1]);
        using (var ms = new MemoryStream(xlsxBytes))
        using (var wb = new XLWorkbook(ms))
        {
            Assert.True(wb.Worksheets.Contains("HopDongBan"));
        }

        var pdfRes = await client.GetAsync("/api/v1/export/sales.pdf");
        Assert.Equal(HttpStatusCode.OK, pdfRes.StatusCode);
        var pdfBytes = await pdfRes.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 100);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5));
    }
}
