using Microsoft.EntityFrameworkCore;
using MiniSales.Data;
using MiniSales.Models;

namespace MiniSales.Services;

public interface IBiReportService
{
    Task<SalesBiReportDto> GetSalesBiReportAsync(string? dealer = null, DateTime? from = null, DateTime? to = null, CancellationToken ct = default);
}

public sealed record SalesBiSummaryDto(
    decimal NetRevenue,
    decimal BookedRevenue,
    decimal GrossProfit,
    decimal GrossMarginPercent,
    decimal Aov,
    int TotalOrders,
    int DeliveredCount,
    int PendingApprovalDiscounts,
    decimal TotalDepositsCollected,
    decimal TotalOutstandingAr
);

public sealed record FunnelStageDto(string Stage, string Label, int Count, decimal ConversionPercent);
public sealed record LostReasonDto(string ReasonCode, int Count);
public sealed record BiFunnelDto(List<FunnelStageDto> Stages, decimal LeadToQuoteRate, decimal QuoteToOrderRate, decimal WinRate, List<LostReasonDto> LostReasons);

public sealed record DealerMarginDto(string DealerCode, string DealerName, string ChannelType, int OrdersCount, int DeliveredCount, decimal NetRevenue, decimal CostTotal, decimal GrossProfit, decimal GrossMarginPercent, decimal CreditLimit, decimal CurrentReceivable);
public sealed record ModelMarginDto(string Model, int UnitsCount, decimal NetRevenue, decimal AvgDiscountPercent, decimal GrossProfit, decimal GrossMarginPercent);
public sealed record RepMarginDto(string StaffCode, string FullName, string DealerCode, string Title, string CommissionTier, int QuotaUnits, int SoldUnits, decimal Revenue, decimal CommissionAmount, decimal QuotaPercent);
public sealed record ArAgingBucketDto(string Bucket, int Count, decimal Amount);
public sealed record ArAgingItemDto(string OrderCode, string CustomerName, string Phone, string DealerCode, string Model, decimal NetPrice, decimal Paid, decimal Outstanding, int AgingDays, string Bucket, string Status);
public sealed record DiscountAuditItemDto(string QuoteNo, string CustomerName, string DealerCode, string? SalesConsultant, string Model, decimal ListPrice, decimal TotalDiscount, decimal DiscountPercent, string Status, string? ApprovedBy, string? RejectionReason, DateTime CreatedAt);

public sealed record DealerAllocationBiDto(string DealerCode, string DealerName, int OrdersCount, int RequestedQty, int ApprovedQty, decimal FillRatePercent, decimal CreditLimit, decimal CurrentReceivable, decimal CreditUtilPercent, int CreditHoldCount);
public sealed record ChannelLogisticsBiDto(string Channel, int OrdersCount, int DeliveredCount, int ReturnedCount, decimal Gmv, decimal PlatformFees, decimal NetChannelPnl, decimal ReturnRatePercent, decimal OtdRatePercent);
public sealed record BankLoanBiDto(string BankCode, string BankName, int LoansCount, decimal TotalLoanAmount, int GuaranteeIssuedCount, int DisbursedCount, decimal DisbursementRatePercent);
public sealed record TaxAuditBiDto(decimal Vat8Revenue, decimal Vat10Revenue, decimal TotalVatCollected, int UninvoicedDeliveredCount, int AdjustedOrReplacedCount, int CancelledCount, decimal ReconcileDiff, List<string> UninvoicedDeliveredCodes);

public sealed record SalesBiReportDto(
    SalesBiSummaryDto Summary,
    BiFunnelDto Funnel,
    List<DealerMarginDto> ByDealer,
    List<ModelMarginDto> ByModel,
    List<RepMarginDto> BySalesRep,
    List<ArAgingBucketDto> ArBuckets,
    List<ArAgingItemDto> ArItems,
    List<DiscountAuditItemDto> DiscountAuditItems,
    List<DealerAllocationBiDto> DealerAllocations,
    List<ChannelLogisticsBiDto> ChannelLogistics,
    List<BankLoanBiDto> BankLoanPipeline,
    TaxAuditBiDto TaxAudit
);

public sealed class BiReportService(AppDbContext db, ITenantContext tenant) : IBiReportService
{
    private Guid Org => tenant.OrgId;

    public async Task<SalesBiReportDto> GetSalesBiReportAsync(string? dealer = null, DateTime? from = null, DateTime? to = null, CancellationToken ct = default)
    {
        var ordersQ = db.Orders.AsNoTracking().Where(x => x.OrgId == Org);
        var leadsQ = db.Leads.AsNoTracking().Where(x => x.OrgId == Org);
        var quotesQ = db.Quotations.AsNoTracking().Where(x => x.OrgId == Org);

        var dealerFilter = string.IsNullOrWhiteSpace(dealer) ? null : dealer.Trim().ToUpperInvariant();
        var hasOrderFilter = dealerFilter is not null || from.HasValue || to.HasValue;

        if (dealerFilter is not null)
        {
            ordersQ = ordersQ.Where(x => x.DealerCode == dealerFilter);
            leadsQ = leadsQ.Where(x => x.DealerCode == dealerFilter);
            quotesQ = quotesQ.Where(x => x.DealerCode == dealerFilter);
        }
        if (from.HasValue) ordersQ = ordersQ.Where(x => x.CreatedAt >= from.Value);
        if (to.HasValue) ordersQ = ordersQ.Where(x => x.CreatedAt <= to.Value);

        var orders = await ordersQ.AsNoTracking().ToListAsync(ct);
        var orderIds = orders.Select(o => o.Id).ToList();
        var leads = await leadsQ.AsNoTracking().ToListAsync(ct);
        var quotes = await quotesQ.AsNoTracking().ToListAsync(ct);
        var masters = await db.MasterModels.AsNoTracking().Where(x => x.OrgId == Org).ToListAsync(ct);
        var dealers = await db.MasterDealers.AsNoTracking().Where(x => x.OrgId == Org).ToListAsync(ct);
        var reps = await db.MasterSalesReps.AsNoTracking().Where(x => x.OrgId == Org).ToListAsync(ct);
        var paymentsQ = db.Payments.AsNoTracking().Where(x => x.OrgId == Org && x.Kind != "Refund");
        if (hasOrderFilter) paymentsQ = paymentsQ.Where(x => orderIds.Contains(x.OrderId));
        var deposits = await paymentsQ.ToListAsync(ct);

        decimal EstimateCost(SalesOrder o)
        {
            var m = masters.FirstOrDefault(mm => o.Model.Contains(mm.ModelName, StringComparison.OrdinalIgnoreCase)
                || o.Model.Contains(mm.ModelCode, StringComparison.OrdinalIgnoreCase));
            return m is not null ? m.CostPrice : Math.Round(o.ListPrice * 0.82m, 0);
        }

        // Exclude Draft, Cancelled & Returned from recognized revenue!
        var deliveredOrders = orders.Where(o => o.Status is SalesStatus.Delivered or SalesStatus.Closed).ToList();
        var activeOrders = orders.Where(o => o.Status is not (SalesStatus.Draft or SalesStatus.Cancelled or SalesStatus.Returned)).ToList();

        var netRevenue = deliveredOrders.Sum(o => o.NetPrice);
        var bookedRevenue = activeOrders.Sum(o => o.NetPrice);
        var recognizedOrders = deliveredOrders.Count > 0 ? deliveredOrders : activeOrders;
        var recRev = recognizedOrders.Sum(o => o.NetPrice);
        var recExVat = recognizedOrders.Sum(o => o.NetPrice / (1m + (o.VatRate > 0 ? o.VatRate : 10m) / 100m));
        var recCost = recognizedOrders.Sum(EstimateCost);
        var grossProfit = Math.Round(recExVat - recCost, 0);
        var grossMarginPct = recExVat > 0 ? Math.Round(grossProfit / recExVat * 100m, 2) : 0m;
        var aov = deliveredOrders.Count > 0 ? Math.Round(netRevenue / deliveredOrders.Count, 0) : 0m;

        var arOrders = orders.Where(o => o.Status is not (SalesStatus.Draft or SalesStatus.Cancelled or SalesStatus.Returned) && o.NetPrice > o.Paid).ToList();
        var totalAr = arOrders.Sum(o => o.NetPrice - o.Paid);
        var pendingQuotes = quotes.Count(q => q.Status == QuotationStatus.PendingApproval);

        var summary = new SalesBiSummaryDto(
            netRevenue,
            bookedRevenue,
            grossProfit,
            grossMarginPct,
            aov,
            activeOrders.Count,
            deliveredOrders.Count,
            pendingQuotes,
            deposits.Sum(p => p.Amount),
            totalAr
        );

        // Funnel
        int totalLeads = Math.Max(1, leads.Count);
        int contacted = leads.Count(l => l.Status is LeadStatus.Contacted or LeadStatus.Qualified or LeadStatus.Quoted or LeadStatus.Converted);
        int qualified = leads.Count(l => l.Status is LeadStatus.Qualified or LeadStatus.Quoted or LeadStatus.Converted);
        int quoted = leads.Count(l => l.Status is LeadStatus.Quoted or LeadStatus.Converted);
        int converted = leads.Count(l => l.Status == LeadStatus.Converted);
        int lost = leads.Count(l => l.Status == LeadStatus.Lost);

        var stages = new List<FunnelStageDto>
        {
            new("New", "Tiếp nhận Lead", leads.Count, 100m),
            new("Contacted", "Đã liên hệ", contacted, Math.Round(contacted * 100m / totalLeads, 1)),
            new("Qualified", "Đủ điều kiện (Qualified)", qualified, Math.Round(qualified * 100m / totalLeads, 1)),
            new("Quoted", "Đã lập Báo giá", quoted, Math.Round(quoted * 100m / totalLeads, 1)),
            new("Converted", "Chốt Hợp đồng", converted, Math.Round(converted * 100m / totalLeads, 1)),
            new("Lost", "Mất khách (Lost)", lost, Math.Round(lost * 100m / totalLeads, 1))
        };
        var sentOrMoreQuotes = Math.Max(1, quotes.Count(q => q.Status is QuotationStatus.Sent or QuotationStatus.Accepted or QuotationStatus.Converted or QuotationStatus.Approved));
        var convertedQuotes = quotes.Count(q => q.Status == QuotationStatus.Converted);
        var lostReasons = leads.Where(l => l.Status == LeadStatus.Lost)
            .GroupBy(l => string.IsNullOrWhiteSpace(l.LostReasonCode) ? "POSTPONED" : l.LostReasonCode!)
            .Select(g => new LostReasonDto(g.Key, g.Count()))
            .OrderByDescending(x => x.Count).ToList();

        var funnel = new BiFunnelDto(
            stages,
            Math.Round(quoted * 100m / totalLeads, 1),
            Math.Round(convertedQuotes * 100m / sentOrMoreQuotes, 1),
            Math.Round(converted * 100m / totalLeads, 1),
            lostReasons
        );

        // By Dealer
        var byDealer = activeOrders.GroupBy(o => string.IsNullOrWhiteSpace(o.DealerCode) ? "VN001" : o.DealerCode)
            .Select(g =>
            {
                var dInfo = dealers.FirstOrDefault(x => x.DealerCode.Equals(g.Key, StringComparison.OrdinalIgnoreCase));
                var rev = g.Sum(x => x.NetPrice);
                var exVat = g.Sum(x => x.NetPrice / (1m + (x.VatRate > 0 ? x.VatRate : 10m) / 100m));
                var cost = g.Sum(EstimateCost);
                var gp = Math.Round(exVat - cost, 0);
                var gm = exVat > 0 ? Math.Round(gp / exVat * 100m, 2) : 0m;
                return new DealerMarginDto(
                    g.Key,
                    dInfo?.DealerName ?? g.Key,
                    dInfo?.ChannelType ?? g.First().Channel,
                    g.Count(),
                    g.Count(x => x.Status is SalesStatus.Delivered or SalesStatus.Closed),
                    rev,
                    cost,
                    gp,
                    gm,
                    dInfo?.CreditLimit ?? 0m,
                    dInfo?.CurrentReceivable ?? 0m
                );
            })
            .OrderByDescending(x => x.NetRevenue)
            .ToList();

        // By Model
        var byModel = activeOrders.GroupBy(o => o.Model)
            .Select(g =>
            {
                var rev = g.Sum(x => x.NetPrice);
                var exVat = g.Sum(x => x.NetPrice / (1m + (x.VatRate > 0 ? x.VatRate : 10m) / 100m));
                var cost = g.Sum(EstimateCost);
                var gp = Math.Round(exVat - cost, 0);
                var gm = exVat > 0 ? Math.Round(gp / exVat * 100m, 2) : 0m;
                var avgDisc = g.Average(x => x.ListPrice > 0 ? x.Discount / x.ListPrice * 100m : 0m);
                return new ModelMarginDto(g.Key, g.Count(), rev, Math.Round(avgDisc, 2), gp, gm);
            })
            .OrderByDescending(x => x.NetRevenue)
            .ToList();

        // By Sales Rep
        var byRep = reps.Select(r =>
        {
            var repOrders = activeOrders.Where(o => string.Equals(o.SalesConsultant, r.FullName, StringComparison.OrdinalIgnoreCase)).ToList();
            var rev = repOrders.Sum(o => o.NetPrice);
            var qPct = r.MonthlyRevenueQuota > 0 ? Math.Round(rev / r.MonthlyRevenueQuota * 100m, 1) : 0m;
            var rate = qPct >= 100m ? r.BaseCommissionRate + r.AcceleratorBonusRate : r.BaseCommissionRate;
            var comm = Math.Round(rev * (rate / 100m), 0);
            return new RepMarginDto(r.StaffCode, r.FullName, r.DealerCode, r.Title, r.CommissionTier, r.MonthlyUnitQuota, repOrders.Count, rev, comm, qPct);
        }).OrderByDescending(x => x.Revenue).ToList();

        // AR Aging
        var today = DateTime.Now;
        var arItems = arOrders.Select(o =>
        {
            var days = Math.Max(0, (int)(today - o.CreatedAt).TotalDays);
            var bucket = days <= 7 ? "0-7 ngày" : days <= 15 ? "8-15 ngày" : days <= 30 ? "16-30 ngày" : ">30 ngày";
            return new ArAgingItemDto(o.Code, o.CustomerName, o.Phone, o.DealerCode, o.Model, o.NetPrice, o.Paid, o.NetPrice - o.Paid, days, bucket, o.Status.ToString());
        }).OrderByDescending(x => x.Outstanding).ToList();

        var bucketOrder = new[] { "0-7 ngày", "8-15 ngày", "16-30 ngày", ">30 ngày" };
        var arBuckets = bucketOrder.Select(b =>
        {
            var list = arItems.Where(x => x.Bucket == b).ToList();
            return new ArAgingBucketDto(b, list.Count, list.Sum(x => x.Outstanding));
        }).ToList();

        // Discount Approval Audit
        var discountAudit = quotes.Where(q => q.RequiresApproval || q.DiscountPercent > 5m)
            .OrderByDescending(q => q.DiscountPercent)
            .Select(q => new DiscountAuditItemDto(
                q.QuoteNo, q.CustomerName, q.DealerCode, q.SalesConsultant, q.Model,
                q.ListPrice, q.Discount + q.PromoAmount, q.DiscountPercent, q.Status.ToString(),
                q.ApprovedBy, q.RejectionReason, q.CreatedAt
            )).ToList();

        // #5 Dealer Allocation & Credit Health
        var dealerOrdersQ = db.DealerOrders.AsNoTracking().Include(x => x.Items).Where(x => x.OrgId == Org);
        if (dealerFilter is not null) dealerOrdersQ = dealerOrdersQ.Where(x => x.DealerCode == dealerFilter);
        var dealerOrders = await dealerOrdersQ.ToListAsync(ct);
        var dealerAllocations = dealerOrders.GroupBy(x => x.DealerCode)
            .Select(g =>
            {
                var dInfo = dealers.FirstOrDefault(x => x.DealerCode.Equals(g.Key, StringComparison.OrdinalIgnoreCase));
                int req = g.Sum(x => x.Items.Sum(i => i.RequestedQuantity));
                int app = g.Sum(x => x.Items.Sum(i => i.ApprovedQuantity));
                decimal fill = req > 0 ? Math.Round(app * 100m / req, 1) : 0m;
                decimal lim = dInfo?.CreditLimit ?? 0m;
                decimal rec = dInfo?.CurrentReceivable ?? 0m;
                decimal util = lim > 0 ? Math.Round(rec * 100m / lim, 1) : 0m;
                return new DealerAllocationBiDto(
                    g.Key, dInfo?.DealerName ?? g.First().DealerName, g.Count(), req, app, fill, lim, rec, util,
                    g.Count(x => x.Status == DealerOrderStatus.CreditHold));
            }).OrderByDescending(x => x.RequestedQty).ToList();

        // #6 Omnichannel P&L & Logistics OTD SLA
        var dos = await db.DeliveryOrders.AsNoTracking().Where(x => x.OrgId == Org).ToListAsync(ct);
        var channelLogistics = orders.Where(o => o.Status != SalesStatus.Draft)
            .GroupBy(o => string.IsNullOrWhiteSpace(o.Channel) ? "Showroom" : o.Channel)
            .Select(g =>
            {
                var gmv = g.Where(x => x.Status is not (SalesStatus.Cancelled or SalesStatus.Returned)).Sum(x => x.NetPrice);
                var fees = g.Sum(x => x.PlatformFee + x.FreightCost);
                var delivIds = g.Where(x => x.Status is SalesStatus.Delivered or SalesStatus.Closed).Select(x => x.Id).ToHashSet();
                var chDos = dos.Where(d => delivIds.Contains(d.OrderId) && d.Status == DeliveryOrderStatus.Delivered).ToList();
                int onTime = chDos.Count(d => !d.DeliveryExpectedDate.HasValue || (d.DeliveredAt ?? DateTime.Now) <= d.DeliveryExpectedDate.Value.AddDays(1));
                decimal otd = chDos.Count > 0 ? Math.Round(onTime * 100m / chDos.Count, 1) : 100m;
                int ret = g.Count(x => x.Status is SalesStatus.Returned or SalesStatus.Cancelled);
                decimal retRate = g.Count() > 0 ? Math.Round(ret * 100m / g.Count(), 1) : 0m;
                return new ChannelLogisticsBiDto(g.Key, g.Count(), delivIds.Count, ret, gmv, fees, gmv - fees, retRate, otd);
            }).OrderByDescending(x => x.Gmv).ToList();

        // #7 Bank Loan Pipeline
        var bankLoansQ = db.BankLoans.AsNoTracking().Where(x => x.OrgId == Org);
        if (hasOrderFilter) bankLoansQ = bankLoansQ.Where(x => orderIds.Contains(x.OrderId));
        var bankLoans = await bankLoansQ.ToListAsync(ct);
        var bankPipeline = bankLoans.GroupBy(x => x.BankCode)
            .Select(g =>
            {
                int disb = g.Count(x => x.Status == "Disbursed");
                return new BankLoanBiDto(
                    g.Key, g.First().BankName, g.Count(), g.Sum(x => x.LoanAmount),
                    g.Count(x => x.Status is "GuaranteeIssued" or "Disbursed"), disb,
                    g.Count() > 0 ? Math.Round(disb * 100m / g.Count(), 1) : 0m);
            }).OrderByDescending(x => x.TotalLoanAmount).ToList();

        // #8 Tax & E-Invoice TT78 Audit
        var invoicesQ = db.Invoices.AsNoTracking().Where(x => x.OrgId == Org);
        if (hasOrderFilter) invoicesQ = invoicesQ.Where(x => orderIds.Contains(x.OrderId));
        var invoices = await invoicesQ.ToListAsync(ct);
        var validInvs = invoices.Where(i => i.Status == InvoiceStatus.Issued).ToList();
        var invoicedOrderIds = validInvs.Select(i => i.OrderId).ToHashSet();
        var uninvoiced = deliveredOrders.Where(o => !invoicedOrderIds.Contains(o.Id)).Select(o => o.Code).ToList();
        var invoicedOrdersSum = orders.Where(o => invoicedOrderIds.Contains(o.Id)).Sum(o => o.NetPrice);
        var taxAudit = new TaxAuditBiDto(
            validInvs.Where(i => i.VatRate == 8m).Sum(i => i.TotalAmount),
            validInvs.Where(i => i.VatRate == 10m).Sum(i => i.TotalAmount),
            validInvs.Sum(i => i.VatAmount),
            uninvoiced.Count,
            invoices.Count(i => i.Status is InvoiceStatus.Adjusted or InvoiceStatus.Replaced),
            invoices.Count(i => i.Status is InvoiceStatus.Cancelled or InvoiceStatus.CancelledWithMinute),
            Math.Abs(invoicedOrdersSum - validInvs.Sum(i => i.TotalAmount)),
            uninvoiced
        );

        return new SalesBiReportDto(summary, funnel, byDealer, byModel, byRep, arBuckets, arItems, discountAudit,
            dealerAllocations, channelLogistics, bankPipeline, taxAudit);
    }
}
