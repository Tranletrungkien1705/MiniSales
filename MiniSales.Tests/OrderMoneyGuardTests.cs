using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;
using MiniSales.Services;
using Xunit;

namespace MiniSales.Tests;

/// <summary>Tiền và trạng thái đơn: không thu, hoàn, giải ngân hai lần; không bán một xe cho hai khách.</summary>
public sealed class OrderMoneyGuardTests : IAsyncLifetime
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private AppDbContext _db = null!;
    private SalesService _svc = null!;

    public async Task InitializeAsync()
    {
        await _conn.OpenAsync();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        await _db.Database.EnsureCreatedAsync();
        _svc = new SalesService(_db, new TenantContext());
    }

    public async Task DisposeAsync() { await _db.DisposeAsync(); await _conn.DisposeAsync(); }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    private async Task<string> OrderAsync(string? vin = null, decimal price = 500_000_000m)
        => J(await _svc.CreateAsync(new CreateOrderDto("Khách thử", "0900000000", vin, "Accent", "VN001", price, 0))).GetProperty("Code").GetString()!;

    private async Task<SalesOrder> Load(string code) => await _db.Orders.AsNoTracking().SingleAsync(o => o.Code == code);

    [Fact]
    public async Task Refund_IsPaidOnce_AndRejectedVoucherRestoresOrder()
    {
        var code = await OrderAsync();
        await _svc.PayAsync(code, "Deposit", 50_000_000m, "D1");
        var voucher = J(await _svc.RequestCancelAsync(code, "Đổi ý")).GetProperty("voucherNo").GetString()!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.CancelAsync(code));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.PayAsync(code, "Payment", 1_000_000m, "D2"));

        await _svc.ActionRefundVoucherAsync(voucher, new RefundActionDto("Reject"));
        Assert.Equal(SalesStatus.Deposited, (await Load(code)).Status);

        var again = J(await _svc.RequestCancelAsync(code, "Đổi ý lần hai")).GetProperty("voucherNo").GetString()!;
        await _svc.ActionRefundVoucherAsync(again, new RefundActionDto("Pay"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.ActionRefundVoucherAsync(again, new RefundActionDto("Pay")));
        Assert.Equal(SalesStatus.Cancelled, (await Load(code)).Status);
        Assert.Equal(1, await _db.Payments.CountAsync(p => p.Kind == "Refund"));
    }

    [Fact]
    public async Task BankLoan_DisbursesOnce_AndNeverRevivesCancelledOrder()
    {
        var code = await OrderAsync();
        await _svc.SignOrderAsync(code);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.CreateBankLoanAsync(new CreateBankLoanDto(code, "VCB", 600_000_000m)));
        var loan = (BankLoanProfile)await _svc.CreateBankLoanAsync(new CreateBankLoanDto(code, "VCB", 200_000_000m));
        await _svc.TransitionBankLoanAsync(loan.LoanNo, new BankLoanTransitionDto("Disbursed"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.TransitionBankLoanAsync(loan.LoanNo, new BankLoanTransitionDto("Disbursed")));
        Assert.Equal(200_000_000m, (await Load(code)).Paid);

        var second = (BankLoanProfile)await _svc.CreateBankLoanAsync(new CreateBankLoanDto(code, "VCB", 300_000_000m));
        await _svc.CancelAsync(code);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.TransitionBankLoanAsync(second.LoanNo, new BankLoanTransitionDto("Disbursed")));
        Assert.Equal(SalesStatus.Cancelled, (await Load(code)).Status);
    }

    [Fact]
    public async Task Vin_HeldForAnotherOrder_CannotBeSold_AndIsFreedOnCancel()
    {
        var org = TenantContext.DefaultOrgId;
        _db.MasterVinUnits.AddRange(new MasterVinUnit { OrgId = org, Vin = "VIN-B2B", UnitStatus = "Reserved", ReservedOrderCode = "ORD1" }, new MasterVinUnit { OrgId = org, Vin = "VIN-1" });
        await _db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => OrderAsync("VIN-B2B"));

        var code = await OrderAsync("VIN-1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => OrderAsync("VIN-1"));
        await _svc.CancelAsync(code);
        Assert.Equal("Available", (await _db.MasterVinUnits.AsNoTracking().SingleAsync(v => v.Vin == "VIN-1")).UnitStatus);
        await OrderAsync("VIN-1");
    }

    [Fact]
    public async Task Invoice_MatchesContractValue_AndIsAdjustedOnce()
    {
        var code = await OrderAsync();
        await _svc.PayAsync(code, "Payment", 500_000_000m, "P1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.IssueInvoiceAsync(code, new IssueInvoiceDto(null, null, 10m, null, [new IssueInvoiceItemDto("Xe", "Chiếc", 1, 1_000m, 10m)])));
        var no = J(await _svc.IssueInvoiceAsync(code, null)).GetProperty("InvoiceNo").GetString()!;
        var made = await _db.Invoices.AsNoTracking().SingleAsync(i => i.InvoiceNo == no);
        Assert.False(made.IsSignedXml);
        Assert.Null(made.CqtCode); // chưa nối cổng thuế thì không được có mã cơ quan thuế
        Assert.Null(made.LookupUrl);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.SendHiloAsync(no));
        var child = J(await _svc.HandleInvoiceNd70Async(no, new InvoiceNd70Dto("Replace", "Sai tên"))).GetProperty("newInvoiceNo").GetString()!;
        Assert.Contains("CHUA-CAP-MA", await _svc.GetInvoiceXmlAsync(child));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.HandleInvoiceNd70Async(no, new InvoiceNd70Dto("Replace", "Sai tên")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.CancelInvoiceAsync(no, "Hủy"));
    }

    [Fact]
    public void RequestGuard_RejectsMissingRequiredText()
    {
        Assert.NotNull(RequestGuard.Check(new CreateLeadDto(null!, "0900", null, "Accent", null, null, null, null)));
        Assert.Null(RequestGuard.Check(new InvoiceNd70Dto("Adjust", "Giảm giá", -5_000_000m)));
    }
}
