using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniSales.Models;
using Serilog;

namespace MiniSales.Data;

public static class Seeder
{
    private static async Task ExecuteDdlAsync(AppDbContext db, IEnumerable<string> statements, string engineName)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            foreach (var sql in statements)
            {
                try
                {
                    await using var cmd = conn.CreateCommand();
                    cmd.CommandText = sql;
                    await cmd.ExecuteNonQueryAsync();
                }
                catch (Exception ex)
                {
                    Log.Debug("{Engine} migration ({Sql}): {Msg}", engineName, sql, ex.Message);
                }
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    private static async Task AddMissingSqliteColumnsAsync(AppDbContext db, Dictionary<string, (string Col, string Def)[]> delta)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            foreach (var (table, cols) in delta)
            {
                var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                await using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = $"PRAGMA table_info(\"{table}\");";
                    await using var reader = await cmd.ExecuteReaderAsync();
                    while (await reader.ReadAsync()) existing.Add(reader.GetString(1));
                }
                foreach (var (col, colDef) in cols)
                {
                    if (!existing.Contains(col))
                    {
                        await using var alter = conn.CreateCommand();
                        alter.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{col}\" {colDef};";
                        await alter.ExecuteNonQueryAsync();
                    }
                }
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();

        await VinaCore.Data.VinaEfSchemaHealer.EnsureSchemaAsync(db);
        if (db.Database.IsSqlite())
        {
            var sqls = new[]
            {
                "CREATE TABLE IF NOT EXISTS OrderItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId INTEGER NOT NULL, SkuType TEXT NOT NULL DEFAULT 'Vehicle', Model TEXT NOT NULL, SpecCode TEXT, ColorCode TEXT, Vin TEXT, Quantity INTEGER NOT NULL DEFAULT 1, UnitPrice REAL NOT NULL DEFAULT 0, DiscountAmount REAL NOT NULL DEFAULT 0, VatRate REAL NOT NULL DEFAULT 10, LineTotal REAL NOT NULL DEFAULT 0, Note TEXT, FOREIGN KEY(OrderId) REFERENCES Orders(Id) ON DELETE CASCADE)",
                "CREATE TABLE IF NOT EXISTS DeliveryOrders (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, DeliveryOrderNo TEXT NOT NULL, OrderId INTEGER NOT NULL, OrderCode TEXT NOT NULL, DealerCode TEXT NOT NULL, CustomerName TEXT NOT NULL, Phone TEXT NOT NULL, Vin TEXT, Model TEXT NOT NULL, RecipientName TEXT NOT NULL, RecipientPhone TEXT NOT NULL, DeliveryAddress TEXT NOT NULL, TransporterName TEXT, PlateNo TEXT, PdiPassed INTEGER NOT NULL DEFAULT 1, OdoKm INTEGER NOT NULL DEFAULT 0, KeyCount INTEGER NOT NULL DEFAULT 2, DeliveryExpectedDate TEXT, DeliveredAt TEXT, Status INTEGER NOT NULL, Remark TEXT, HandoverNote TEXT, CreatedAt TEXT NOT NULL, ApprovedAt TEXT, DispatchedAt TEXT, CancelledAt TEXT)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_DeliveryOrders_OrgId_DeliveryOrderNo ON DeliveryOrders(OrgId, DeliveryOrderNo)",
                "CREATE TABLE IF NOT EXISTS DealerOrders (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, OrderNo TEXT NOT NULL, DealerCode TEXT NOT NULL, DealerName TEXT NOT NULL, OrderType INTEGER NOT NULL, OrderMonth TEXT NOT NULL, SalesPolicyCode TEXT, Status INTEGER NOT NULL, TotalQuantity INTEGER NOT NULL, TotalAmount REAL NOT NULL, Remark TEXT, RejectReason TEXT, CreatedAt TEXT NOT NULL, Approved1At TEXT, Approved2At TEXT, CancelledAt TEXT)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_DealerOrders_OrgId_OrderNo ON DealerOrders(OrgId, OrderNo)",
                "CREATE TABLE IF NOT EXISTS DealerOrderItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId INTEGER NOT NULL, Model TEXT NOT NULL, SpecCode TEXT, ColorCode TEXT, RequestedQuantity INTEGER NOT NULL, ApprovedQuantity INTEGER NOT NULL, UnitPrice REAL NOT NULL, TotalAmount REAL NOT NULL, Remark TEXT, FOREIGN KEY(OrderId) REFERENCES DealerOrders(Id) ON DELETE CASCADE)",
                "CREATE TABLE IF NOT EXISTS Leads (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL, CustomerName TEXT NOT NULL, Phone TEXT NOT NULL, Email TEXT, InterestedModel TEXT NOT NULL, DealerCode TEXT NOT NULL, Source TEXT NOT NULL, SalesConsultant TEXT, Status INTEGER NOT NULL, LostReasonCode TEXT, Note TEXT, FirstContactedAt TEXT, QualifiedAt TEXT, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_Leads_OrgId_Code ON Leads(OrgId, Code)",
                "CREATE TABLE IF NOT EXISTS Quotations (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, QuoteNo TEXT NOT NULL, LeadCode TEXT, CustomerName TEXT NOT NULL, Phone TEXT NOT NULL, Model TEXT NOT NULL, SpecCode TEXT, ColorCode TEXT, DealerCode TEXT NOT NULL, SalesConsultant TEXT, ListPrice REAL NOT NULL, Discount REAL NOT NULL, PromoAmount REAL NOT NULL, TotalPrice REAL NOT NULL, DiscountPercent REAL NOT NULL DEFAULT 0, RequiresApproval INTEGER NOT NULL DEFAULT 0, ApprovedBy TEXT, ApprovedAt TEXT, RejectionReason TEXT, Status INTEGER NOT NULL, ValidUntil TEXT NOT NULL, Note TEXT, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_Quotations_OrgId_QuoteNo ON Quotations(OrgId, QuoteNo)",
                "CREATE TABLE IF NOT EXISTS QuotationItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, QuotationId INTEGER NOT NULL, Model TEXT NOT NULL, SpecCode TEXT, ColorCode TEXT, Quantity INTEGER NOT NULL DEFAULT 1, UnitPrice REAL NOT NULL, DiscountAmount REAL NOT NULL DEFAULT 0, PromoAmount REAL NOT NULL DEFAULT 0, LineTotal REAL NOT NULL, Note TEXT, FOREIGN KEY(QuotationId) REFERENCES Quotations(Id) ON DELETE CASCADE)",
                "CREATE TABLE IF NOT EXISTS Contracts (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, ContractNo TEXT NOT NULL, QuoteNo TEXT, OrderCode TEXT, CustomerName TEXT NOT NULL, Phone TEXT NOT NULL, TaxCode TEXT, DealerCode TEXT NOT NULL, SalesConsultant TEXT, Model TEXT NOT NULL, SpecCode TEXT, ColorCode TEXT, ListPrice REAL NOT NULL, Discount REAL NOT NULL, TotalValue REAL NOT NULL, DepositRequired REAL NOT NULL, Status INTEGER NOT NULL, Note TEXT, ApprovedBy TEXT, CreatedAt TEXT NOT NULL, SignedAt TEXT)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_Contracts_OrgId_ContractNo ON Contracts(OrgId, ContractNo)",
                "CREATE TABLE IF NOT EXISTS Invoices (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, InvoiceNo TEXT NOT NULL, OrderId INTEGER NOT NULL, OrderCode TEXT NOT NULL, CustomerName TEXT NOT NULL, TaxCode TEXT, Address TEXT, Model TEXT NOT NULL, Vin TEXT, VatRate REAL NOT NULL DEFAULT 10, Subtotal REAL NOT NULL, VatAmount REAL NOT NULL, TotalAmount REAL NOT NULL, TemplateCode TEXT NOT NULL DEFAULT '1', SeriesCode TEXT NOT NULL DEFAULT 'C26TAA', AmountInWords TEXT, XmlContent TEXT, IsSignedXml INTEGER NOT NULL DEFAULT 0, CqtCode TEXT, LookupUrl TEXT, CancelReason TEXT, ActionType TEXT NOT NULL DEFAULT 'Original', RefInvoiceNo TEXT, AdjustmentNote TEXT, MinuteNo TEXT, AdjustAmount REAL NOT NULL DEFAULT 0, Status INTEGER NOT NULL, IssuedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_Invoices_OrgId_InvoiceNo ON Invoices(OrgId, InvoiceNo)",
                "CREATE TABLE IF NOT EXISTS InvoiceItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, InvoiceId INTEGER NOT NULL, LineNo INTEGER NOT NULL DEFAULT 1, ItemName TEXT NOT NULL, Unit TEXT NOT NULL DEFAULT 'Chiếc', Quantity REAL NOT NULL DEFAULT 1, UnitPrice REAL NOT NULL DEFAULT 0, VatRate REAL NOT NULL DEFAULT 10, Subtotal REAL NOT NULL DEFAULT 0, VatAmount REAL NOT NULL DEFAULT 0, LineTotal REAL NOT NULL DEFAULT 0, FOREIGN KEY(InvoiceId) REFERENCES Invoices(Id) ON DELETE CASCADE)",
                "CREATE TABLE IF NOT EXISTS BankLoans (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, LoanNo TEXT NOT NULL, OrderId INTEGER NOT NULL, OrderCode TEXT NOT NULL, CustomerName TEXT NOT NULL, Phone TEXT NOT NULL, BankCode TEXT NOT NULL, BankName TEXT NOT NULL, LoanAmount REAL NOT NULL, LtvPercent REAL NOT NULL, TenorMonths INTEGER NOT NULL, InterestRate REAL NOT NULL, Status TEXT NOT NULL, GuaranteeNo TEXT, RejectReason TEXT, Note TEXT, SubmittedAt TEXT NOT NULL, ApprovedAt TEXT, DisbursedAt TEXT)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_BankLoans_OrgId_LoanNo ON BankLoans(OrgId, LoanNo)",
                "CREATE TABLE IF NOT EXISTS RefundVouchers (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, VoucherNo TEXT NOT NULL, OrderId INTEGER NOT NULL, OrderCode TEXT NOT NULL, CustomerName TEXT NOT NULL, PaidTotal REAL NOT NULL, ForfeitFee REAL NOT NULL, RefundAmount REAL NOT NULL, Reason TEXT NOT NULL, Status TEXT NOT NULL, MethodCode TEXT NOT NULL, BankAccountNo TEXT, ApprovedBy TEXT, CreatedAt TEXT NOT NULL, ApprovedAt TEXT, PaidAt TEXT)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_RefundVouchers_OrgId_VoucherNo ON RefundVouchers(OrgId, VoucherNo)",
                "CREATE TABLE IF NOT EXISTS SlaAlerts (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, AlertCode TEXT NOT NULL, RuleId TEXT NOT NULL, Severity TEXT NOT NULL, EntityType TEXT NOT NULL, EntityCode TEXT NOT NULL, Title TEXT NOT NULL, Message TEXT NOT NULL, AssignedTo TEXT, Status TEXT NOT NULL, CreatedAt TEXT NOT NULL, ResolvedAt TEXT)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_SlaAlerts_OrgId_AlertCode ON SlaAlerts(OrgId, AlertCode)",
                "CREATE TABLE IF NOT EXISTS AuditLogs (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, EntityType TEXT NOT NULL, EntityCode TEXT NOT NULL, Action TEXT NOT NULL, FromStatus TEXT, ToStatus TEXT, Actor TEXT NOT NULL, Detail TEXT, CreatedAt TEXT NOT NULL)",
                "CREATE TABLE IF NOT EXISTS MasterCustomers (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL, CustomerType TEXT NOT NULL, FullName TEXT NOT NULL, Phone TEXT NOT NULL, Email TEXT, IdentityNo TEXT, TaxCode TEXT, CompanyName TEXT, Province TEXT NOT NULL, Address TEXT, Tier TEXT NOT NULL, CreditLimit REAL NOT NULL, CurrentDebt REAL NOT NULL, MarketingConsent INTEGER NOT NULL, IsActive INTEGER NOT NULL, CreatedAt TEXT NOT NULL)",
                "CREATE TABLE IF NOT EXISTS MasterModels (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, ModelCode TEXT NOT NULL, ModelName TEXT NOT NULL, SpecCode TEXT NOT NULL, VariantName TEXT NOT NULL, Segment TEXT NOT NULL, FuelType TEXT NOT NULL, Transmission TEXT NOT NULL, ModelYear INTEGER NOT NULL, BaseListPrice REAL NOT NULL, FloorPrice REAL NOT NULL, CostPrice REAL NOT NULL, DefaultVatRate REAL NOT NULL, RegistrationFeeRate REAL NOT NULL, WarrantyMonths INTEGER NOT NULL, IsActive INTEGER NOT NULL, CreatedAt TEXT NOT NULL)",
                "CREATE TABLE IF NOT EXISTS MasterDealers (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, DealerCode TEXT NOT NULL, DealerName TEXT NOT NULL, ChannelType TEXT NOT NULL, Region TEXT NOT NULL, Tier TEXT NOT NULL, TaxCode TEXT, Hotline TEXT, ManagerName TEXT, Address TEXT, CreditLimit REAL NOT NULL, CurrentReceivable REAL NOT NULL, MinDepositPercent REAL NOT NULL, IsCreditBlocked INTEGER NOT NULL, IsActive INTEGER NOT NULL, CreatedAt TEXT NOT NULL)",
                "CREATE TABLE IF NOT EXISTS MasterSalesReps (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, StaffCode TEXT NOT NULL, FullName TEXT NOT NULL, Email TEXT NOT NULL, Phone TEXT NOT NULL, DealerCode TEXT NOT NULL, Title TEXT NOT NULL, CommissionTier TEXT NOT NULL, BaseCommissionRate REAL NOT NULL, AcceleratorBonusRate REAL NOT NULL, MonthlyUnitQuota INTEGER NOT NULL, MonthlyRevenueQuota REAL NOT NULL, MaxDiscountPercent REAL NOT NULL, IsActive INTEGER NOT NULL, CreatedAt TEXT NOT NULL)",
                "CREATE TABLE IF NOT EXISTS MasterPriceRules (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, RuleCode TEXT NOT NULL, RuleName TEXT NOT NULL, PolicyCode TEXT NOT NULL, ModelCode TEXT NOT NULL, ChannelType TEXT NOT NULL, RetailListPrice REAL NOT NULL, WholesalePrice REAL NOT NULL, MaxRepDiscountPercent REAL NOT NULL, MaxManagerDiscountPercent REAL NOT NULL, MinDepositPercent REAL NOT NULL, EffectiveFrom TEXT NOT NULL, EffectiveTo TEXT NOT NULL, IsActive INTEGER NOT NULL, CreatedAt TEXT NOT NULL)",
                "CREATE TABLE IF NOT EXISTS MasterVinUnits (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Vin TEXT NOT NULL, EngineNo TEXT, ModelCode TEXT NOT NULL, ModelName TEXT NOT NULL, ColorName TEXT NOT NULL, WarehouseName TEXT NOT NULL, ManufactureYear INTEGER NOT NULL, UnitStatus TEXT NOT NULL, PdiStatus TEXT NOT NULL, ReservedOrderCode TEXT, CostPrice REAL NOT NULL, IsActive INTEGER NOT NULL, CreatedAt TEXT NOT NULL)",
                "CREATE TABLE IF NOT EXISTS MasterVehicleColors (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, ColorCode TEXT NOT NULL, ColorName TEXT NOT NULL, ColorCategory TEXT NOT NULL, HexCode TEXT NOT NULL, InteriorColorName TEXT NOT NULL, SurchargeAmount REAL NOT NULL DEFAULT 0, EstimatedLeadDays INTEGER NOT NULL DEFAULT 7, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_MasterVehicleColors_OrgId_ColorCode ON MasterVehicleColors(OrgId, ColorCode)",
                "CREATE TABLE IF NOT EXISTS MasterPromotions (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, PromoCode TEXT NOT NULL, PromoName TEXT NOT NULL, PromoType TEXT NOT NULL, DiscountType TEXT NOT NULL, DiscountValue REAL NOT NULL, MaxCapAmount REAL NOT NULL, ApplicableChannels TEXT NOT NULL, IsStackable INTEGER NOT NULL DEFAULT 0, TotalBudget REAL NOT NULL, UsedBudget REAL NOT NULL DEFAULT 0, MaxRedemptions INTEGER NOT NULL DEFAULT 100, UsedRedemptions INTEGER NOT NULL DEFAULT 0, ValidFrom TEXT NOT NULL, ValidTo TEXT NOT NULL, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_MasterPromotions_OrgId_PromoCode ON MasterPromotions(OrgId, PromoCode)",
                "CREATE TABLE IF NOT EXISTS MasterWarehouses (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, WarehouseCode TEXT NOT NULL, WarehouseName TEXT NOT NULL, WarehouseType TEXT NOT NULL, DealerCode TEXT NOT NULL, Province TEXT NOT NULL, Address TEXT, CapacityUnits INTEGER NOT NULL DEFAULT 80, ManagerName TEXT, ManagerPhone TEXT, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_MasterWarehouses_OrgId_WarehouseCode ON MasterWarehouses(OrgId, WarehouseCode)",
                "CREATE TABLE IF NOT EXISTS MasterTransporters (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, TransporterCode TEXT NOT NULL, TransporterName TEXT NOT NULL, ServiceType TEXT NOT NULL, TaxCode TEXT, ContactPerson TEXT, Phone TEXT, DefaultPlateNos TEXT, BaseFeePerKm REAL NOT NULL DEFAULT 28000, SlaHoursIntraCity INTEGER NOT NULL DEFAULT 12, SlaHoursInterProvince INTEGER NOT NULL DEFAULT 48, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_MasterTransporters_OrgId_TransporterCode ON MasterTransporters(OrgId, TransporterCode)",
                "CREATE TABLE IF NOT EXISTS MasterBankPartners (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, BankCode TEXT NOT NULL, BankName TEXT NOT NULL, MaxLtvPercent REAL NOT NULL DEFAULT 80, MaxTenorMonths INTEGER NOT NULL DEFAULT 84, PreferentialRate REAL NOT NULL DEFAULT 7.9, SlaApprovalDays INTEGER NOT NULL DEFAULT 2, ContactRmName TEXT, ContactRmPhone TEXT, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_MasterBankPartners_OrgId_BankCode ON MasterBankPartners(OrgId, BankCode)",
                "CREATE TABLE IF NOT EXISTS MasterPaymentMethods (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, MethodCode TEXT NOT NULL, MethodName TEXT NOT NULL, MethodType TEXT NOT NULL, BankAccountNo TEXT, BankName TEXT, GatewayFeePercent REAL NOT NULL DEFAULT 0, AutoVerifyEnabled INTEGER NOT NULL DEFAULT 0, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_MasterPaymentMethods_OrgId_MethodCode ON MasterPaymentMethods(OrgId, MethodCode)",
                "CREATE TABLE IF NOT EXISTS MasterInvoiceSeries (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, TemplateCode TEXT NOT NULL, SeriesCode TEXT NOT NULL, StartNumber INTEGER NOT NULL DEFAULT 1, CurrentNumber INTEGER NOT NULL DEFAULT 100, EndNumber INTEGER NOT NULL DEFAULT 999999, DefaultTaxRate REAL NOT NULL DEFAULT 10, TvanProvider TEXT NOT NULL DEFAULT 'Hilo', IsDefault INTEGER NOT NULL DEFAULT 1, IsActive INTEGER NOT NULL DEFAULT 1, CreatedAt TEXT NOT NULL)",
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_MasterInvoiceSeries_OrgId_SeriesCode ON MasterInvoiceSeries(OrgId, SeriesCode)"
            };
            await ExecuteDdlAsync(db, sqls, "SQLite");
            await AddMissingSqliteColumnsAsync(db, new Dictionary<string, (string Col, string Def)[]>
            {
                ["Orders"] = [
                    ("HasBankGuarantee", "INTEGER NOT NULL DEFAULT 0"),
                    ("AppliedPromoCode", "TEXT NULL"),
                    ("PromoDiscount", "REAL NOT NULL DEFAULT 0"),
                    ("PlatformFee", "REAL NOT NULL DEFAULT 0"),
                    ("FreightCost", "REAL NOT NULL DEFAULT 0")
                ],
                ["Invoices"] = [
                    ("ActionType", "TEXT NOT NULL DEFAULT 'Original'"),
                    ("RefInvoiceNo", "TEXT NULL"),
                    ("AdjustmentNote", "TEXT NULL"),
                    ("MinuteNo", "TEXT NULL"),
                    ("AdjustAmount", "REAL NOT NULL DEFAULT 0")
                ]
            });
        }
        else if (db.Database.IsNpgsql())
        {
            var pgSqls = new[]
            {
                // Existing tables + safe ADD COLUMN IF NOT EXISTS for production Neon DB upgrades via ADO.NET DbCommand
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"Channel\" text NOT NULL DEFAULT 'Showroom'",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"SalesConsultant\" text NULL",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"ContractNo\" text NULL",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"QuotationNo\" text NULL",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"VatRate\" numeric NOT NULL DEFAULT 10",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"ForfeitFee\" numeric NOT NULL DEFAULT 0",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"RefundAmount\" numeric NOT NULL DEFAULT 0",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"CancelReason\" text NULL",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"HasBankGuarantee\" boolean NOT NULL DEFAULT false",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"AppliedPromoCode\" text NULL",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"PromoDiscount\" numeric NOT NULL DEFAULT 0",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"PlatformFee\" numeric NOT NULL DEFAULT 0",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"FreightCost\" numeric NOT NULL DEFAULT 0",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"SignedAt\" timestamp NULL",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"ClosedAt\" timestamp NULL",
                "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"CancelledAt\" timestamp NULL",

                "CREATE TABLE IF NOT EXISTS public.\"OrderItems\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrderId\" bigint NOT NULL, \"SkuType\" text NOT NULL DEFAULT 'Vehicle', \"Model\" text NOT NULL DEFAULT '', \"SpecCode\" text NULL, \"ColorCode\" text NULL, \"Vin\" text NULL, \"Quantity\" integer NOT NULL DEFAULT 1, \"UnitPrice\" numeric NOT NULL DEFAULT 0, \"DiscountAmount\" numeric NOT NULL DEFAULT 0, \"VatRate\" numeric NOT NULL DEFAULT 10, \"LineTotal\" numeric NOT NULL DEFAULT 0, \"Note\" text NULL)",

                "ALTER TABLE public.\"Payments\" ADD COLUMN IF NOT EXISTS \"MethodCode\" text NOT NULL DEFAULT 'BankTransfer'",
                "ALTER TABLE public.\"Payments\" ADD COLUMN IF NOT EXISTS \"VerificationStatus\" text NOT NULL DEFAULT 'Verified'",
                "ALTER TABLE public.\"Payments\" ADD COLUMN IF NOT EXISTS \"Notes\" text NULL",

                "ALTER TABLE public.\"DeliveryOrders\" ADD COLUMN IF NOT EXISTS \"PdiPassed\" boolean NOT NULL DEFAULT true",
                "ALTER TABLE public.\"DeliveryOrders\" ADD COLUMN IF NOT EXISTS \"OdoKm\" integer NOT NULL DEFAULT 0",
                "ALTER TABLE public.\"DeliveryOrders\" ADD COLUMN IF NOT EXISTS \"KeyCount\" integer NOT NULL DEFAULT 2",
                "ALTER TABLE public.\"DeliveryOrders\" ADD COLUMN IF NOT EXISTS \"DispatchedAt\" timestamp NULL",

                "CREATE TABLE IF NOT EXISTS public.\"Leads\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Email\" text NULL, \"InterestedModel\" text NOT NULL DEFAULT '', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"Source\" text NOT NULL DEFAULT 'Showroom', \"SalesConsultant\" text NULL, \"Status\" integer NOT NULL DEFAULT 0, \"LostReasonCode\" text NULL, \"Note\" text NULL, \"FirstContactedAt\" timestamp NULL, \"QualifiedAt\" timestamp NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "ALTER TABLE public.\"Leads\" ADD COLUMN IF NOT EXISTS \"LostReasonCode\" text NULL",
                "ALTER TABLE public.\"Leads\" ADD COLUMN IF NOT EXISTS \"FirstContactedAt\" timestamp NULL",
                "ALTER TABLE public.\"Leads\" ADD COLUMN IF NOT EXISTS \"QualifiedAt\" timestamp NULL",

                "CREATE TABLE IF NOT EXISTS public.\"Quotations\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"QuoteNo\" text NOT NULL DEFAULT '', \"LeadCode\" text NULL, \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Model\" text NOT NULL DEFAULT '', \"SpecCode\" text NULL, \"ColorCode\" text NULL, \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"SalesConsultant\" text NULL, \"ListPrice\" numeric NOT NULL DEFAULT 0, \"Discount\" numeric NOT NULL DEFAULT 0, \"PromoAmount\" numeric NOT NULL DEFAULT 0, \"TotalPrice\" numeric NOT NULL DEFAULT 0, \"DiscountPercent\" numeric NOT NULL DEFAULT 0, \"RequiresApproval\" boolean NOT NULL DEFAULT false, \"ApprovedBy\" text NULL, \"ApprovedAt\" timestamp NULL, \"RejectionReason\" text NULL, \"Status\" integer NOT NULL DEFAULT 0, \"ValidUntil\" timestamp NOT NULL DEFAULT now(), \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "ALTER TABLE public.\"Quotations\" ADD COLUMN IF NOT EXISTS \"SalesConsultant\" text NULL",
                "ALTER TABLE public.\"Quotations\" ADD COLUMN IF NOT EXISTS \"DiscountPercent\" numeric NOT NULL DEFAULT 0",
                "ALTER TABLE public.\"Quotations\" ADD COLUMN IF NOT EXISTS \"RequiresApproval\" boolean NOT NULL DEFAULT false",
                "ALTER TABLE public.\"Quotations\" ADD COLUMN IF NOT EXISTS \"ApprovedBy\" text NULL",
                "ALTER TABLE public.\"Quotations\" ADD COLUMN IF NOT EXISTS \"ApprovedAt\" timestamp NULL",
                "ALTER TABLE public.\"Quotations\" ADD COLUMN IF NOT EXISTS \"RejectionReason\" text NULL",

                "CREATE TABLE IF NOT EXISTS public.\"QuotationItems\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"QuotationId\" bigint NOT NULL, \"Model\" text NOT NULL DEFAULT '', \"SpecCode\" text NULL, \"ColorCode\" text NULL, \"Quantity\" integer NOT NULL DEFAULT 1, \"UnitPrice\" numeric NOT NULL DEFAULT 0, \"DiscountAmount\" numeric NOT NULL DEFAULT 0, \"PromoAmount\" numeric NOT NULL DEFAULT 0, \"LineTotal\" numeric NOT NULL DEFAULT 0, \"Note\" text NULL)",
                "CREATE TABLE IF NOT EXISTS public.\"Contracts\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"ContractNo\" text NOT NULL DEFAULT '', \"QuoteNo\" text NULL, \"OrderCode\" text NULL, \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"TaxCode\" text NULL, \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"SalesConsultant\" text NULL, \"Model\" text NOT NULL DEFAULT '', \"SpecCode\" text NULL, \"ColorCode\" text NULL, \"ListPrice\" numeric NOT NULL DEFAULT 0, \"Discount\" numeric NOT NULL DEFAULT 0, \"TotalValue\" numeric NOT NULL DEFAULT 0, \"DepositRequired\" numeric NOT NULL DEFAULT 0, \"Status\" integer NOT NULL DEFAULT 0, \"Note\" text NULL, \"ApprovedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"SignedAt\" timestamp NULL)",

                "CREATE TABLE IF NOT EXISTS public.\"Invoices\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"InvoiceNo\" text NOT NULL DEFAULT '', \"OrderId\" bigint NOT NULL, \"OrderCode\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"TaxCode\" text NULL, \"Address\" text NULL, \"Model\" text NOT NULL DEFAULT '', \"Vin\" text NULL, \"VatRate\" numeric NOT NULL DEFAULT 10, \"Subtotal\" numeric NOT NULL DEFAULT 0, \"VatAmount\" numeric NOT NULL DEFAULT 0, \"TotalAmount\" numeric NOT NULL DEFAULT 0, \"TemplateCode\" text NOT NULL DEFAULT '1', \"SeriesCode\" text NOT NULL DEFAULT 'C26TAA', \"AmountInWords\" text NULL, \"XmlContent\" text NULL, \"IsSignedXml\" boolean NOT NULL DEFAULT false, \"CqtCode\" text NULL, \"LookupUrl\" text NULL, \"CancelReason\" text NULL, \"ActionType\" text NOT NULL DEFAULT 'Original', \"RefInvoiceNo\" text NULL, \"AdjustmentNote\" text NULL, \"MinuteNo\" text NULL, \"AdjustAmount\" numeric NOT NULL DEFAULT 0, \"Status\" integer NOT NULL DEFAULT 0, \"IssuedAt\" timestamp NOT NULL DEFAULT now())",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"VatRate\" numeric NOT NULL DEFAULT 10",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"TemplateCode\" text NOT NULL DEFAULT '1'",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"SeriesCode\" text NOT NULL DEFAULT 'C26TAA'",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"AmountInWords\" text NULL",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"XmlContent\" text NULL",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"IsSignedXml\" boolean NOT NULL DEFAULT false",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"CqtCode\" text NULL",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"LookupUrl\" text NULL",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"CancelReason\" text NULL",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"ActionType\" text NOT NULL DEFAULT 'Original'",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"RefInvoiceNo\" text NULL",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"AdjustmentNote\" text NULL",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"MinuteNo\" text NULL",
                "ALTER TABLE public.\"Invoices\" ADD COLUMN IF NOT EXISTS \"AdjustAmount\" numeric NOT NULL DEFAULT 0",

                "CREATE TABLE IF NOT EXISTS public.\"InvoiceItems\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"InvoiceId\" bigint NOT NULL, \"LineNo\" integer NOT NULL DEFAULT 1, \"ItemName\" text NOT NULL DEFAULT '', \"Unit\" text NOT NULL DEFAULT 'Chiếc', \"Quantity\" numeric NOT NULL DEFAULT 1, \"UnitPrice\" numeric NOT NULL DEFAULT 0, \"VatRate\" numeric NOT NULL DEFAULT 10, \"Subtotal\" numeric NOT NULL DEFAULT 0, \"VatAmount\" numeric NOT NULL DEFAULT 0, \"LineTotal\" numeric NOT NULL DEFAULT 0)",
                "CREATE TABLE IF NOT EXISTS public.\"BankLoans\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"LoanNo\" text NOT NULL DEFAULT '', \"OrderId\" bigint NOT NULL, \"OrderCode\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"BankCode\" text NOT NULL DEFAULT 'TCB', \"BankName\" text NOT NULL DEFAULT '', \"LoanAmount\" numeric NOT NULL DEFAULT 0, \"LtvPercent\" numeric NOT NULL DEFAULT 75, \"TenorMonths\" integer NOT NULL DEFAULT 60, \"InterestRate\" numeric NOT NULL DEFAULT 7.9, \"Status\" text NOT NULL DEFAULT 'Submitted', \"GuaranteeNo\" text NULL, \"RejectReason\" text NULL, \"Note\" text NULL, \"SubmittedAt\" timestamp NOT NULL DEFAULT now(), \"ApprovedAt\" timestamp NULL, \"DisbursedAt\" timestamp NULL)",
                "CREATE TABLE IF NOT EXISTS public.\"RefundVouchers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"VoucherNo\" text NOT NULL DEFAULT '', \"OrderId\" bigint NOT NULL, \"OrderCode\" text NOT NULL DEFAULT '', \"CustomerName\" text NOT NULL DEFAULT '', \"PaidTotal\" numeric NOT NULL DEFAULT 0, \"ForfeitFee\" numeric NOT NULL DEFAULT 0, \"RefundAmount\" numeric NOT NULL DEFAULT 0, \"Reason\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Pending', \"MethodCode\" text NOT NULL DEFAULT 'BankTransfer', \"BankAccountNo\" text NULL, \"ApprovedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ApprovedAt\" timestamp NULL, \"PaidAt\" timestamp NULL)",
                "CREATE TABLE IF NOT EXISTS public.\"SlaAlerts\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"AlertCode\" text NOT NULL DEFAULT '', \"RuleId\" text NOT NULL DEFAULT 'AUTO-01', \"Severity\" text NOT NULL DEFAULT 'High', \"EntityType\" text NOT NULL DEFAULT '', \"EntityCode\" text NOT NULL DEFAULT '', \"Title\" text NOT NULL DEFAULT '', \"Message\" text NOT NULL DEFAULT '', \"AssignedTo\" text NULL, \"Status\" text NOT NULL DEFAULT 'Open', \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ResolvedAt\" timestamp NULL)",
                "CREATE TABLE IF NOT EXISTS public.\"AuditLogs\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"EntityType\" text NOT NULL DEFAULT '', \"EntityCode\" text NOT NULL DEFAULT '', \"Action\" text NOT NULL DEFAULT '', \"FromStatus\" text NULL, \"ToStatus\" text NULL, \"Actor\" text NOT NULL DEFAULT 'system', \"Detail\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterCustomers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL DEFAULT '', \"CustomerType\" text NOT NULL DEFAULT 'Individual', \"FullName\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"Email\" text NULL, \"IdentityNo\" text NULL, \"TaxCode\" text NULL, \"CompanyName\" text NULL, \"Province\" text NOT NULL DEFAULT 'Hà Nội', \"Address\" text NULL, \"Tier\" text NOT NULL DEFAULT 'Standard', \"CreditLimit\" numeric NOT NULL DEFAULT 0, \"CurrentDebt\" numeric NOT NULL DEFAULT 0, \"MarketingConsent\" boolean NOT NULL DEFAULT true, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterModels\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"ModelCode\" text NOT NULL DEFAULT '', \"ModelName\" text NOT NULL DEFAULT '', \"SpecCode\" text NOT NULL DEFAULT '', \"VariantName\" text NOT NULL DEFAULT '', \"Segment\" text NOT NULL DEFAULT 'SUV', \"FuelType\" text NOT NULL DEFAULT 'Gasoline', \"Transmission\" text NOT NULL DEFAULT 'AT', \"ModelYear\" integer NOT NULL DEFAULT 2026, \"BaseListPrice\" numeric NOT NULL DEFAULT 0, \"FloorPrice\" numeric NOT NULL DEFAULT 0, \"CostPrice\" numeric NOT NULL DEFAULT 0, \"DefaultVatRate\" numeric NOT NULL DEFAULT 10, \"RegistrationFeeRate\" numeric NOT NULL DEFAULT 10, \"WarrantyMonths\" integer NOT NULL DEFAULT 60, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterDealers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"DealerCode\" text NOT NULL DEFAULT '', \"DealerName\" text NOT NULL DEFAULT '', \"ChannelType\" text NOT NULL DEFAULT 'Showroom', \"Region\" text NOT NULL DEFAULT 'North', \"Tier\" text NOT NULL DEFAULT '3S', \"TaxCode\" text NULL, \"Hotline\" text NULL, \"ManagerName\" text NULL, \"Address\" text NULL, \"CreditLimit\" numeric NOT NULL DEFAULT 0, \"CurrentReceivable\" numeric NOT NULL DEFAULT 0, \"MinDepositPercent\" numeric NOT NULL DEFAULT 10, \"IsCreditBlocked\" boolean NOT NULL DEFAULT false, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterSalesReps\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"StaffCode\" text NOT NULL DEFAULT '', \"FullName\" text NOT NULL DEFAULT '', \"Email\" text NOT NULL DEFAULT '', \"Phone\" text NOT NULL DEFAULT '', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"Title\" text NOT NULL DEFAULT 'TVBH', \"CommissionTier\" text NOT NULL DEFAULT 'Tier1_Standard', \"BaseCommissionRate\" numeric NOT NULL DEFAULT 1.2, \"AcceleratorBonusRate\" numeric NOT NULL DEFAULT 0.5, \"MonthlyUnitQuota\" integer NOT NULL DEFAULT 6, \"MonthlyRevenueQuota\" numeric NOT NULL DEFAULT 5000000000, \"MaxDiscountPercent\" numeric NOT NULL DEFAULT 5, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterPriceRules\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RuleCode\" text NOT NULL DEFAULT '', \"RuleName\" text NOT NULL DEFAULT '', \"PolicyCode\" text NOT NULL DEFAULT 'STANDARD', \"ModelCode\" text NOT NULL DEFAULT '', \"ChannelType\" text NOT NULL DEFAULT 'Showroom', \"RetailListPrice\" numeric NOT NULL DEFAULT 0, \"WholesalePrice\" numeric NOT NULL DEFAULT 0, \"MaxRepDiscountPercent\" numeric NOT NULL DEFAULT 5, \"MaxManagerDiscountPercent\" numeric NOT NULL DEFAULT 10, \"MinDepositPercent\" numeric NOT NULL DEFAULT 10, \"EffectiveFrom\" timestamp NOT NULL DEFAULT now(), \"EffectiveTo\" timestamp NOT NULL DEFAULT now(), \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterVinUnits\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Vin\" text NOT NULL DEFAULT '', \"EngineNo\" text NULL, \"ModelCode\" text NOT NULL DEFAULT '', \"ModelName\" text NOT NULL DEFAULT '', \"ColorName\" text NOT NULL DEFAULT 'Trắng', \"WarehouseName\" text NOT NULL DEFAULT 'Kho Trung tâm Hà Nội', \"ManufactureYear\" integer NOT NULL DEFAULT 2026, \"UnitStatus\" text NOT NULL DEFAULT 'Available', \"PdiStatus\" text NOT NULL DEFAULT 'Passed', \"ReservedOrderCode\" text NULL, \"CostPrice\" numeric NOT NULL DEFAULT 0, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterVehicleColors\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"ColorCode\" text NOT NULL DEFAULT '', \"ColorName\" text NOT NULL DEFAULT '', \"ColorCategory\" text NOT NULL DEFAULT 'Standard', \"HexCode\" text NOT NULL DEFAULT '#FFFFFF', \"InteriorColorName\" text NOT NULL DEFAULT 'Đen', \"SurchargeAmount\" numeric NOT NULL DEFAULT 0, \"EstimatedLeadDays\" integer NOT NULL DEFAULT 7, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterPromotions\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PromoCode\" text NOT NULL DEFAULT '', \"PromoName\" text NOT NULL DEFAULT '', \"PromoType\" text NOT NULL DEFAULT 'CashDiscount', \"DiscountType\" text NOT NULL DEFAULT 'FixedAmount', \"DiscountValue\" numeric NOT NULL DEFAULT 0, \"MaxCapAmount\" numeric NOT NULL DEFAULT 0, \"ApplicableChannels\" text NOT NULL DEFAULT 'Showroom', \"IsStackable\" boolean NOT NULL DEFAULT false, \"TotalBudget\" numeric NOT NULL DEFAULT 0, \"UsedBudget\" numeric NOT NULL DEFAULT 0, \"MaxRedemptions\" integer NOT NULL DEFAULT 100, \"UsedRedemptions\" integer NOT NULL DEFAULT 0, \"ValidFrom\" timestamp NOT NULL DEFAULT now(), \"ValidTo\" timestamp NOT NULL DEFAULT now(), \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterWarehouses\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"WarehouseCode\" text NOT NULL DEFAULT '', \"WarehouseName\" text NOT NULL DEFAULT '', \"WarehouseType\" text NOT NULL DEFAULT 'ShowroomLot', \"DealerCode\" text NOT NULL DEFAULT 'VN001', \"Province\" text NOT NULL DEFAULT 'Hà Nội', \"Address\" text NULL, \"CapacityUnits\" integer NOT NULL DEFAULT 80, \"ManagerName\" text NULL, \"ManagerPhone\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterTransporters\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"TransporterCode\" text NOT NULL DEFAULT '', \"TransporterName\" text NOT NULL DEFAULT '', \"ServiceType\" text NOT NULL DEFAULT 'CarCarrier', \"TaxCode\" text NULL, \"ContactPerson\" text NULL, \"Phone\" text NULL, \"DefaultPlateNos\" text NULL, \"BaseFeePerKm\" numeric NOT NULL DEFAULT 28000, \"SlaHoursIntraCity\" integer NOT NULL DEFAULT 12, \"SlaHoursInterProvince\" integer NOT NULL DEFAULT 48, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterBankPartners\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"BankCode\" text NOT NULL DEFAULT '', \"BankName\" text NOT NULL DEFAULT '', \"MaxLtvPercent\" numeric NOT NULL DEFAULT 80, \"MaxTenorMonths\" integer NOT NULL DEFAULT 84, \"PreferentialRate\" numeric NOT NULL DEFAULT 7.9, \"SlaApprovalDays\" integer NOT NULL DEFAULT 2, \"ContactRmName\" text NULL, \"ContactRmPhone\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterPaymentMethods\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"MethodCode\" text NOT NULL DEFAULT '', \"MethodName\" text NOT NULL DEFAULT '', \"MethodType\" text NOT NULL DEFAULT 'BankTransfer', \"BankAccountNo\" text NULL, \"BankName\" text NULL, \"GatewayFeePercent\" numeric NOT NULL DEFAULT 0, \"AutoVerifyEnabled\" boolean NOT NULL DEFAULT false, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
                "CREATE TABLE IF NOT EXISTS public.\"MasterInvoiceSeries\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"TemplateCode\" text NOT NULL DEFAULT '1', \"SeriesCode\" text NOT NULL DEFAULT 'C26TAA', \"StartNumber\" integer NOT NULL DEFAULT 1, \"CurrentNumber\" integer NOT NULL DEFAULT 100, \"EndNumber\" integer NOT NULL DEFAULT 999999, \"DefaultTaxRate\" numeric NOT NULL DEFAULT 10, \"TvanProvider\" text NOT NULL DEFAULT 'Hilo', \"IsDefault\" boolean NOT NULL DEFAULT true, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())"
            };
            await ExecuteDdlAsync(db, pgSqls, "Postgres");
        }

        var orgId = TenantContext.DefaultOrgId;
        if (!await db.Orgs.AnyAsync(o => o.Id == orgId))
            db.Orgs.Add(new Org { Id = orgId, Name = "Showroom Hyundai Đông Đô", ApiKey = "demo-sales" });
        await db.SaveChangesAsync();

        await SeedMastersAsync(db, orgId);
        await SeedRichEnterpriseDataAsync(db);
    }

    private static async Task SeedMastersAsync(AppDbContext db, Guid orgId)
    {
        var now = DateTime.Now;

        // 1. MasterDealers (10 Dealers & Omnichannel Hubs)
        var dealers = new[]
        {
            new MasterDealer { OrgId = orgId, DealerCode = "VN001", DealerName = "Hyundai Đông Đô (Flagship 3S)", ChannelType = "Showroom", Region = "North", Tier = "3S", TaxCode = "0101234567", Hotline = "024-3768-9999", ManagerName = "Nguyễn Hoàng Nam", Address = "11 Hoàng Cầu, Đống Đa, Hà Nội", CreditLimit = 25_000_000_000m, CurrentReceivable = 6_750_000_000m, MinDepositPercent = 10m },
            new MasterDealer { OrgId = orgId, DealerCode = "VN002", DealerName = "Hyundai Nam Trung (Cầu Giấy 3S)", ChannelType = "Showroom", Region = "North", Tier = "3S", TaxCode = "0102345678", Hotline = "024-3795-8888", ManagerName = "Trần Minh Tuấn", Address = "99 Phạm Văn Đồng, Bắc Từ Liêm, Hà Nội", CreditLimit = 20_000_000_000m, CurrentReceivable = 4_200_000_000m, MinDepositPercent = 10m },
            new MasterDealer { OrgId = orgId, DealerCode = "VN003", DealerName = "Hyundai Giải Phóng (3S)", ChannelType = "Showroom", Region = "North", Tier = "3S", TaxCode = "0103456789", Hotline = "024-3864-7777", ManagerName = "Lê Quang Vinh", Address = "510 Ngọc Hồi, Thanh Trì, Hà Nội", CreditLimit = 18_000_000_000m, CurrentReceivable = 3_756_000_000m, MinDepositPercent = 10m },
            new MasterDealer { OrgId = orgId, DealerCode = "VN004", DealerName = "Hyundai Hải Phòng (Cảng 3S)", ChannelType = "Showroom", Region = "North", Tier = "3S", TaxCode = "0201122334", Hotline = "0225-374-6666", ManagerName = "Phạm Đức Anh", Address = "742 Nguyễn Văn Linh, Lê Chân, Hải Phòng", CreditLimit = 15_000_000_000m, CurrentReceivable = 5_970_000_000m, MinDepositPercent = 12m },
            new MasterDealer { OrgId = orgId, DealerCode = "VN005", DealerName = "Hyundai Bình Dương (3S)", ChannelType = "Showroom", Region = "South", Tier = "3S", TaxCode = "3701122334", Hotline = "0274-382-5555", ManagerName = "Võ Thanh Tùng", Address = "48A Đại lộ Bình Dương, Thuận An", CreditLimit = 18_000_000_000m, CurrentReceivable = 2_400_000_000m, MinDepositPercent = 10m },
            new MasterDealer { OrgId = orgId, DealerCode = "VN006", DealerName = "Hyundai Đà Nẵng (Miền Trung)", ChannelType = "Showroom", Region = "Central", Tier = "3S", TaxCode = "0401122334", Hotline = "0236-365-4444", ManagerName = "Đặng Ngọc Sơn", Address = "158 Duy Tân, Hải Châu, Đà Nẵng", CreditLimit = 14_000_000_000m, CurrentReceivable = 2_938_000_000m, MinDepositPercent = 10m },
            new MasterDealer { OrgId = orgId, DealerCode = "VN007", DealerName = "Hyundai Cần Thơ (ĐBSCL)", ChannelType = "Showroom", Region = "South", Tier = "2S", TaxCode = "1801122334", Hotline = "0292-376-3333", ManagerName = "Huỳnh Minh Khang", Address = "91 Cách Mạng Tháng 8, Cần Thơ", CreditLimit = 10_000_000_000m, CurrentReceivable = 1_200_000_000m, MinDepositPercent = 12m },
            new MasterDealer { OrgId = orgId, DealerCode = "VN008", DealerName = "Hyundai Quảng Ninh (Đông Bắc)", ChannelType = "Showroom", Region = "North", Tier = "2S", TaxCode = "5701122334", Hotline = "0203-381-2222", ManagerName = "Bùi Văn Hải", Address = "Km103 QL18, Hạ Long, Quảng Ninh", CreditLimit = 12_000_000_000m, CurrentReceivable = 2_738_000_000m, MinDepositPercent = 10m },
            new MasterDealer { OrgId = orgId, DealerCode = "OMNI-HN", DealerName = "Kênh Omnichannel Miền Bắc (Web/TikTok)", ChannelType = "Marketplace", Region = "North", Tier = "Hub", TaxCode = "0109988111", Hotline = "1900-6688", ManagerName = "Nguyễn Thu Hà", Address = "Hub Số hóa, Cầu Giấy, Hà Nội", CreditLimit = 30_000_000_000m, CurrentReceivable = 1_800_000_000m, MinDepositPercent = 5m },
            new MasterDealer { OrgId = orgId, DealerCode = "OMNI-HCM", DealerName = "Kênh Omnichannel Miền Nam (Web/Shopee)", ChannelType = "Website", Region = "South", Tier = "Hub", TaxCode = "0309988222", Hotline = "1900-6699", ManagerName = "Trần Bảo Châu", Address = "Hub Số hóa, Thủ Đức, TP.HCM", CreditLimit = 30_000_000_000m, CurrentReceivable = 1_439_000_000m, MinDepositPercent = 5m }
        };
        foreach (var d in dealers)
        {
            if (!await db.MasterDealers.AnyAsync(x => x.OrgId == orgId && x.DealerCode == d.DealerCode))
                db.MasterDealers.Add(d);
        }

        // 2. MasterModels (12 Vehicle Models & Specs)
        var models = new[]
        {
            new MasterModel { OrgId = orgId, ModelCode = "SANTAFE", ModelName = "Santa Fe 2.5 HTRAC", SpecCode = "SF25-PRE", VariantName = "Calligraphy 2.5 Turbo HTRAC", Segment = "SUV", FuelType = "Gasoline", Transmission = "8DCT", ModelYear = 2026, BaseListPrice = 1_365_000_000m, FloorPrice = 1_280_000_000m, CostPrice = 1_110_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 12m },
            new MasterModel { OrgId = orgId, ModelCode = "SANTAFE-HEV", ModelName = "Santa Fe Hybrid", SpecCode = "SF-HEV", VariantName = "1.6 Turbo Hybrid HTRAC", Segment = "SUV", FuelType = "Hybrid", Transmission = "6AT", ModelYear = 2026, BaseListPrice = 1_369_000_000m, FloorPrice = 1_295_000_000m, CostPrice = 1_140_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 12m },
            new MasterModel { OrgId = orgId, ModelCode = "SANTAFE-EXC", ModelName = "Santa Fe Exclusive", SpecCode = "SF-EXC", VariantName = "2.5 Exclusive 7 chỗ", Segment = "SUV", FuelType = "Gasoline", Transmission = "8AT", ModelYear = 2026, BaseListPrice = 1_069_000_000m, FloorPrice = 1_010_000_000m, CostPrice = 890_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 12m },
            new MasterModel { OrgId = orgId, ModelCode = "TUCSON", ModelName = "Tucson 2.0 Đặc Biệt", SpecCode = "TUC-SPE", VariantName = "2.0 Xăng Đặc Biệt", Segment = "SUV", FuelType = "Gasoline", Transmission = "6AT", ModelYear = 2026, BaseListPrice = 939_000_000m, FloorPrice = 885_000_000m, CostPrice = 770_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 10m },
            new MasterModel { OrgId = orgId, ModelCode = "TUCSON-TUR", ModelName = "Tucson 1.6 Turbo", SpecCode = "TUC-TUR", VariantName = "1.6 T-GDi HTRAC", Segment = "SUV", FuelType = "Gasoline", Transmission = "7DCT", ModelYear = 2026, BaseListPrice = 1_019_000_000m, FloorPrice = 955_000_000m, CostPrice = 835_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 10m },
            new MasterModel { OrgId = orgId, ModelCode = "CRETA", ModelName = "Creta 1.5 Cao Cấp", SpecCode = "CRE-PRE", VariantName = "1.5 Smartstream Cao Cấp", Segment = "SUV", FuelType = "Gasoline", Transmission = "IVT", ModelYear = 2026, BaseListPrice = 740_000_000m, FloorPrice = 695_000_000m, CostPrice = 610_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 10m },
            new MasterModel { OrgId = orgId, ModelCode = "CRETA-SPE", ModelName = "Creta 1.5 Đặc Biệt", SpecCode = "CRE-SPE", VariantName = "1.5 Smartstream Đặc Biệt", Segment = "SUV", FuelType = "Gasoline", Transmission = "IVT", ModelYear = 2026, BaseListPrice = 699_000_000m, FloorPrice = 655_000_000m, CostPrice = 575_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 10m },
            new MasterModel { OrgId = orgId, ModelCode = "ACCENT", ModelName = "Accent 1.5 AT Cao Cấp", SpecCode = "ACC-PRE", VariantName = "1.5 Smartstream IVT Cao Cấp", Segment = "Sedan", FuelType = "Gasoline", Transmission = "IVT", ModelYear = 2026, BaseListPrice = 569_000_000m, FloorPrice = 535_000_000m, CostPrice = 470_000_000m, DefaultVatRate = 8m, RegistrationFeeRate = 10m },
            new MasterModel { OrgId = orgId, ModelCode = "ACCENT-AT", ModelName = "Accent 1.5 AT", SpecCode = "ACC-AT", VariantName = "1.5 Smartstream AT Tiêu chuẩn", Segment = "Sedan", FuelType = "Gasoline", Transmission = "IVT", ModelYear = 2026, BaseListPrice = 529_000_000m, FloorPrice = 495_000_000m, CostPrice = 435_000_000m, DefaultVatRate = 8m, RegistrationFeeRate = 10m },
            new MasterModel { OrgId = orgId, ModelCode = "IONIQ5", ModelName = "IONIQ 5 Prestige", SpecCode = "IQ5-PRE", VariantName = "EV 72.6 kWh Long Range", Segment = "EV", FuelType = "EV", Transmission = "Single-Speed", ModelYear = 2026, BaseListPrice = 1_450_000_000m, FloorPrice = 1_360_000_000m, CostPrice = 1_190_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 0m },
            new MasterModel { OrgId = orgId, ModelCode = "PALISADE", ModelName = "Palisade 2.2D Exclusive", SpecCode = "PAL-EXC", VariantName = "2.2 CRDi HTRAC 7 chỗ", Segment = "SUV", FuelType = "Diesel", Transmission = "8AT", ModelYear = 2026, BaseListPrice = 1_469_000_000m, FloorPrice = 1_390_000_000m, CostPrice = 1_210_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 12m },
            new MasterModel { OrgId = orgId, ModelCode = "CUSTIN", ModelName = "Custin 2.0T Cao Cấp", SpecCode = "CUS-PRE", VariantName = "MPV 2.0 Turbo 7 chỗ", Segment = "MPV", FuelType = "Gasoline", Transmission = "8AT", ModelYear = 2026, BaseListPrice = 999_000_000m, FloorPrice = 940_000_000m, CostPrice = 825_000_000m, DefaultVatRate = 10m, RegistrationFeeRate = 10m }
        };
        foreach (var m in models)
        {
            if (!await db.MasterModels.AnyAsync(x => x.OrgId == orgId && x.SpecCode == m.SpecCode))
                db.MasterModels.Add(m);
        }

        // 3. MasterSalesReps (8 Sales Consultants & Managers)
        var reps = new[]
        {
            new MasterSalesRep { OrgId = orgId, StaffCode = "TVBH-001", FullName = "Phạm Văn Hải", Email = "hai.pv@minisales.local", Phone = "0901112201", DealerCode = "VN001", Title = "SalesManager", CommissionTier = "Tier3_Elite", BaseCommissionRate = 1.6m, AcceleratorBonusRate = 0.8m, MonthlyUnitQuota = 8, MonthlyRevenueQuota = 8_000_000_000m, MaxDiscountPercent = 10m },
            new MasterSalesRep { OrgId = orgId, StaffCode = "TVBH-002", FullName = "Lê Thu Thảo", Email = "thao.lt@minisales.local", Phone = "0901112202", DealerCode = "VN001", Title = "TeamLead", CommissionTier = "Tier2_Senior", BaseCommissionRate = 1.4m, AcceleratorBonusRate = 0.6m, MonthlyUnitQuota = 6, MonthlyRevenueQuota = 5_500_000_000m, MaxDiscountPercent = 8m },
            new MasterSalesRep { OrgId = orgId, StaffCode = "TVBH-003", FullName = "Nguyễn Đức Mạnh", Email = "manh.nd@minisales.local", Phone = "0901112203", DealerCode = "VN002", Title = "TeamLead", CommissionTier = "Tier2_Senior", BaseCommissionRate = 1.4m, AcceleratorBonusRate = 0.6m, MonthlyUnitQuota = 6, MonthlyRevenueQuota = 5_800_000_000m, MaxDiscountPercent = 8m },
            new MasterSalesRep { OrgId = orgId, StaffCode = "TVBH-004", FullName = "Trần Bảo Ngọc", Email = "ngoc.tb@minisales.local", Phone = "0901112204", DealerCode = "VN001", Title = "TVBH", CommissionTier = "Tier1_Standard", BaseCommissionRate = 1.2m, AcceleratorBonusRate = 0.4m, MonthlyUnitQuota = 5, MonthlyRevenueQuota = 4_200_000_000m, MaxDiscountPercent = 5m },
            new MasterSalesRep { OrgId = orgId, StaffCode = "TVBH-005", FullName = "Vũ Quang Huy", Email = "huy.vq@minisales.local", Phone = "0901112205", DealerCode = "VN002", Title = "TVBH", CommissionTier = "Tier1_Standard", BaseCommissionRate = 1.2m, AcceleratorBonusRate = 0.4m, MonthlyUnitQuota = 5, MonthlyRevenueQuota = 4_500_000_000m, MaxDiscountPercent = 5m },
            new MasterSalesRep { OrgId = orgId, StaffCode = "TVBH-006", FullName = "Đặng Minh Khôi", Email = "khoi.dm@minisales.local", Phone = "0901112206", DealerCode = "VN003", Title = "B2B_AM", CommissionTier = "Tier3_Elite", BaseCommissionRate = 1.5m, AcceleratorBonusRate = 0.7m, MonthlyUnitQuota = 10, MonthlyRevenueQuota = 10_000_000_000m, MaxDiscountPercent = 10m },
            new MasterSalesRep { OrgId = orgId, StaffCode = "TVBH-007", FullName = "Nguyễn Thu Hà", Email = "ha.nt@minisales.local", Phone = "0901112207", DealerCode = "OMNI-HN", Title = "TeamLead", CommissionTier = "Tier2_Senior", BaseCommissionRate = 1.3m, AcceleratorBonusRate = 0.5m, MonthlyUnitQuota = 7, MonthlyRevenueQuota = 6_000_000_000m, MaxDiscountPercent = 6m },
            new MasterSalesRep { OrgId = orgId, StaffCode = "TVBH-008", FullName = "Trần Bảo Châu", Email = "chau.tb@minisales.local", Phone = "0901112208", DealerCode = "OMNI-HCM", Title = "TVBH", CommissionTier = "Tier2_Senior", BaseCommissionRate = 1.3m, AcceleratorBonusRate = 0.5m, MonthlyUnitQuota = 7, MonthlyRevenueQuota = 6_500_000_000m, MaxDiscountPercent = 6m }
        };
        foreach (var r in reps)
        {
            if (!await db.MasterSalesReps.AnyAsync(x => x.OrgId == orgId && x.StaffCode == r.StaffCode))
                db.MasterSalesReps.Add(r);
        }

        // 4. MasterCustomers (12 B2C & B2B Fleet Customers)
        var customers = new[]
        {
            new MasterCustomer { OrgId = orgId, Code = "KH-260001", CustomerType = "Corporate", FullName = "Công ty CP Vận tải An Phát", Phone = "0988123456", Email = "ketoan@anphatlog.vn", TaxCode = "0101122334", CompanyName = "Công ty CP Vận tải An Phát", Province = "Hà Nội", Address = "Long Biên, Hà Nội", Tier = "Fleet", CreditLimit = 5_000_000_000m, CurrentDebt = 0m },
            new MasterCustomer { OrgId = orgId, Code = "KH-260002", CustomerType = "Individual", FullName = "Nguyễn Văn Hùng", Phone = "0912345678", Email = "hung.nv@gmail.com", IdentityNo = "001089012345", TaxCode = "0108992211", Province = "Hà Nội", Address = "Cầu Giấy, Hà Nội", Tier = "Gold" },
            new MasterCustomer { OrgId = orgId, Code = "KH-260003", CustomerType = "Individual", FullName = "Lê Thị Mai", Phone = "0909876543", Email = "mai.le@vnpt.vn", IdentityNo = "001192045678", Province = "Hà Nội", Address = "Đống Đa, Hà Nội", Tier = "Silver", CurrentDebt = 670_000_000m },
            new MasterCustomer { OrgId = orgId, Code = "KH-260004", CustomerType = "Individual", FullName = "Trần Minh Quân", Phone = "0904123789", Email = "quan.tm@gmail.com", IdentityNo = "001090056789", Province = "Hà Nội", Address = "Thanh Xuân, Hà Nội", Tier = "Standard", CurrentDebt = 814_000_000m },
            new MasterCustomer { OrgId = orgId, Code = "KH-260005", CustomerType = "Individual", FullName = "Phạm Ngọc Long", Phone = "0977112299", Email = "long.pn@fpt.vn", IdentityNo = "001088033445", TaxCode = "0109123456", Province = "Hà Nội", Address = "Đống Đa, Hà Nội", Tier = "VIP" },
            new MasterCustomer { OrgId = orgId, Code = "KH-260006", CustomerType = "Corporate", FullName = "Công ty TNHH Công nghệ Xanh", Phone = "0913889977", Email = "procurement@xanh.vn", TaxCode = "0107766554", CompanyName = "Công ty TNHH Công nghệ Xanh", Province = "Hà Nội", Address = "KCN Hòa Lạc, Hà Nội", Tier = "Fleet", CreditLimit = 3_000_000_000m, CurrentDebt = 1_210_000_000m },
            new MasterCustomer { OrgId = orgId, Code = "KH-260007", CustomerType = "Individual", FullName = "Vũ Hoàng Anh", Phone = "0936114477", Email = "anh.vh@techcorp.vn", IdentityNo = "001091077889", TaxCode = "0102233445", Province = "Hà Nội", Address = "Bắc Từ Liêm, Hà Nội", Tier = "VIP" },
            new MasterCustomer { OrgId = orgId, Code = "KH-260008", CustomerType = "Corporate", FullName = "Công ty CP Dịch vụ Du lịch Phương Nam", Phone = "02838229900", Email = "fleet@phuongnamtravel.vn", TaxCode = "0309988776", CompanyName = "Công ty CP Dịch vụ Du lịch Phương Nam", Province = "TP.HCM", Address = "Quận 7, TP.HCM", Tier = "Fleet", CreditLimit = 8_000_000_000m },
            new MasterCustomer { OrgId = orgId, Code = "KH-260009", CustomerType = "Individual", FullName = "Ngô Bảo Trâm", Phone = "0906228833", Email = "tram.nb@evn.vn", IdentityNo = "079194011223", TaxCode = "0105432198", Province = "TP.HCM", Address = "Quận 7, TP.HCM", Tier = "VIP" },
            new MasterCustomer { OrgId = orgId, Code = "KH-260010", CustomerType = "Individual", FullName = "Nguyễn Hoàng Minh", Phone = "0909334455", Email = "minh.nh@gmail.com", IdentityNo = "079091066778", TaxCode = "0308877665", Province = "TP.HCM", Address = "TP Thủ Đức, TP.HCM", Tier = "Gold" },
            new MasterCustomer { OrgId = orgId, Code = "KH-260011", CustomerType = "Corporate", FullName = "Công ty TNHH Thương mại & Kho vận Bắc Việt", Phone = "02437788990", Email = "ops@bacvietlog.vn", TaxCode = "2300998877", CompanyName = "Công ty TNHH Thương mại & Kho vận Bắc Việt", Province = "Bắc Ninh", Address = "KCN VSIP Bắc Ninh", Tier = "Fleet", CreditLimit = 4_000_000_000m, CurrentDebt = 480_000_000m },
            new MasterCustomer { OrgId = orgId, Code = "KH-260012", CustomerType = "Individual", FullName = "Lê Vũ Thành Đạt", Phone = "0917665544", Email = "dat.lvt@gmail.com", IdentityNo = "001095088990", TaxCode = "0103344556", Province = "Hà Nội", Address = "Tây Hồ, Hà Nội", Tier = "Gold" }
        };
        foreach (var c in customers)
        {
            if (!await db.MasterCustomers.AnyAsync(x => x.OrgId == orgId && x.Code == c.Code))
                db.MasterCustomers.Add(c);
        }

        // 5. MasterPriceRules (8 Price Lists & Discount Approval Rules)
        var priceRules = new[]
        {
            new MasterPriceRule { OrgId = orgId, RuleCode = "PR-SF25-STD", RuleName = "Bảng giá niêm yết Santa Fe 2.5 HTRAC", PolicyCode = "STANDARD", ModelCode = "SANTAFE", ChannelType = "Showroom", RetailListPrice = 1_365_000_000m, WholesalePrice = 1_240_000_000m, MaxRepDiscountPercent = 4m, MaxManagerDiscountPercent = 10m, MinDepositPercent = 10m, EffectiveFrom = now.AddDays(-60), EffectiveTo = now.AddDays(180) },
            new MasterPriceRule { OrgId = orgId, RuleCode = "PR-TUC-STD", RuleName = "Bảng giá niêm yết Tucson 2.0 Đặc Biệt", PolicyCode = "STANDARD", ModelCode = "TUCSON", ChannelType = "Showroom", RetailListPrice = 939_000_000m, WholesalePrice = 855_000_000m, MaxRepDiscountPercent = 5m, MaxManagerDiscountPercent = 10m, MinDepositPercent = 10m, EffectiveFrom = now.AddDays(-60), EffectiveTo = now.AddDays(180) },
            new MasterPriceRule { OrgId = orgId, RuleCode = "PR-CRE-STD", RuleName = "Bảng giá niêm yết Creta 1.5 Cao Cấp", PolicyCode = "STANDARD", ModelCode = "CRETA", ChannelType = "Showroom", RetailListPrice = 740_000_000m, WholesalePrice = 672_000_000m, MaxRepDiscountPercent = 5m, MaxManagerDiscountPercent = 10m, MinDepositPercent = 10m, EffectiveFrom = now.AddDays(-60), EffectiveTo = now.AddDays(180) },
            new MasterPriceRule { OrgId = orgId, RuleCode = "PR-ACC-OMNI", RuleName = "Giá ưu đãi Accent 1.5 AT Omnichannel", PolicyCode = "OMNI-B2C", ModelCode = "ACCENT", ChannelType = "Marketplace", RetailListPrice = 569_000_000m, WholesalePrice = 518_000_000m, MaxRepDiscountPercent = 4m, MaxManagerDiscountPercent = 8m, MinDepositPercent = 5m, EffectiveFrom = now.AddDays(-30), EffectiveTo = now.AddDays(120) },
            new MasterPriceRule { OrgId = orgId, RuleCode = "PR-IQ5-FLEET", RuleName = "Chính sách Lô B2B IONIQ 5 Prestige", PolicyCode = "FLEET", ModelCode = "IONIQ5", ChannelType = "B2B_Fleet", RetailListPrice = 1_450_000_000m, WholesalePrice = 1_310_000_000m, MaxRepDiscountPercent = 6m, MaxManagerDiscountPercent = 10m, MinDepositPercent = 15m, EffectiveFrom = now.AddDays(-45), EffectiveTo = now.AddDays(180) },
            new MasterPriceRule { OrgId = orgId, RuleCode = "PR-PAL-CSC", RuleName = "Chính sách Kế hoạch Đại lý Palisade", PolicyCode = "CSC", ModelCode = "PALISADE", ChannelType = "Showroom", RetailListPrice = 1_469_000_000m, WholesalePrice = 1_340_000_000m, MaxRepDiscountPercent = 4m, MaxManagerDiscountPercent = 10m, MinDepositPercent = 10m, EffectiveFrom = now.AddDays(-45), EffectiveTo = now.AddDays(180) },
            new MasterPriceRule { OrgId = orgId, RuleCode = "PR-CUS-FLEET", RuleName = "Chính sách Lô Du lịch Custin 2.0T", PolicyCode = "FLEET", ModelCode = "CUSTIN", ChannelType = "B2B_Fleet", RetailListPrice = 999_000_000m, WholesalePrice = 910_000_000m, MaxRepDiscountPercent = 5m, MaxManagerDiscountPercent = 10m, MinDepositPercent = 15m, EffectiveFrom = now.AddDays(-30), EffectiveTo = now.AddDays(180) },
            new MasterPriceRule { OrgId = orgId, RuleCode = "PR-SFHEV-STD", RuleName = "Bảng giá niêm yết Santa Fe Hybrid", PolicyCode = "STANDARD", ModelCode = "SANTAFE-HEV", ChannelType = "Showroom", RetailListPrice = 1_369_000_000m, WholesalePrice = 1_250_000_000m, MaxRepDiscountPercent = 4m, MaxManagerDiscountPercent = 10m, MinDepositPercent = 10m, EffectiveFrom = now.AddDays(-30), EffectiveTo = now.AddDays(180) }
        };
        foreach (var pr in priceRules)
        {
            if (!await db.MasterPriceRules.AnyAsync(x => x.OrgId == orgId && x.RuleCode == pr.RuleCode))
                db.MasterPriceRules.Add(pr);
        }

        // 6. MasterVinUnits (16 VIN Units in Stock + Allocated)
        var vins = new[]
        {
            new MasterVinUnit { OrgId = orgId, Vin = "KMHE281BBSA129841", EngineNo = "G4KN-129841", ModelCode = "SANTAFE", ModelName = "Santa Fe 2.5 HTRAC", ColorName = "Trắng Ngọc Trai", WarehouseName = "Kho KCN Gián Khẩu", UnitStatus = "Reserved", PdiStatus = "Passed", ReservedOrderCode = "SO2603010001", CostPrice = 1_110_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHE281BBSA987654", EngineNo = "G4NA-987654", ModelCode = "TUCSON", ModelName = "Tucson 2.0 AT", ColorName = "Đen Phantom", WarehouseName = "Kho Cầu Giấy HN", UnitStatus = "Sold", PdiStatus = "Passed", ReservedOrderCode = "SO2602150002", CostPrice = 770_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHE281BBSA334455", EngineNo = "G4FL-334455", ModelCode = "CRETA", ModelName = "Creta 1.5 Cao Cấp", ColorName = "Đỏ Đô", WarehouseName = "Kho Đông Đô HN", UnitStatus = "Reserved", PdiStatus = "Passed", ReservedOrderCode = "SO2603200003", CostPrice = 610_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHJ3815BPU019922", EngineNo = "G4NM-019922", ModelCode = "TUCSON", ModelName = "Tucson 2.0 Đặc Biệt", ColorName = "Trắng", WarehouseName = "Kho Đông Đô HN", UnitStatus = "Reserved", PdiStatus = "Passed", ReservedOrderCode = "SO2603200004", CostPrice = 770_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHKN81AFPU089215", EngineNo = "EM16-089215", ModelCode = "IONIQ5", ModelName = "IONIQ 5 Prestige", ColorName = "Xám Titan", WarehouseName = "Kho Trung tâm HN", UnitStatus = "Reserved", PdiStatus = "Passed", ReservedOrderCode = "SO2603200006", CostPrice = 1_190_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHS3811DRU771002", EngineNo = "G4FT-771002", ModelCode = "SANTAFE-HEV", ModelName = "Santa Fe Hybrid", ColorName = "Xám", WarehouseName = "Kho Cầu Giấy HN", UnitStatus = "InDelivery", PdiStatus = "Passed", ReservedOrderCode = "SO2603200007", CostPrice = 1_140_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHS26VIN00000101", EngineNo = "G4KN-260101", ModelCode = "SANTAFE", ModelName = "Santa Fe 2.5 HTRAC", ColorName = "Trắng Ngọc Trai", WarehouseName = "Kho Trung tâm HN", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 1_110_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHS26VIN00000102", EngineNo = "G4KN-260102", ModelCode = "SANTAFE-HEV", ModelName = "Santa Fe Hybrid", ColorName = "Xanh Rừng", WarehouseName = "Kho Trung tâm HN", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 1_140_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHT26VIN00000201", EngineNo = "G4NM-260201", ModelCode = "TUCSON", ModelName = "Tucson 2.0 Đặc Biệt", ColorName = "Bạc", WarehouseName = "Kho KCN Gián Khẩu", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 770_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHT26VIN00000202", EngineNo = "G4FP-260202", ModelCode = "TUCSON-TUR", ModelName = "Tucson 1.6 Turbo", ColorName = "Đỏ", WarehouseName = "Kho Cảng Hải Phòng", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 835_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHC26VIN00000301", EngineNo = "G4FL-260301", ModelCode = "CRETA", ModelName = "Creta 1.5 Cao Cấp", ColorName = "Trắng", WarehouseName = "Kho Đông Đô HN", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 610_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHA26VIN00000401", EngineNo = "G4FL-260401", ModelCode = "ACCENT", ModelName = "Accent 1.5 AT Cao Cấp", ColorName = "Bạc", WarehouseName = "Kho Trung tâm HN", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 470_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHI26VIN00000501", EngineNo = "EM16-260501", ModelCode = "IONIQ5", ModelName = "IONIQ 5 Prestige", ColorName = "Trắng Mờ", WarehouseName = "Kho Thủ Đức HCM", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 1_190_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHI26VIN00000502", EngineNo = "EM16-260502", ModelCode = "IONIQ5", ModelName = "IONIQ 5 Exclusive", ColorName = "Xanh Dương", WarehouseName = "Kho Trung tâm HN", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 1_080_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHP26VIN00000601", EngineNo = "D4HB-260601", ModelCode = "PALISADE", ModelName = "Palisade 2.2D Exclusive", ColorName = "Đen", WarehouseName = "Kho Thủ Đức HCM", UnitStatus = "Available", PdiStatus = "Pending", CostPrice = 1_210_000_000m },
            new MasterVinUnit { OrgId = orgId, Vin = "KMHU26VIN00000701", EngineNo = "G4KL-260701", ModelCode = "CUSTIN", ModelName = "Custin 2.0T Cao Cấp", ColorName = "Xám", WarehouseName = "Kho Thủ Đức HCM", UnitStatus = "Available", PdiStatus = "Passed", CostPrice = 825_000_000m }
        };
        foreach (var v in vins)
        {
            if (!await db.MasterVinUnits.AnyAsync(x => x.OrgId == orgId && x.Vin == v.Vin))
                db.MasterVinUnits.Add(v);
        }

        // 7. MasterVehicleColors (8 Exterior & Interior Colors)
        var colors = new[]
        {
            new MasterVehicleColor { OrgId = orgId, ColorCode = "WHT-PRL", ColorName = "Trắng Ngọc Trai", ColorCategory = "Metallic", HexCode = "#F8FAFC", InteriorColorName = "Nâu Da Bò", SurchargeAmount = 5_000_000m, EstimatedLeadDays = 5 },
            new MasterVehicleColor { OrgId = orgId, ColorCode = "BLK-PHN", ColorName = "Đen Phantom", ColorCategory = "Standard", HexCode = "#0F172A", InteriorColorName = "Đen", SurchargeAmount = 0m, EstimatedLeadDays = 3 },
            new MasterVehicleColor { OrgId = orgId, ColorCode = "SLV-MET", ColorName = "Bạc Ánh Kim", ColorCategory = "Metallic", HexCode = "#CBD5E1", InteriorColorName = "Đen", SurchargeAmount = 0m, EstimatedLeadDays = 5 },
            new MasterVehicleColor { OrgId = orgId, ColorCode = "RED-DGN", ColorName = "Đỏ Đô Dragon", ColorCategory = "Metallic", HexCode = "#B91C1C", InteriorColorName = "Đen Thể thao", SurchargeAmount = 5_000_000m, EstimatedLeadDays = 7 },
            new MasterVehicleColor { OrgId = orgId, ColorCode = "GRY-TIT", ColorName = "Xám Titan Mờ", ColorCategory = "Special", HexCode = "#475569", InteriorColorName = "Xám Sáng", SurchargeAmount = 12_000_000m, EstimatedLeadDays = 14 },
            new MasterVehicleColor { OrgId = orgId, ColorCode = "GRN-FRT", ColorName = "Xanh Rừng Sâu", ColorCategory = "Special", HexCode = "#14532D", InteriorColorName = "Kem Nappa", SurchargeAmount = 10_000_000m, EstimatedLeadDays = 12 },
            new MasterVehicleColor { OrgId = orgId, ColorCode = "BLU-OCN", ColorName = "Xanh Đại Dương", ColorCategory = "Metallic", HexCode = "#1D4ED8", InteriorColorName = "Đen", SurchargeAmount = 0m, EstimatedLeadDays = 7 },
            new MasterVehicleColor { OrgId = orgId, ColorCode = "TWO-WHT", ColorName = "Trắng Nóc Đen (Two-Tone)", ColorCategory = "TwoTone", HexCode = "#E2E8F0", InteriorColorName = "Đen Đỏ N-Line", SurchargeAmount = 15_000_000m, EstimatedLeadDays = 15 }
        };
        foreach (var c in colors)
            if (!await db.MasterVehicleColors.AnyAsync(x => x.OrgId == orgId && x.ColorCode == c.ColorCode))
                db.MasterVehicleColors.Add(c);

        // 8. MasterPromotions (6 Campaigns with Budget & Cap Controls)
        var promos = new[]
        {
            new MasterPromotion { OrgId = orgId, PromoCode = "KM-TET-26", PromoName = "Ưu đãi 50% Lệ phí trước bạ Q1-Q2/2026", PromoType = "RegistrationSupport", DiscountType = "FixedAmount", DiscountValue = 25_000_000m, MaxCapAmount = 40_000_000m, ApplicableChannels = "Showroom,Website", IsStackable = false, TotalBudget = 2_000_000_000m, UsedBudget = 325_000_000m, MaxRedemptions = 80, UsedRedemptions = 13, ValidFrom = now.AddDays(-45), ValidTo = now.AddDays(90) },
            new MasterPromotion { OrgId = orgId, PromoCode = "KM-EV-CHARGER", PromoName = "Tặng Trụ sạc tại nhà 7.4kW + 1 năm sạc miễn phí", PromoType = "EvCharging", DiscountType = "FixedAmount", DiscountValue = 20_000_000m, MaxCapAmount = 25_000_000m, ApplicableChannels = "Showroom,Website,B2B_Fleet", IsStackable = true, TotalBudget = 1_200_000_000m, UsedBudget = 180_000_000m, MaxRedemptions = 60, UsedRedemptions = 9, ValidFrom = now.AddDays(-30), ValidTo = now.AddDays(180) },
            new MasterPromotion { OrgId = orgId, PromoCode = "KM-OMNI-TIKTOK", PromoName = "Voucher Đặt cọc Online TikTok & Shopee Live", PromoType = "MarketplaceVoucher", DiscountType = "FixedAmount", DiscountValue = 10_000_000m, MaxCapAmount = 15_000_000m, ApplicableChannels = "TikTok,Shopee,Website", IsStackable = true, TotalBudget = 600_000_000m, UsedBudget = 110_000_000m, MaxRedemptions = 60, UsedRedemptions = 11, ValidFrom = now.AddDays(-20), ValidTo = now.AddDays(60) },
            new MasterPromotion { OrgId = orgId, PromoCode = "KM-FLEET-3P", PromoName = "Chiết khấu Doanh nghiệp B2B mua từ 3 xe", PromoType = "CashDiscount", DiscountType = "Percentage", DiscountValue = 3.0m, MaxCapAmount = 50_000_000m, ApplicableChannels = "B2B_Fleet", IsStackable = false, TotalBudget = 3_000_000_000m, UsedBudget = 450_000_000m, MaxRedemptions = 50, UsedRedemptions = 12, ValidFrom = now.AddDays(-60), ValidTo = now.AddDays(180) },
            new MasterPromotion { OrgId = orgId, PromoCode = "KM-BHVC-1Y", PromoName = "Tặng Gói Bảo hiểm Vật chất thân vỏ 1 năm", PromoType = "InsuranceGift", DiscountType = "FixedAmount", DiscountValue = 12_000_000m, MaxCapAmount = 18_000_000m, ApplicableChannels = "Showroom,Website", IsStackable = true, TotalBudget = 900_000_000m, UsedBudget = 144_000_000m, MaxRedemptions = 75, UsedRedemptions = 12, ValidFrom = now.AddDays(-30), ValidTo = now.AddDays(120) },
            new MasterPromotion { OrgId = orgId, PromoCode = "KM-ACC-3M", PromoName = "Tặng Gói Phụ kiện Phim 3M + Thảm 6D + Camera", PromoType = "AccessoryGift", DiscountType = "FixedAmount", DiscountValue = 8_500_000m, MaxCapAmount = 10_000_000m, ApplicableChannels = "Showroom,Website,TikTok", IsStackable = true, TotalBudget = 500_000_000m, UsedBudget = 85_000_000m, MaxRedemptions = 60, UsedRedemptions = 10, ValidFrom = now.AddDays(-30), ValidTo = now.AddDays(150) }
        };
        foreach (var pr in promos)
            if (!await db.MasterPromotions.AnyAsync(x => x.OrgId == orgId && x.PromoCode == pr.PromoCode))
                db.MasterPromotions.Add(pr);

        // 9. MasterWarehouses (5 Warehouses)
        var warehouses = new[]
        {
            new MasterWarehouse { OrgId = orgId, WarehouseCode = "WH-GIANKHAU", WarehouseName = "Kho Nhà máy KCN Gián Khẩu", WarehouseType = "CentralFactory", DealerCode = "VN001", Province = "Ninh Bình", Address = "KCN Gián Khẩu, Gia Viễn, Ninh Bình", CapacityUnits = 1500, ManagerName = "Nguyễn Văn Tùng", ManagerPhone = "0903221100" },
            new MasterWarehouse { OrgId = orgId, WarehouseCode = "WH-HN-TT", WarehouseName = "Kho Trung tâm Hà Nội (Đông Đô)", WarehouseType = "RegionalHub", DealerCode = "VN001", Province = "Hà Nội", Address = "Km12 QL32, Bắc Từ Liêm, Hà Nội", CapacityUnits = 240, ManagerName = "Lê Hoàng Anh", ManagerPhone = "0912334411" },
            new MasterWarehouse { OrgId = orgId, WarehouseCode = "WH-HP-PORT", WarehouseName = "Kho Cảng Hải Phòng (Lê Chân)", WarehouseType = "PortYard", DealerCode = "VN004", Province = "Hải Phòng", Address = "742 Nguyễn Văn Linh, Hải Phòng", CapacityUnits = 450, ManagerName = "Phạm Đức Anh", ManagerPhone = "0904556677" },
            new MasterWarehouse { OrgId = orgId, WarehouseCode = "WH-HCM-TD", WarehouseName = "Kho Hub Miền Nam (Thủ Đức)", WarehouseType = "RegionalHub", DealerCode = "OMNI-HCM", Province = "TP.HCM", Address = "Khu Công nghệ cao, TP Thủ Đức", CapacityUnits = 380, ManagerName = "Trần Bảo Châu", ManagerPhone = "0908112233" },
            new MasterWarehouse { OrgId = orgId, WarehouseCode = "WH-SR-CG", WarehouseName = "Bãi xe Showroom Cầu Giấy", WarehouseType = "ShowroomLot", DealerCode = "VN002", Province = "Hà Nội", Address = "99 Phạm Văn Đồng, Hà Nội", CapacityUnits = 45, ManagerName = "Nguyễn Đức Mạnh", ManagerPhone = "0901112203" }
        };
        foreach (var w in warehouses)
            if (!await db.MasterWarehouses.AnyAsync(x => x.OrgId == orgId && x.WarehouseCode == w.WarehouseCode))
                db.MasterWarehouses.Add(w);

        // 10. MasterTransporters (5 Logistics / 3PL Partners)
        var transporters = new[]
        {
            new MasterTransporter { OrgId = orgId, TransporterCode = "TR-NAMTRUNG", TransporterName = "Đội xe Lồng Vận tải Nam Trung", ServiceType = "CarCarrier", TaxCode = "0105566778", ContactPerson = "Trần Văn Bình", Phone = "0912888999", DefaultPlateNos = "29C-888.99, 29H-441.20", BaseFeePerKm = 32_000m, SlaHoursIntraCity = 8, SlaHoursInterProvince = 36 },
            new MasterTransporter { OrgId = orgId, TransporterCode = "TR-VIETLOG", TransporterName = "Logistics Ô tô Miền Bắc (3PL)", ServiceType = "ThirdParty3PL", TaxCode = "0106677889", ContactPerson = "Hoàng Minh Đức", Phone = "0988776655", DefaultPlateNos = "29C-773.11, 29H-892.15", BaseFeePerKm = 29_000m, SlaHoursIntraCity = 12, SlaHoursInterProvince = 48 },
            new MasterTransporter { OrgId = orgId, TransporterCode = "TR-NAMBO", TransporterName = "Vận tải Chuyên dùng Nam Bộ", ServiceType = "CarCarrier", TaxCode = "0304455667", ContactPerson = "Võ Thanh Sơn", Phone = "0909332211", DefaultPlateNos = "51D-441.01, 51C-882.12", BaseFeePerKm = 30_000m, SlaHoursIntraCity = 10, SlaHoursInterProvince = 42 },
            new MasterTransporter { OrgId = orgId, TransporterCode = "TR-FLATBED", TransporterName = "Cứu hộ Sàn trượt Giao tận nhà VIP", ServiceType = "Flatbed", TaxCode = "0107788990", ContactPerson = "Đặng Quốc Bảo", Phone = "0977119988", DefaultPlateNos = "30L-331.88", BaseFeePerKm = 42_000m, SlaHoursIntraCity = 4, SlaHoursInterProvince = 24 },
            new MasterTransporter { OrgId = orgId, TransporterCode = "TR-SELFPICK", TransporterName = "Khách hàng Tự nhận tại Showroom", ServiceType = "SelfPickup", ContactPerson = "Bộ phận Giao xe 3S", Phone = "1900-6688", DefaultPlateNos = "N/A", BaseFeePerKm = 0m, SlaHoursIntraCity = 2, SlaHoursInterProvince = 2 }
        };
        foreach (var t in transporters)
            if (!await db.MasterTransporters.AnyAsync(x => x.OrgId == orgId && x.TransporterCode == t.TransporterCode))
                db.MasterTransporters.Add(t);

        // 11. MasterBankPartners (6 Bank Partners)
        var banks = new[]
        {
            new MasterBankPartner { OrgId = orgId, BankCode = "TCB", BankName = "Techcombank Auto", MaxLtvPercent = 85m, MaxTenorMonths = 96, PreferentialRate = 7.9m, SlaApprovalDays = 1, ContactRmName = "Nguyễn Lan Anh", ContactRmPhone = "0904111222" },
            new MasterBankPartner { OrgId = orgId, BankCode = "VCB", BankName = "Vietcombank", MaxLtvPercent = 80m, MaxTenorMonths = 84, PreferentialRate = 7.5m, SlaApprovalDays = 2, ContactRmName = "Trần Quang Minh", ContactRmPhone = "0904222333" },
            new MasterBankPartner { OrgId = orgId, BankCode = "VPB", BankName = "VPBank Auto", MaxLtvPercent = 85m, MaxTenorMonths = 96, PreferentialRate = 8.4m, SlaApprovalDays = 1, ContactRmName = "Lê Hoài Nam", ContactRmPhone = "0904333444" },
            new MasterBankPartner { OrgId = orgId, BankCode = "BIDV", BankName = "BIDV", MaxLtvPercent = 80m, MaxTenorMonths = 84, PreferentialRate = 7.6m, SlaApprovalDays = 2, ContactRmName = "Phạm Thu Trang", ContactRmPhone = "0904444555" },
            new MasterBankPartner { OrgId = orgId, BankCode = "VIB", BankName = "VIB Auto", MaxLtvPercent = 80m, MaxTenorMonths = 96, PreferentialRate = 8.1m, SlaApprovalDays = 1, ContactRmName = "Vũ Hoàng Long", ContactRmPhone = "0904555666" },
            new MasterBankPartner { OrgId = orgId, BankCode = "TPB", BankName = "TPBank Auto", MaxLtvPercent = 80m, MaxTenorMonths = 84, PreferentialRate = 8.0m, SlaApprovalDays = 1, ContactRmName = "Đỗ Hải Yến", ContactRmPhone = "0904666777" }
        };
        foreach (var b in banks)
            if (!await db.MasterBankPartners.AnyAsync(x => x.OrgId == orgId && x.BankCode == b.BankCode))
                db.MasterBankPartners.Add(b);

        // 12. MasterPaymentMethods (6 Payment Methods)
        var payMethods = new[]
        {
            new MasterPaymentMethod { OrgId = orgId, MethodCode = "BankTransfer", MethodName = "Chuyển khoản Ngân hàng (24/7)", MethodType = "BankTransfer", BankAccountNo = "19036888999001", BankName = "Techcombank CN Đông Đô", GatewayFeePercent = 0m, AutoVerifyEnabled = false },
            new MasterPaymentMethod { OrgId = orgId, MethodCode = "VietQR", MethodName = "VietQR Napas 247 (Động theo Hợp đồng)", MethodType = "VietQR", BankAccountNo = "19036888999001", BankName = "Techcombank CN Đông Đô", GatewayFeePercent = 0m, AutoVerifyEnabled = true },
            new MasterPaymentMethod { OrgId = orgId, MethodCode = "MiniPay", MethodName = "Cổng Thanh toán MiniPay (Webhook HMAC)", MethodType = "MiniPay", BankAccountNo = "1029988776", BankName = "Vietcombank SGD", GatewayFeePercent = 0.25m, AutoVerifyEnabled = true },
            new MasterPaymentMethod { OrgId = orgId, MethodCode = "BankLoan", MethodName = "Ngân hàng Giải ngân Cho vay Trả góp", MethodType = "BankDisbursement", BankAccountNo = "19036888999002", BankName = "Techcombank Escrow", GatewayFeePercent = 0m, AutoVerifyEnabled = false },
            new MasterPaymentMethod { OrgId = orgId, MethodCode = "Cash", MethodName = "Tiền mặt tại Quầy Thủ quỹ (< 20tr)", MethodType = "Cash", GatewayFeePercent = 0m, AutoVerifyEnabled = false },
            new MasterPaymentMethod { OrgId = orgId, MethodCode = "Escrow_Sàn", MethodName = "Đối soát Ký quỹ Sàn TikTok / Shopee", MethodType = "MarketplaceEscrow", GatewayFeePercent = 1.5m, AutoVerifyEnabled = true }
        };
        foreach (var pm in payMethods)
            if (!await db.MasterPaymentMethods.AnyAsync(x => x.OrgId == orgId && x.MethodCode == pm.MethodCode))
                db.MasterPaymentMethods.Add(pm);

        // 13. MasterInvoiceSeries (3 TT78 Invoice Series)
        var invSeries = new[]
        {
            new MasterInvoiceSeries { OrgId = orgId, TemplateCode = "1", SeriesCode = "C26TAA", StartNumber = 1, CurrentNumber = 110, EndNumber = 999999, DefaultTaxRate = 10m, TvanProvider = "Hilo", IsDefault = true },
            new MasterInvoiceSeries { OrgId = orgId, TemplateCode = "1", SeriesCode = "C26TAB", StartNumber = 1, CurrentNumber = 25, EndNumber = 999999, DefaultTaxRate = 8m, TvanProvider = "Hilo", IsDefault = false },
            new MasterInvoiceSeries { OrgId = orgId, TemplateCode = "1", SeriesCode = "K26TQL", StartNumber = 1, CurrentNumber = 18, EndNumber = 500000, DefaultTaxRate = 10m, TvanProvider = "QinvoiceLite", IsDefault = false }
        };
        foreach (var s in invSeries)
            if (!await db.MasterInvoiceSeries.AnyAsync(x => x.OrgId == orgId && x.SeriesCode == s.SeriesCode))
                db.MasterInvoiceSeries.Add(s);

        await db.SaveChangesAsync();
    }

    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        var orgId = TenantContext.DefaultOrgId;
        var now = DateTime.Now;

        // 1. Backfill 20 Hợp đồng bán hàng (Automotive Dealership + B2B Fleet & Omnichannel) idempotent theo Code
        var seedOrders = new[]
        {
            new SalesOrder { OrgId = orgId, Code = "SO2603010001", CustomerName = "Công ty CP Vận tải An Phát", Phone = "0988123456", Vin = "KMHE281BBSA129841", Model = "Santa Fe 2.5 HTRAC", DealerCode = "VN001", Channel = "B2B_Fleet", SalesConsultant = "Đặng Minh Khôi", ContractNo = "HDMB26030101", QuotationNo = "BG26030113", ListPrice = 1350000000m, Discount = 30000000m, NetPrice = 1320000000m, Paid = 1320000000m, Status = SalesStatus.Paid, CreatedAt = now.AddDays(-5), SignedAt = now.AddDays(-5) },
            new SalesOrder { OrgId = orgId, Code = "SO2602150002", CustomerName = "Nguyễn Văn Hùng", Phone = "0912345678", Vin = "KMHE281BBSA987654", Model = "Tucson 2.0 AT", DealerCode = "VN002", Channel = "Showroom", SalesConsultant = "Nguyễn Đức Mạnh", ContractNo = "HDMB26021502", ListPrice = 950000000m, Discount = 10000000m, NetPrice = 940000000m, Paid = 940000000m, Status = SalesStatus.Delivered, CreatedAt = now.AddDays(-15), SignedAt = now.AddDays(-15), DeliveredAt = now.AddDays(-10) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200003", CustomerName = "Lê Thị Mai", Phone = "0909876543", Vin = "KMHE281BBSA334455", Model = "Creta 1.5 Cao Cấp", DealerCode = "VN001", Channel = "Showroom", SalesConsultant = "Phạm Văn Hải", ContractNo = "HDMB26032003", QuotationNo = "BG26030103", ListPrice = 740000000m, Discount = 20000000m, NetPrice = 720000000m, Paid = 50000000m, Status = SalesStatus.Deposited, CreatedAt = now.AddDays(-2), SignedAt = now.AddDays(-2) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200004", CustomerName = "Trần Minh Quân", Phone = "0904123789", Vin = "KMHJ3815BPU019922", Model = "Tucson 2.0 Đặc Biệt", DealerCode = "VN001", Channel = "Showroom", SalesConsultant = "Phạm Văn Hải", ContractNo = "HDMB26032004", QuotationNo = "BG26030101", ListPrice = 939000000m, Discount = 25000000m, NetPrice = 914000000m, Paid = 100000000m, Status = SalesStatus.Deposited, CreatedAt = now.AddDays(-3), SignedAt = now.AddDays(-3) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200005", CustomerName = "Phạm Ngọc Long", Phone = "0977112299", Vin = "KMHC741ABRU048102", Model = "Accent 1.5 AT Cao Cấp", DealerCode = "VN001", Channel = "Website", SalesConsultant = "Lê Thu Thảo", ContractNo = "HDMB26032005", QuotationNo = "BG26030106", VatRate = 8m, ListPrice = 569000000m, Discount = 15000000m, NetPrice = 554000000m, Paid = 554000000m, Status = SalesStatus.Delivered, CreatedAt = now.AddDays(-12), SignedAt = now.AddDays(-12), DeliveredAt = now.AddDays(-7) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200006", CustomerName = "Công ty TNHH Công nghệ Xanh", Phone = "0913889977", Vin = "KMHKN81AFPU089215", Model = "IONIQ 5 Prestige", DealerCode = "VN001", Channel = "B2B_Fleet", SalesConsultant = "Đặng Minh Khôi", ContractNo = "HDMB26032006", ListPrice = 1450000000m, Discount = 40000000m, NetPrice = 1410000000m, Paid = 200000000m, Status = SalesStatus.Deposited, CreatedAt = now.AddDays(-4), SignedAt = now.AddDays(-4) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200007", CustomerName = "Vũ Hoàng Anh", Phone = "0936114477", Vin = "KMHS3811DRU771002", Model = "Santa Fe Hybrid", DealerCode = "VN002", Channel = "Showroom", SalesConsultant = "Nguyễn Đức Mạnh", ContractNo = "HDMB26032007", QuotationNo = "BG26030104", ListPrice = 1369000000m, Discount = 20000000m, NetPrice = 1349000000m, Paid = 1349000000m, Status = SalesStatus.Paid, CreatedAt = now.AddDays(-6), SignedAt = now.AddDays(-6) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200008", CustomerName = "Đặng Thị Hồng Nhung", Phone = "0908556622", Vin = "KMHC851DFPU009811", Model = "Creta 1.5 Đặc Biệt", DealerCode = "VN001", Channel = "Showroom", SalesConsultant = "Trần Bảo Ngọc", ListPrice = 699000000m, Discount = 15000000m, NetPrice = 684000000m, Paid = 0m, Status = SalesStatus.Draft, CreatedAt = now.AddDays(-1) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200009", CustomerName = "Bùi Quốc Khánh", Phone = "0983990011", Vin = "KMHJ2813BPU882100", Model = "Tucson 1.6 Turbo", DealerCode = "VN001", Channel = "Showroom", SalesConsultant = "Phạm Văn Hải", ListPrice = 1019000000m, Discount = 30000000m, NetPrice = 989000000m, Paid = 989000000m, Status = SalesStatus.Delivered, CreatedAt = now.AddDays(-18), SignedAt = now.AddDays(-18), DeliveredAt = now.AddDays(-11) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200010", CustomerName = "Nguyễn Thị Thanh Tâm", Phone = "0919443322", Vin = "KMHC741ABRU099311", Model = "Accent 1.5 AT", DealerCode = "VN002", Channel = "Showroom", SalesConsultant = "Vũ Quang Huy", VatRate = 8m, ListPrice = 529000000m, Discount = 12000000m, NetPrice = 517000000m, Paid = 30000000m, Status = SalesStatus.Deposited, CreatedAt = now.AddDays(-2), SignedAt = now.AddDays(-2) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200011", CustomerName = "Hoàng Đức Thịnh", Phone = "0902778899", Vin = "KMHS281ABRU661209", Model = "Santa Fe Exclusive", DealerCode = "VN001", Channel = "Showroom", SalesConsultant = "Lê Thu Thảo", ListPrice = 1069000000m, Discount = 20000000m, NetPrice = 1049000000m, Paid = 1049000000m, Status = SalesStatus.Delivered, CreatedAt = now.AddDays(-20), SignedAt = now.AddDays(-20), DeliveredAt = now.AddDays(-14) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200012", CustomerName = "Tạ Minh Phương", Phone = "0945667788", Vin = null, Model = "IONIQ 5 Exclusive", DealerCode = "VN001", Channel = "Showroom", SalesConsultant = "Phạm Văn Hải", ListPrice = 1300000000m, Discount = 25000000m, NetPrice = 1275000000m, Paid = 100000000m, Status = SalesStatus.Deposited, CreatedAt = now.AddDays(-3), SignedAt = now.AddDays(-3) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200013", CustomerName = "Lý Văn Sơn", Phone = "0978445511", Vin = "KMHC851DFPU332018", Model = "Creta 1.5 Tiêu Chuẩn", DealerCode = "VN002", Channel = "Showroom", SalesConsultant = "Nguyễn Đức Mạnh", ListPrice = 640000000m, Discount = 18000000m, NetPrice = 622000000m, Paid = 622000000m, Status = SalesStatus.Paid, CreatedAt = now.AddDays(-5), SignedAt = now.AddDays(-5) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200014", CustomerName = "Đỗ Quang Huy", Phone = "0915334499", Vin = null, Model = "Accent 1.5 MT", DealerCode = "VN001", Channel = "Showroom", SalesConsultant = "Trần Bảo Ngọc", VatRate = 8m, ListPrice = 439000000m, Discount = 10000000m, NetPrice = 429000000m, Paid = 0m, Status = SalesStatus.Draft, CreatedAt = now.AddHours(-16) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200015", CustomerName = "Ngô Bảo Trâm", Phone = "0906228833", Vin = "KMHKN81AFPU091204", Model = "IONIQ 5 Prestige", DealerCode = "VN002", Channel = "Website", SalesConsultant = "Nguyễn Đức Mạnh", QuotationNo = "BG26030107", ListPrice = 1450000000m, Discount = 35000000m, NetPrice = 1415000000m, Paid = 1415000000m, Status = SalesStatus.Delivered, CreatedAt = now.AddDays(-9), SignedAt = now.AddDays(-9), DeliveredAt = now.AddDays(-4) },
            new SalesOrder { OrgId = orgId, Code = "SO2603200016", CustomerName = "Trương Văn Lộc", Phone = "0933119988", Vin = null, Model = "Tucson 2.0 AT", DealerCode = "VN001", Channel = "Showroom", SalesConsultant = "Trần Bảo Ngọc", ListPrice = 845000000m, Discount = 15000000m, NetPrice = 830000000m, Paid = 0m, Status = SalesStatus.Cancelled, CancelReason = "Khách đổi sang dòng xe 7 chỗ", CreatedAt = now.AddDays(-8), CancelledAt = now.AddDays(-7) },
            new SalesOrder { OrgId = orgId, Code = "SO2603250017", CustomerName = "Công ty CP Dịch vụ Du lịch Phương Nam", Phone = "02838229900", Vin = "KMHCUS20DRU441001", Model = "Custin 2.0T Cao Cấp (Lô B2B)", DealerCode = "VN003", Channel = "B2B_Fleet", SalesConsultant = "Đặng Minh Khôi", ListPrice = 999000000m, Discount = 35000000m, NetPrice = 964000000m, Paid = 964000000m, Status = SalesStatus.Delivered, CreatedAt = now.AddDays(-11), SignedAt = now.AddDays(-11), DeliveredAt = now.AddDays(-5) },
            new SalesOrder { OrgId = orgId, Code = "SO2603250018", CustomerName = "Nguyễn Hoàng Minh (Đơn Omnichannel Web)", Phone = "0909334455", Vin = "KMHPAL22DRU882112", Model = "Palisade 2.2D Exclusive", DealerCode = "OMNI-HCM", Channel = "Website", SalesConsultant = "Trần Bảo Châu", ListPrice = 1469000000m, Discount = 30000000m, NetPrice = 1439000000m, Paid = 1439000000m, Status = SalesStatus.Paid, CreatedAt = now.AddDays(-3), SignedAt = now.AddDays(-3) },
            new SalesOrder { OrgId = orgId, Code = "SO2603250019", CustomerName = "Công ty TNHH Thương mại & Kho vận Bắc Việt", Phone = "02437788990", Vin = "KMHSTG15DRU550901", Model = "Stargazer X 1.5 Cao Cấp", DealerCode = "VN004", Channel = "B2B_Fleet", SalesConsultant = "Đặng Minh Khôi", ListPrice = 599000000m, Discount = 19000000m, NetPrice = 580000000m, Paid = 100000000m, Status = SalesStatus.Deposited, CreatedAt = now.AddDays(-2), SignedAt = now.AddDays(-2) },
            new SalesOrder { OrgId = orgId, Code = "SO2603250020", CustomerName = "Lê Vũ Thành Đạt (Đơn TikTok Shop)", Phone = "0917665544", Vin = "KMHELA16DRU331088", Model = "Elantra 1.6 Turbo N-Line", DealerCode = "OMNI-HN", Channel = "TikTok", SalesConsultant = "Nguyễn Thu Hà", ListPrice = 799000000m, Discount = 20000000m, NetPrice = 779000000m, Paid = 779000000m, Status = SalesStatus.Delivered, CreatedAt = now.AddDays(-7), SignedAt = now.AddDays(-7), DeliveredAt = now.AddDays(-2) }
        };
        foreach (var o in seedOrders)
        {
            if (!await db.Orders.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId && x.Code == o.Code))
                db.Orders.Add(o);
        }
        await db.SaveChangesAsync();

        var allOrders = await db.Orders.IgnoreQueryFilters()
            .Where(o => o.OrgId == orgId)
            .ToDictionaryAsync(o => o.Code, StringComparer.OrdinalIgnoreCase);

        // 2. Backfill Phiếu thu cọc & thanh toán (idempotent theo RefNo)
        var paySpecs = new (string OrderCode, string Kind, string Method, decimal Amount, string RefNo, int DaysAgo)[]
        {
            ("SO2603010001", "Deposit", "BankTransfer", 200000000m, "DEP-SF-001", 5),
            ("SO2603010001", "Payment", "BankTransfer", 1120000000m, "PAY-SF-001", 4),
            ("SO2602150002", "Payment", "BankTransfer", 940000000m, "PAY-TU-002", 12),
            ("SO2603200003", "Deposit", "VietQR", 50000000m, "DEP-CR-003", 2),
            ("SO2603200004", "Deposit", "VietQR", 100000000m, "DEP-TU-004", 3),
            ("SO2603200005", "Deposit", "MiniPay", 50000000m, "DEP-AC-005", 12),
            ("SO2603200005", "Payment", "BankLoan", 504000000m, "PAY-AC-005", 9),
            ("SO2603200006", "Deposit", "BankTransfer", 200000000m, "DEP-IQ-006", 4),
            ("SO2603200007", "Deposit", "VietQR", 150000000m, "DEP-SFH-007", 6),
            ("SO2603200007", "Payment", "BankTransfer", 1199000000m, "PAY-SFH-007", 5),
            ("SO2603200009", "Payment", "BankTransfer", 989000000m, "PAY-TUT-009", 14),
            ("SO2603200010", "Deposit", "Cash", 30000000m, "DEP-AC-010", 2),
            ("SO2603200011", "Payment", "BankLoan", 1049000000m, "PAY-SFE-011", 16),
            ("SO2603200012", "Deposit", "VietQR", 100000000m, "DEP-IQE-012", 3),
            ("SO2603200013", "Payment", "BankTransfer", 622000000m, "PAY-CRS-013", 4),
            ("SO2603200015", "Deposit", "MiniPay", 200000000m, "DEP-IQP-015", 9),
            ("SO2603200015", "Payment", "BankTransfer", 1215000000m, "PAY-IQP-015", 6),
            ("SO2603250017", "Payment", "BankTransfer", 964000000m, "PAY-B2B-017", 8),
            ("SO2603250018", "Payment", "MiniPay", 1439000000m, "PAY-OMNI-018", 2),
            ("SO2603250019", "Deposit", "BankTransfer", 100000000m, "DEP-B2B-019", 2),
            ("SO2603250020", "Payment", "MiniPay", 779000000m, "PAY-OMNI-020", 5)
        };
        foreach (var ps in paySpecs)
        {
            if (!await db.Payments.IgnoreQueryFilters().AnyAsync(p => p.OrgId == orgId && p.RefNo == ps.RefNo)
                && allOrders.TryGetValue(ps.OrderCode, out var ord))
            {
                db.Payments.Add(new Payment { OrgId = orgId, OrderId = ord.Id, Kind = ps.Kind, MethodCode = ps.Method, Amount = ps.Amount, RefNo = ps.RefNo, VerificationStatus = "Verified", At = now.AddDays(-ps.DaysAgo) });
            }
        }
        await db.SaveChangesAsync();

        // 3. Backfill 18 Lệnh giao xe xuất kho
        var doSpecs = new (string DoNo, string OrderCode, string RecName, string RecPhone, string Addr, string Trans, string Plate, DeliveryOrderStatus Status, string? Remark, string? Handover)[]
        {
            ("DO2603010001", "SO2603010001", "Trần Văn An (Tài xế nhận xe)", "0912888999", "Kho vận KCN Gián Khẩu, Ninh Bình", "Đội xe Vận tải Nam Trung", "29C-888.99", DeliveryOrderStatus.Approved, "Xe đã kiểm tra PDI đạt tiêu chuẩn xuất kho", null),
            ("DO2602150002", "SO2602150002", "Nguyễn Văn Hùng", "0912345678", "Đại lý Cầu Giấy, Hà Nội", "Xe chuyên dùng ĐL", "30H-123.45", DeliveryOrderStatus.Delivered, null, "Đã bàn giao xe kèm 2 chìa smartkey và sổ bảo hành."),
            ("DO2603200003", "SO2603200007", "Vũ Hoàng Anh", "0936114477", "Showroom Phạm Văn Đồng, Bắc Từ Liêm, Hà Nội", "Xe lồng Miền Bắc", "29H-441.20", DeliveryOrderStatus.Pending, "Chờ duyệt xuất kho giao xe cuối tuần", null),
            ("DO2603200004", "SO2603200005", "Phạm Ngọc Long", "0977112299", "Đại lý Đông Đô, Cầu Giấy, Hà Nội", "Giao trực tiếp tại Showroom", "30K-552.10", DeliveryOrderStatus.Delivered, null, "Khách nhận xe hài lòng, đủ bộ đồ nghề."),
            ("DO2603200005", "SO2603200013", "Lý Văn Sơn", "0978445511", "Showroom Giải Phóng, Hoàng Mai, Hà Nội", "Đội vận tải trung tâm", "29C-773.11", DeliveryOrderStatus.Approved, "Đã hoàn tất hồ sơ xuất xưởng", null),
            ("DO2603250006", "SO2603200009", "Bùi Quốc Khánh", "0983990011", "Showroom Long Biên, Hà Nội", "Giao trực tiếp", "30K-882.10", DeliveryOrderStatus.Delivered, null, "Bàn giao xe Tucson Turbo + tem bảo hành QR."),
            ("DO2603250007", "SO2603200011", "Hoàng Đức Thịnh", "0902778899", "Đại lý Thanh Xuân, Hà Nội", "Đội xe giao nhận HN", "29A-661.09", DeliveryOrderStatus.Delivered, null, "Hoàn tất thủ tục đăng kiểm và giao chìa."),
            ("DO2603250008", "SO2603200015", "Ngô Bảo Trâm", "0906228833", "Quận 7, TP.HCM", "Giao tận nhà Omnichannel", "51K-912.04", DeliveryOrderStatus.Delivered, "Giao xe điện kèm bộ sạc di động 7.4kW", "Khách đã ký biên bản nghiệm thu pin 100%."),
            ("DO2603250009", "SO2603250017", "Đội xe Du lịch Phương Nam", "02838229900", "Khu chế xuất Tân Thuận, Quận 7, TP.HCM", "Vận tải Nam Bộ", "51D-441.01", DeliveryOrderStatus.Delivered, "Bàn giao lô B2B du lịch", "Đã bàn giao hóa đơn GTGT và hồ sơ đăng ký."),
            ("DO2603250010", "SO2603250018", "Nguyễn Hoàng Minh", "0909334455", "Thảo Điền, TP Thủ Đức, TP.HCM", "Giao nhanh Omnichannel HCM", "51C-882.12", DeliveryOrderStatus.Approved, "Đơn Web đã thanh toán 100%, chuẩn bị giao tận nơi", null),
            ("DO2603250011", "SO2603250020", "Lê Vũ Thành Đạt", "0917665544", "Tây Hồ, Hà Nội", "Giao nhanh Omnichannel HN", "30L-331.88", DeliveryOrderStatus.Delivered, "Đơn đặt online TikTok Shop", "Bàn giao thành công đúng khung giờ hẹn."),
            ("DO2603250012", "SO2603200003", "Lê Thị Mai", "0909876543", "Showroom Cầu Giấy, Hà Nội", "Giao tại đại lý", "30K-334.55", DeliveryOrderStatus.Pending, "Chờ khách hoàn tất giải ngân ngân hàng", null),
            ("DO2603250013", "SO2603200004", "Trần Minh Quân", "0904123789", "Đại lý Đông Đô, Hà Nội", "Giao tại đại lý", "29C-199.22", DeliveryOrderStatus.Pending, "Đang hoàn thiện dán phim cách nhiệt", null),
            ("DO2603250014", "SO2603200006", "Công ty TNHH Công nghệ Xanh", "0913889977", "KCN Hòa Lạc, Thạch Thất, Hà Nội", "Đội xe chuyên dụng EV", "29H-892.15", DeliveryOrderStatus.Approved, "Đơn B2B doanh nghiệp xanh, đã kiểm tra trạm sạc", null),
            ("DO2603250015", "SO2603200010", "Nguyễn Thị Thanh Tâm", "0919443322", "Showroom Hải Phòng", "Xe lồng Tuyến 5B", "15C-099.31", DeliveryOrderStatus.Pending, "Chờ điều phối xe lồng từ kho Ninh Bình", null),
            ("DO2603250016", "SO2603200012", "Tạ Minh Phương", "0945667788", "Showroom Cầu Giấy, Hà Nội", "Đội xe trung tâm", "30K-512.00", DeliveryOrderStatus.Pending, "Chờ gán số khung lô nhập tháng mới", null),
            ("DO2603250017", "SO2603250019", "Kho vận Bắc Việt", "02437788990", "KCN VSIP Bắc Ninh", "Vận tải Bắc Việt", "99C-550.90", DeliveryOrderStatus.Approved, "Đơn B2B fleet đã duyệt xuất kho trước", null),
            ("DO2603250018", "SO2603200016", "Trương Văn Lộc", "0933119988", "Hà Nội", "Giao tại đại lý", "30A-000.16", DeliveryOrderStatus.Cancelled, "Hủy lệnh do khách hủy hợp đồng đặt xe", null)
        };
        foreach (var ds in doSpecs)
        {
            if (!await db.DeliveryOrders.IgnoreQueryFilters().AnyAsync(d => d.OrgId == orgId && d.DeliveryOrderNo == ds.DoNo)
                && allOrders.TryGetValue(ds.OrderCode, out var ord))
            {
                db.DeliveryOrders.Add(new DeliveryOrder
                {
                    OrgId = orgId, DeliveryOrderNo = ds.DoNo, OrderId = ord.Id, OrderCode = ord.Code,
                    DealerCode = ord.DealerCode, CustomerName = ord.CustomerName, Phone = ord.Phone,
                    Vin = ord.Vin, Model = ord.Model, RecipientName = ds.RecName, RecipientPhone = ds.RecPhone,
                    DeliveryAddress = ds.Addr, TransporterName = ds.Trans, PlateNo = ds.Plate,
                    PdiPassed = true, OdoKm = ds.Status == DeliveryOrderStatus.Delivered ? 12 : 5, KeyCount = 2,
                    DeliveryExpectedDate = now.AddDays(1), Status = ds.Status,
                    Remark = ds.Remark, HandoverNote = ds.Handover,
                    CreatedAt = now.AddDays(-3),
                    ApprovedAt = ds.Status is DeliveryOrderStatus.Approved or DeliveryOrderStatus.Delivered ? now.AddDays(-2) : null,
                    DeliveredAt = ds.Status == DeliveryOrderStatus.Delivered ? (ord.DeliveredAt ?? now.AddDays(-1)) : null,
                    CancelledAt = ds.Status == DeliveryOrderStatus.Cancelled ? now.AddDays(-1) : null
                });
            }
        }
        await db.SaveChangesAsync();

        // 4. Backfill 18 Đơn đặt hàng xe Đại lý
        var dealerSpecs = new (string OrderNo, string DealerCode, string DealerName, DealerOrderType Type, string Month, string Policy, DealerOrderStatus Status, string Remark, string? Reject, int DaysAgo, (string Model, string Spec, string Color, int Req, int App, decimal Price)[] Items)[]
        {
            ("ORD2603010001", "VN001", "Hyundai Đông Đô", DealerOrderType.Plan, "2026-03", "CSC", DealerOrderStatus.Approved2, "Đơn đặt xe kế hoạch tháng 3 - Miền Bắc", null, 10,
                [("Santa Fe 2.5 HTRAC", "SF25-PRE", "Trắng", 5, 5, 1350000000m), ("Tucson 2.0 AT", "TU20-STD", "Đen", 3, 3, 900000000m)]),
            ("ORD2603150002", "VN002", "Hyundai Nam Trung", DealerOrderType.Unplan, "2026-03", "STANDARD", DealerOrderStatus.Pending, "Đơn đặt bổ sung xe Creta lái thử", null, 1,
                [("Creta 1.5 Cao Cấp", "CR15-PRE", "Đỏ", 2, 0, 740000000m)]),
            ("ORD2603180003", "VN001", "Hyundai Đông Đô", DealerOrderType.Plan, "2026-04", "CSC", DealerOrderStatus.Approved1, "Kế hoạch phân bổ Accent & IONIQ 5", null, 4,
                [("Accent 1.5 AT Cao Cấp", "AC15-PRE", "Trắng", 4, 4, 569000000m), ("IONIQ 5 Prestige", "IQ5-PRE", "Xám Titan", 2, 2, 1327000000m)]),
            ("ORD2603220004", "VN003", "Hyundai Giải Phóng", DealerOrderType.Unplan, "2026-04", "STANDARD", DealerOrderStatus.Pending, "Bổ sung Tucson giao lô doanh nghiệp", null, 1,
                [("Tucson 2.0 Đặc Biệt", "TUC-SPE", "Bạc", 4, 0, 939000000m)]),
            ("ORD2603250005", "VN004", "Hyundai Hải Phòng", DealerOrderType.Plan, "2026-04", "CSC", DealerOrderStatus.Approved2, "Đơn kế hoạch cảng Hải Phòng tháng 4", null, 7,
                [("Accent 1.5 AT", "AC15-AT", "Trắng", 6, 6, 529000000m), ("Creta 1.5 Đặc Biệt", "CR15-SPE", "Đen", 4, 4, 699000000m)]),
            ("ORD2603250006", "VN005", "Hyundai Bình Dương", DealerOrderType.Plan, "2026-04", "CSC", DealerOrderStatus.Approved1, "Phân bổ xe gia đình 7 chỗ khu vực Đông Nam Bộ", null, 5,
                [("Custin 2.0T Cao Cấp", "CUS-PRE", "Xám", 3, 3, 999000000m), ("Stargazer X 1.5", "STG-PRE", "Trắng", 5, 5, 599000000m)]),
            ("ORD2603250007", "VN006", "Hyundai Đà Nẵng", DealerOrderType.Unplan, "2026-04", "STANDARD", DealerOrderStatus.Approved2, "Bổ sung xe phục vụ du lịch miền Trung", null, 6,
                [("Palisade 2.2D Exclusive", "PAL-EXC", "Đen", 2, 2, 1469000000m)]),
            ("ORD2603250008", "VN007", "Hyundai Cần Thơ", DealerOrderType.Plan, "2026-04", "CSC", DealerOrderStatus.Pending, "Kế hoạch bán hàng Đồng bằng Sông Cửu Long", null, 2,
                [("Grand i10 1.2 AT", "I10-AT", "Đỏ", 5, 0, 455000000m), ("Accent 1.5 MT", "AC15-MT", "Bạc", 3, 0, 439000000m)]),
            ("ORD2603250009", "OMNI-HN", "Kênh Omnichannel Miền Bắc", DealerOrderType.Unplan, "2026-04", "OMNI-B2C", DealerOrderStatus.Approved2, "Kho dự trữ đơn đặt trực tuyến Website/TikTok", null, 8,
                [("IONIQ 5 Prestige", "IQ5-PRE", "Trắng", 3, 3, 1450000000m)]),
            ("ORD2603250010", "OMNI-HCM", "Kênh Omnichannel Miền Nam", DealerOrderType.Unplan, "2026-04", "OMNI-B2C", DealerOrderStatus.Approved1, "Đáp ứng đơn giao nhanh nội thành TP.HCM", null, 3,
                [("Elantra 1.6 Turbo N-Line", "ELA-N", "Xanh Dương", 2, 2, 799000000m), ("Venue 1.0 Turbo", "VEN-SPE", "Vàng Cát", 3, 3, 579000000m)]),
            ("ORD2603250011", "B2B-CORP", "Phòng Kinh doanh B2B Doanh nghiệp", DealerOrderType.Plan, "2026-04", "FLEET", DealerOrderStatus.Approved2, "Hợp đồng khung cung cấp xe công vụ & taxi điện", null, 9,
                [("IONIQ 5 Exclusive", "IQ5-EXC", "Trắng", 10, 10, 1300000000m)]),
            ("ORD2603250012", "VN008", "Hyundai Quảng Ninh", DealerOrderType.Plan, "2026-04", "CSC", DealerOrderStatus.Approved1, "Đặt xe tháng 4 khu vực Đông Bắc", null, 4,
                [("Santa Fe Hybrid", "SF-HEV", "Xanh Rừng", 2, 2, 1369000000m)]),
            ("ORD2603250013", "VN002", "Hyundai Nam Trung", DealerOrderType.Plan, "2026-04", "CSC", DealerOrderStatus.Approved2, "Đơn định kỳ tháng 4 showroom Nam Trung", null, 11,
                [("Tucson 1.6 Turbo", "TUC-TUR", "Đỏ", 3, 3, 1019000000m)]),
            ("ORD2603250014", "VN003", "Hyundai Giải Phóng", DealerOrderType.Plan, "2026-04", "CSC", DealerOrderStatus.Pending, "Đề xuất phân bổ dòng SUV cỡ nhỏ", null, 1,
                [("Venue 1.0 Turbo", "VEN-SPE", "Trắng", 4, 0, 579000000m)]),
            ("ORD2603250015", "VN004", "Hyundai Hải Phòng", DealerOrderType.Unplan, "2026-03", "STANDARD", DealerOrderStatus.Rejected, "Đặt vượt hạn mức tín dụng bảo lãnh tháng 3", "Vượt hạn mức công nợ đại lý chưa tất toán", 12,
                [("Palisade 2.2D Prestige", "PAL-PRE", "Đen", 3, 0, 1589000000m)]),
            ("ORD2603250016", "VN005", "Hyundai Bình Dương", DealerOrderType.Unplan, "2026-03", "STANDARD", DealerOrderStatus.Cancelled, "Đại lý hủy đổi cấu hình màu sắc", null, 10,
                [("Creta 1.5 Tiêu Chuẩn", "CR15-STD", "Bạc", 2, 0, 640000000m)]),
            ("ORD2603250017", "VN001", "Hyundai Đông Đô", DealerOrderType.Unplan, "2026-04", "STANDARD", DealerOrderStatus.Approved2, "Đơn giao gấp phục vụ sự kiện doanh nghiệp", null, 5,
                [("Custin 1.5T Đặc Biệt", "CUS-SPE", "Đen", 2, 2, 945000000m)]),
            ("ORD2603250018", "B2B-LOGI", "Khối Vận tải & Logistics B2B", DealerOrderType.Plan, "2026-04", "FLEET", DealerOrderStatus.Pending, "Đề xuất cấp xe trung chuyển nhân sự KCN", null, 1,
                [("Stargazer 1.5 Tiêu Chuẩn", "STG-STD", "Bạc", 6, 0, 489000000m)])
        };
        foreach (var d in dealerSpecs)
        {
            if (await db.DealerOrders.IgnoreQueryFilters().AnyAsync(o => o.OrgId == orgId && o.OrderNo == d.OrderNo)) continue;
            var ord = new DealerOrder
            {
                OrgId = orgId, OrderNo = d.OrderNo, DealerCode = d.DealerCode, DealerName = d.DealerName,
                OrderType = d.Type, OrderMonth = d.Month, SalesPolicyCode = d.Policy,
                Status = d.Status, TotalQuantity = d.Items.Sum(i => i.Req), TotalAmount = d.Items.Sum(i => i.Req * i.Price),
                Remark = d.Remark, RejectReason = d.Reject, CreatedAt = now.AddDays(-d.DaysAgo),
                Approved1At = d.Status is DealerOrderStatus.Approved1 or DealerOrderStatus.Approved2 ? now.AddDays(-Math.Max(0, d.DaysAgo - 1)) : null,
                Approved2At = d.Status == DealerOrderStatus.Approved2 ? now.AddDays(-Math.Max(0, d.DaysAgo - 2)) : null,
                CancelledAt = d.Status == DealerOrderStatus.Cancelled ? now.AddDays(-Math.Max(0, d.DaysAgo - 1)) : null,
                Items = d.Items.Select(i => new DealerOrderItem
                {
                    Model = i.Model, SpecCode = i.Spec, ColorCode = i.Color,
                    RequestedQuantity = i.Req, ApprovedQuantity = i.App,
                    UnitPrice = i.Price, TotalAmount = i.Req * i.Price
                }).ToList()
            };
            db.DealerOrders.Add(ord);
        }
        await db.SaveChangesAsync();

        // 5. Backfill 18 Khách hàng tiềm năng (Leads)
        var seedLeads = new[]
        {
            new SalesLead { OrgId = orgId, Code = "LD26030101", CustomerName = "Trần Minh Quân", Phone = "0904123789", Email = "quan.tm@gmail.com", InterestedModel = "Tucson 2.0 Đặc Biệt", DealerCode = "VN001", Source = "Showroom", SalesConsultant = "Phạm Văn Hải", Status = LeadStatus.Quoted, Note = "Đã lái thử bản Đặc biệt, quan tâm màu Trắng", FirstContactedAt = now.AddDays(-6), QualifiedAt = now.AddDays(-5), CreatedAt = now.AddDays(-6) },
            new SalesLead { OrgId = orgId, Code = "LD26030102", CustomerName = "Nguyễn Ngọc Bích", Phone = "0917223399", Email = "bich.nn@company.vn", InterestedModel = "Accent 1.5 AT", DealerCode = "VN001", Source = "Website", SalesConsultant = "Lê Thu Thảo", Status = LeadStatus.New, Note = "Đăng ký nhận báo giá trả góp 70%", CreatedAt = now.AddDays(-1) },
            new SalesLead { OrgId = orgId, Code = "LD26030103", CustomerName = "Lê Thị Mai", Phone = "0909876543", Email = "mai.le@vnpt.vn", InterestedModel = "Creta 1.5 Cao Cấp", DealerCode = "VN001", Source = "Hotline", SalesConsultant = "Phạm Văn Hải", Status = LeadStatus.Converted, Note = "Đã chốt hợp đồng SO2603200003", FirstContactedAt = now.AddDays(-7), QualifiedAt = now.AddDays(-6), CreatedAt = now.AddDays(-7) },
            new SalesLead { OrgId = orgId, Code = "LD26030104", CustomerName = "Vũ Hoàng Anh", Phone = "0936114477", Email = "anh.vh@techcorp.vn", InterestedModel = "Santa Fe Hybrid", DealerCode = "VN002", Source = "Showroom", SalesConsultant = "Nguyễn Đức Mạnh", Status = LeadStatus.Converted, Note = "Chuyển hợp đồng SO2603200007", FirstContactedAt = now.AddDays(-9), QualifiedAt = now.AddDays(-8), CreatedAt = now.AddDays(-9) },
            new SalesLead { OrgId = orgId, Code = "LD26030105", CustomerName = "Đặng Thị Hồng Nhung", Phone = "0908556622", Email = "nhung.dth@gmail.com", InterestedModel = "Creta 1.5 Đặc Biệt", DealerCode = "VN001", Source = "Event", SalesConsultant = "Trần Bảo Ngọc", Status = LeadStatus.Quoted, Note = "Tham gia sự kiện lái thử cuối tuần", FirstContactedAt = now.AddDays(-4), QualifiedAt = now.AddDays(-4), CreatedAt = now.AddDays(-4) },
            new SalesLead { OrgId = orgId, Code = "LD26030106", CustomerName = "Phạm Ngọc Long", Phone = "0977112299", Email = "long.pn@fpt.vn", InterestedModel = "Accent 1.5 AT Cao Cấp", DealerCode = "VN001", Source = "Website", SalesConsultant = "Lê Thu Thảo", Status = LeadStatus.Converted, Note = "Đã bàn giao xe SO2603200005", FirstContactedAt = now.AddDays(-14), QualifiedAt = now.AddDays(-13), CreatedAt = now.AddDays(-14) },
            new SalesLead { OrgId = orgId, Code = "LD26030107", CustomerName = "Hoàng Quốc Việt", Phone = "0983556677", Email = "viet.hq@viettel.vn", InterestedModel = "Palisade 2.2D Exclusive", DealerCode = "VN002", Source = "Hotline", SalesConsultant = "Vũ Quang Huy", Status = LeadStatus.Quoted, Note = "Quan tâm bản 7 chỗ màu Đen", FirstContactedAt = now.AddDays(-3), QualifiedAt = now.AddDays(-2), CreatedAt = now.AddDays(-3) },
            new SalesLead { OrgId = orgId, Code = "LD26030108", CustomerName = "Ngô Bảo Trâm", Phone = "0906228833", Email = "tram.nb@evn.vn", InterestedModel = "IONIQ 5 Prestige", DealerCode = "VN002", Source = "Showroom", SalesConsultant = "Nguyễn Đức Mạnh", Status = LeadStatus.Converted, Note = "Chốt xe điện IONIQ 5 màu Trắng", FirstContactedAt = now.AddDays(-11), QualifiedAt = now.AddDays(-10), CreatedAt = now.AddDays(-11) },
            new SalesLead { OrgId = orgId, Code = "LD26030109", CustomerName = "Tạ Minh Phương", Phone = "0945667788", Email = "phuong.tm@acb.vn", InterestedModel = "IONIQ 5 Exclusive", DealerCode = "VN001", Source = "Event", SalesConsultant = "Phạm Văn Hải", Status = LeadStatus.Quoted, Note = "Đang so sánh ưu đãi sạc nhanh", FirstContactedAt = now.AddDays(-5), QualifiedAt = now.AddDays(-4), CreatedAt = now.AddDays(-5) },
            new SalesLead { OrgId = orgId, Code = "LD26030110", CustomerName = "Đỗ Quang Huy", Phone = "0915334499", Email = "huy.dq@gmail.com", InterestedModel = "Accent 1.5 MT", DealerCode = "VN001", Source = "Hotline", SalesConsultant = "Trần Bảo Ngọc", Status = LeadStatus.Qualified, Note = "Đã tư vấn gói vay lãi suất ưu đãi, đủ điều kiện chốt cọc", FirstContactedAt = now.AddDays(-2), QualifiedAt = now.AddDays(-1), CreatedAt = now.AddDays(-2) },
            new SalesLead { OrgId = orgId, Code = "LD26030111", CustomerName = "Nguyễn Tuấn Kiệt", Phone = "0901887766", Email = "kiet.nt@mobifone.vn", InterestedModel = "Santa Fe 2.5 HTRAC", DealerCode = "VN001", Source = "Showroom", SalesConsultant = "Vũ Quang Huy", Status = LeadStatus.Contacted, Note = "Hẹn cuối tuần đưa gia đình xem xe", FirstContactedAt = now.AddDays(-2), CreatedAt = now.AddDays(-2) },
            new SalesLead { OrgId = orgId, Code = "LD26030112", CustomerName = "Lê Minh Đức", Phone = "0988665544", Email = "duc.lm@gmail.com", InterestedModel = "Tucson 1.6 Turbo", DealerCode = "VN002", Source = "Website", SalesConsultant = "Lê Thu Thảo", Status = LeadStatus.New, Note = "Yêu cầu bảng tính lăn bánh tại Hà Nội", CreatedAt = now.AddHours(-14) },
            new SalesLead { OrgId = orgId, Code = "LD26030113", CustomerName = "Trần Thị Hương Giang", Phone = "0912998811", Email = "giang.tth@vingroup.net", InterestedModel = "Creta 1.5 Cao Cấp", DealerCode = "VN001", Source = "Showroom", SalesConsultant = "Phạm Văn Hải", Status = LeadStatus.Quoted, Note = "Xin thêm ưu đãi phụ kiện chính hãng", FirstContactedAt = now.AddDays(-3), QualifiedAt = now.AddDays(-3), CreatedAt = now.AddDays(-3) },
            new SalesLead { OrgId = orgId, Code = "LD26030114", CustomerName = "Phạm Văn Lâm", Phone = "0974332211", Email = "lam.pv@gmail.com", InterestedModel = "Tucson 2.0 AT", DealerCode = "VN001", Source = "Hotline", SalesConsultant = "Trần Bảo Ngọc", Status = LeadStatus.Lost, LostReasonCode = "POSTPONED", Note = "Khách tạm hoãn kế hoạch mua xe sang quý sau", FirstContactedAt = now.AddDays(-12), CreatedAt = now.AddDays(-12) },
            new SalesLead { OrgId = orgId, Code = "LD26030115", CustomerName = "Nguyễn Hải Yến", Phone = "0932445566", Email = "yen.nh@bidv.com.vn", InterestedModel = "IONIQ 5 Prestige", DealerCode = "VN001", Source = "Event", SalesConsultant = "Vũ Quang Huy", Status = LeadStatus.Qualified, Note = "Quan tâm trạm sạc tại chung cư, đã gửi lịch lái thử", FirstContactedAt = now.AddDays(-1), QualifiedAt = now.AddHours(-12), CreatedAt = now.AddDays(-1) },
            new SalesLead { OrgId = orgId, Code = "LD26030116", CustomerName = "Chu Văn Tuấn", Phone = "0961223344", Email = "tuan.cv@gmail.com", InterestedModel = "Accent 1.5 AT Cao Cấp", DealerCode = "VN002", Source = "TikTok", SalesConsultant = "Nguyễn Đức Mạnh", Status = LeadStatus.New, Note = "Hỏi màu Đỏ giao ngay trong tháng", CreatedAt = now.AddHours(-8) },
            new SalesLead { OrgId = orgId, Code = "LD26030117", CustomerName = "Mai Thị Thanh Xuân", Phone = "0907881122", Email = "xuan.mtt@gmail.com", InterestedModel = "Santa Fe Exclusive", DealerCode = "VN001", Source = "Showroom", SalesConsultant = "Lê Thu Thảo", Status = LeadStatus.Quoted, Note = "Đã gửi bảng tính lăn bánh biển tỉnh", FirstContactedAt = now.AddDays(-2), QualifiedAt = now.AddDays(-2), CreatedAt = now.AddDays(-2) },
            new SalesLead { OrgId = orgId, Code = "LD26030118", CustomerName = "Lương Thế Vinh", Phone = "0985112233", Email = "vinh.lt@vpb.vn", InterestedModel = "Creta 1.5 Tiêu Chuẩn", DealerCode = "VN002", Source = "Hotline", SalesConsultant = "Phạm Văn Hải", Status = LeadStatus.Contacted, Note = "Khách cần xuất hóa đơn công ty", FirstContactedAt = now.AddHours(-16), CreatedAt = now.AddHours(-20) }
        };
        foreach (var l in seedLeads)
        {
            if (!await db.Leads.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId && x.Code == l.Code))
                db.Leads.Add(l);
        }
        await db.SaveChangesAsync();

        // 6. Backfill 16 Báo giá bán xe (Quotations) — including PendingApproval (>10% discount guard)
        var seedQuotes = new[]
        {
            new Quotation { OrgId = orgId, QuoteNo = "BG26030101", LeadCode = "LD26030101", CustomerName = "Trần Minh Quân", Phone = "0904123789", Model = "Tucson 2.0 Đặc Biệt", SpecCode = "TUC-SPE", ColorCode = "Trắng", DealerCode = "VN001", SalesConsultant = "Phạm Văn Hải", ListPrice = 939_000_000m, Discount = 20_000_000m, PromoAmount = 10_000_000m, TotalPrice = 909_000_000m, DiscountPercent = 3.19m, Status = QuotationStatus.Sent, ValidUntil = DateTime.Today.AddDays(12), Note = "Tặng gói phụ kiện phim cách nhiệt + thảm sàn", CreatedAt = now.AddDays(-4) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030102", LeadCode = "LD26030107", CustomerName = "Hoàng Quốc Việt", Phone = "0983556677", Model = "Palisade 2.2D Exclusive", SpecCode = "PAL-EXC", ColorCode = "Đen", DealerCode = "VN002", SalesConsultant = "Vũ Quang Huy", ListPrice = 1_469_000_000m, Discount = 140_000_000m, PromoAmount = 25_000_000m, TotalPrice = 1_304_000_000m, DiscountPercent = 11.23m, RequiresApproval = true, Status = QuotationStatus.PendingApproval, ValidUntil = DateTime.Today.AddDays(15), Note = "Đề xuất chiết khấu lô >10% chờ GĐKD phê duyệt", CreatedAt = now.AddHours(-10) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030103", LeadCode = "LD26030103", CustomerName = "Lê Thị Mai", Phone = "0909876543", Model = "Creta 1.5 Cao Cấp", SpecCode = "CRE-PRE", ColorCode = "Đỏ", DealerCode = "VN001", SalesConsultant = "Phạm Văn Hải", ListPrice = 740_000_000m, Discount = 20_000_000m, PromoAmount = 0m, TotalPrice = 720_000_000m, DiscountPercent = 2.70m, Status = QuotationStatus.Converted, ValidUntil = DateTime.Today.AddDays(10), Note = "Đã chuyển hợp đồng SO2603200003", CreatedAt = now.AddDays(-6) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030104", LeadCode = "LD26030104", CustomerName = "Vũ Hoàng Anh", Phone = "0936114477", Model = "Santa Fe Hybrid", SpecCode = "SF-HEV", ColorCode = "Xám", DealerCode = "VN002", SalesConsultant = "Nguyễn Đức Mạnh", ListPrice = 1_369_000_000m, Discount = 20_000_000m, PromoAmount = 0m, TotalPrice = 1_349_000_000m, DiscountPercent = 1.46m, Status = QuotationStatus.Converted, ValidUntil = DateTime.Today.AddDays(8), Note = "Đã chốt thanh toán đủ", CreatedAt = now.AddDays(-8) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030105", LeadCode = "LD26030105", CustomerName = "Đặng Thị Hồng Nhung", Phone = "0908556622", Model = "Creta 1.5 Đặc Biệt", SpecCode = "CRE-SPE", ColorCode = "Trắng", DealerCode = "VN001", SalesConsultant = "Trần Bảo Ngọc", ListPrice = 699_000_000m, Discount = 15_000_000m, PromoAmount = 5_000_000m, TotalPrice = 679_000_000m, DiscountPercent = 2.86m, Status = QuotationStatus.Accepted, ValidUntil = DateTime.Today.AddDays(14), Note = "Khách đồng ý giá, chờ chuyển hợp đồng", CreatedAt = now.AddDays(-3) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030106", LeadCode = "LD26030106", CustomerName = "Phạm Ngọc Long", Phone = "0977112299", Model = "Accent 1.5 AT Cao Cấp", SpecCode = "ACC-PRE", ColorCode = "Bạc", DealerCode = "VN001", SalesConsultant = "Lê Thu Thảo", ListPrice = 569_000_000m, Discount = 15_000_000m, PromoAmount = 0m, TotalPrice = 554_000_000m, DiscountPercent = 2.64m, Status = QuotationStatus.Converted, ValidUntil = DateTime.Today.AddDays(5), Note = "Đã giao xe", CreatedAt = now.AddDays(-13) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030107", LeadCode = "LD26030108", CustomerName = "Ngô Bảo Trâm", Phone = "0906228833", Model = "IONIQ 5 Prestige", SpecCode = "IQ5-PRE", ColorCode = "Trắng", DealerCode = "VN002", SalesConsultant = "Nguyễn Đức Mạnh", ListPrice = 1_450_000_000m, Discount = 35_000_000m, PromoAmount = 0m, TotalPrice = 1_415_000_000m, DiscountPercent = 2.41m, Status = QuotationStatus.Converted, ValidUntil = DateTime.Today.AddDays(9), Note = "Đã bàn giao kèm bộ sạc di động", CreatedAt = now.AddDays(-10) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030108", LeadCode = "LD26030109", CustomerName = "Tạ Minh Phương", Phone = "0945667788", Model = "IONIQ 5 Exclusive", SpecCode = "IQ5-EXC", ColorCode = "Xanh", DealerCode = "VN001", SalesConsultant = "Phạm Văn Hải", ListPrice = 1_300_000_000m, Discount = 25_000_000m, PromoAmount = 0m, TotalPrice = 1_275_000_000m, DiscountPercent = 1.92m, Status = QuotationStatus.Accepted, ValidUntil = DateTime.Today.AddDays(11), Note = "Đã đặt cọc 100 triệu", CreatedAt = now.AddDays(-4) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030109", LeadCode = "LD26030113", CustomerName = "Trần Thị Hương Giang", Phone = "0912998811", Model = "Creta 1.5 Cao Cấp", SpecCode = "CRE-PRE", ColorCode = "Đen", DealerCode = "VN001", SalesConsultant = "Phạm Văn Hải", ListPrice = 740_000_000m, Discount = 18_000_000m, PromoAmount = 7_000_000m, TotalPrice = 715_000_000m, DiscountPercent = 3.38m, Status = QuotationStatus.Sent, ValidUntil = DateTime.Today.AddDays(12), Note = "Ưu đãi 50% lệ phí trước bạ nội bộ", CreatedAt = now.AddDays(-2) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030110", LeadCode = "LD26030117", CustomerName = "Mai Thị Thanh Xuân", Phone = "0907881122", Model = "Santa Fe Exclusive", SpecCode = "SF-EXC", ColorCode = "Trắng", DealerCode = "VN001", SalesConsultant = "Lê Thu Thảo", ListPrice = 1_069_000_000m, Discount = 20_000_000m, PromoAmount = 10_000_000m, TotalPrice = 1_039_000_000m, DiscountPercent = 2.81m, Status = QuotationStatus.Sent, ValidUntil = DateTime.Today.AddDays(13), Note = "Kèm gói bảo hiểm vật chất năm đầu", CreatedAt = now.AddDays(-2) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030111", CustomerName = "Công ty CP Logistics Việt", Phone = "0903998800", Model = "Accent 1.5 AT", SpecCode = "ACC-AT", ColorCode = "Bạc", DealerCode = "VN001", SalesConsultant = "Đặng Minh Khôi", ListPrice = 529_000_000m, Discount = 45_000_000m, PromoAmount = 15_000_000m, TotalPrice = 469_000_000m, DiscountPercent = 11.34m, RequiresApproval = true, ApprovedBy = "director@minisales.local", ApprovedAt = now.AddDays(-1), Status = QuotationStatus.Approved, ValidUntil = DateTime.Today.AddDays(15), Note = "Báo giá lô B2B đã được GĐKD duyệt chiết khấu 11.3%", CreatedAt = now.AddDays(-1) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030112", CustomerName = "Nguyễn Đức Anh", Phone = "0914772200", Model = "Tucson 1.6 Turbo", SpecCode = "TUC-TUR", ColorCode = "Đỏ", DealerCode = "VN002", SalesConsultant = "Vũ Quang Huy", ListPrice = 1_019_000_000m, Discount = 25_000_000m, PromoAmount = 5_000_000m, TotalPrice = 989_000_000m, DiscountPercent = 2.94m, Status = QuotationStatus.Accepted, ValidUntil = DateTime.Today.AddDays(9), Note = "Chờ duyệt hồ sơ vay ngân hàng", CreatedAt = now.AddDays(-3) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030113", CustomerName = "Lê Hoàng Nam", Phone = "0981445599", Model = "Santa Fe 2.5 HTRAC", SpecCode = "SF-CAL", ColorCode = "Xanh rêu", DealerCode = "VN001", SalesConsultant = "Phạm Văn Hải", ListPrice = 1_365_000_000m, Discount = 20_000_000m, PromoAmount = 0m, TotalPrice = 1_345_000_000m, DiscountPercent = 1.47m, Status = QuotationStatus.Draft, ValidUntil = DateTime.Today.AddDays(15), Note = "Khách yêu cầu giao xe trong tháng 4", CreatedAt = now.AddHours(-6) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030114", CustomerName = "Phạm Thị Thu Hằng", Phone = "0905663311", Model = "Creta 1.5 Tiêu Chuẩn", SpecCode = "CRE-STD", ColorCode = "Trắng", DealerCode = "VN002", SalesConsultant = "Nguyễn Đức Mạnh", ListPrice = 640_000_000m, Discount = 18_000_000m, PromoAmount = 0m, TotalPrice = 622_000_000m, DiscountPercent = 2.81m, Status = QuotationStatus.Sent, ValidUntil = DateTime.Today.AddDays(10), Note = "Tặng dán kính 3M chính hãng", CreatedAt = now.AddDays(-2) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030115", LeadCode = "LD26030114", CustomerName = "Phạm Văn Lâm", Phone = "0974332211", Model = "Tucson 2.0 AT", SpecCode = "TUC-STD", ColorCode = "Đen", DealerCode = "VN001", SalesConsultant = "Trần Bảo Ngọc", ListPrice = 845_000_000m, Discount = 15_000_000m, PromoAmount = 0m, TotalPrice = 830_000_000m, DiscountPercent = 1.78m, Status = QuotationStatus.Expired, ValidUntil = DateTime.Today.AddDays(-2), Note = "Hết hạn hiệu lực báo giá tháng trước", CreatedAt = now.AddDays(-17) },
            new Quotation { OrgId = orgId, QuoteNo = "BG26030116", CustomerName = "Đoàn Mạnh Hùng", Phone = "0918669900", Model = "IONIQ 5 Prestige", SpecCode = "IQ5-PRE", ColorCode = "Xám mờ", DealerCode = "VN001", SalesConsultant = "Lê Thu Thảo", ListPrice = 1_450_000_000m, Discount = 135_000_000m, PromoAmount = 20_000_000m, TotalPrice = 1_295_000_000m, DiscountPercent = 10.69m, RequiresApproval = true, Status = QuotationStatus.PendingApproval, ValidUntil = DateTime.Today.AddDays(15), Note = "Giảm >10% kèm trạm sạc di động — chờ duyệt", CreatedAt = now.AddHours(-3) }
        };
        foreach (var q in seedQuotes)
        {
            if (!await db.Quotations.IgnoreQueryFilters().AnyAsync(x => x.OrgId == orgId && x.QuoteNo == q.QuoteNo))
            {
                q.Items.Add(new QuotationItem
                {
                    Model = q.Model, SpecCode = q.SpecCode, ColorCode = q.ColorCode,
                    Quantity = 1, UnitPrice = q.ListPrice, DiscountAmount = q.Discount,
                    PromoAmount = q.PromoAmount, LineTotal = q.TotalPrice, Note = q.Note
                });
                db.Quotations.Add(q);
            }
        }
        await db.SaveChangesAsync();

        // 7. Backfill SalesContracts (idempotent)
        var seedContracts = new[]
        {
            new SalesContract { OrgId = orgId, ContractNo = "HDMB26030101", QuoteNo = "BG26030113", OrderCode = "SO2603010001", CustomerName = "Công ty CP Vận tải An Phát", Phone = "0988123456", TaxCode = "0101122334", DealerCode = "VN001", SalesConsultant = "Đặng Minh Khôi", Model = "Santa Fe 2.5 HTRAC", ListPrice = 1350000000m, Discount = 30000000m, TotalValue = 1320000000m, DepositRequired = 200000000m, Status = SalesContractStatus.Converted, SignedAt = now.AddDays(-5), CreatedAt = now.AddDays(-5) },
            new SalesContract { OrgId = orgId, ContractNo = "HDMB26032003", QuoteNo = "BG26030103", OrderCode = "SO2603200003", CustomerName = "Lê Thị Mai", Phone = "0909876543", DealerCode = "VN001", SalesConsultant = "Phạm Văn Hải", Model = "Creta 1.5 Cao Cấp", ListPrice = 740000000m, Discount = 20000000m, TotalValue = 720000000m, DepositRequired = 50000000m, Status = SalesContractStatus.Converted, SignedAt = now.AddDays(-2), CreatedAt = now.AddDays(-2) },
            new SalesContract { OrgId = orgId, ContractNo = "HDMB26032509", QuoteNo = "BG26030105", CustomerName = "Đặng Thị Hồng Nhung", Phone = "0908556622", DealerCode = "VN001", SalesConsultant = "Trần Bảo Ngọc", Model = "Creta 1.5 Đặc Biệt", ListPrice = 699000000m, Discount = 20000000m, TotalValue = 679000000m, DepositRequired = 50000000m, Status = SalesContractStatus.Signed, SignedAt = now.AddDays(-1), CreatedAt = now.AddDays(-1) },
            new SalesContract { OrgId = orgId, ContractNo = "HDMB26032510", QuoteNo = "BG26030111", CustomerName = "Công ty CP Logistics Việt", Phone = "0903998800", TaxCode = "0109988332", DealerCode = "VN001", SalesConsultant = "Đặng Minh Khôi", Model = "Accent 1.5 AT", ListPrice = 529000000m, Discount = 60000000m, TotalValue = 469000000m, DepositRequired = 50000000m, Status = SalesContractStatus.Draft, ApprovedBy = "director@minisales.local", CreatedAt = now.AddHours(-12) }
        };
        foreach (var sc in seedContracts)
        {
            if (!await db.Contracts.IgnoreQueryFilters().AnyAsync(c => c.OrgId == orgId && c.ContractNo == sc.ContractNo))
                db.Contracts.Add(sc);
        }
        await db.SaveChangesAsync();

        // 8. Backfill 10 Hóa đơn GTGT bán xe (Invoices)
        var invSpecs = new (string InvoiceNo, string OrderCode, string TaxCode, string Address)[]
        {
            ("HD260215001", "SO2602150002", "0108992211", "Cầu Giấy, Hà Nội"),
            ("HD260320002", "SO2603200005", "0109123456", "Đống Đa, Hà Nội"),
            ("HD260320003", "SO2603200009", "0107654321", "Thanh Xuân, Hà Nội"),
            ("HD260320004", "SO2603200011", "0106543210", "Ba Đình, Hà Nội"),
            ("HD260320005", "SO2603200015", "0105432198", "Hoàn Kiếm, Hà Nội"),
            ("HD260325006", "SO2603010001", "0101122334", "Long Biên, Hà Nội"),
            ("HD260325007", "SO2603200007", "0102233445", "Bắc Từ Liêm, Hà Nội"),
            ("HD260325008", "SO2603250017", "0309988776", "Quận 7, TP.HCM"),
            ("HD260325009", "SO2603250018", "0308877665", "TP Thủ Đức, TP.HCM"),
            ("HD260325010", "SO2603250020", "0103344556", "Tây Hồ, Hà Nội")
        };
        foreach (var iv in invSpecs)
        {
            if (!await db.Invoices.IgnoreQueryFilters().AnyAsync(i => i.OrgId == orgId && i.InvoiceNo == iv.InvoiceNo)
                && allOrders.TryGetValue(iv.OrderCode, out var ord))
            {
                var rate = ord.VatRate > 0 ? ord.VatRate : 10m;
                var sub = Math.Round(ord.NetPrice / (1m + rate / 100m), 0);
                var vat = ord.NetPrice - sub;
                var inv = new SalesInvoice
                {
                    OrgId = orgId, InvoiceNo = iv.InvoiceNo, OrderId = ord.Id, OrderCode = ord.Code,
                    CustomerName = ord.CustomerName, TaxCode = iv.TaxCode, Address = iv.Address,
                    Model = ord.Model, Vin = ord.Vin, VatRate = rate, Subtotal = sub, VatAmount = vat,
                    TotalAmount = ord.NetPrice, TemplateCode = "1", SeriesCode = "C26TAA",
                    AmountInWords = VietnameseMoneyHelper.ReadAmount(ord.NetPrice),
                    IsSignedXml = true, CqtCode = "M1-26-" + iv.InvoiceNo,
                    LookupUrl = $"https://hoadon.hilo.com.vn/lookup/{iv.InvoiceNo}",
                    Status = InvoiceStatus.Issued, IssuedAt = ord.DeliveredAt ?? now.AddDays(-5)
                };
                inv.XmlContent = InvoiceXmlBuilder.BuildTt78Xml(inv);
                db.Invoices.Add(inv);
            }
        }
        await db.SaveChangesAsync();

        // 9. Seed SalesOrderItems (Multi-line B2B Fleet & Omnichannel SKU breakdown)
        if (!await db.OrderItems.AnyAsync())
        {
            foreach (var ord in allOrders.Values)
            {
                db.OrderItems.Add(new SalesOrderItem
                {
                    OrderId = ord.Id,
                    SkuType = "Vehicle",
                    Model = ord.Model,
                    Vin = ord.Vin,
                    Quantity = 1,
                    UnitPrice = ord.ListPrice,
                    DiscountAmount = ord.Discount,
                    VatRate = ord.VatRate > 0 ? ord.VatRate : 10m,
                    LineTotal = ord.NetPrice,
                    Note = ord.Channel == "B2B_Fleet" ? "Lô xe doanh nghiệp B2B" : "Xe nguyên chiếc xuất xưởng"
                });
                if (ord.Channel is "Website" or "TikTok" or "B2B_Fleet")
                {
                    db.OrderItems.Add(new SalesOrderItem
                    {
                        OrderId = ord.Id,
                        SkuType = "Accessory",
                        Model = ord.Channel == "B2B_Fleet" ? "Gói Bảo dưỡng Định kỳ 3 năm B2B" : "Gói Phim 3M + Thảm sàn 6D",
                        Quantity = 1,
                        UnitPrice = 0m,
                        DiscountAmount = 0m,
                        VatRate = 8m,
                        LineTotal = 0m,
                        Note = "Quà tặng kèm hợp đồng"
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        // 10. Seed BankLoanProfiles (5 Hồ sơ Vay Ngân hàng)
        var bankSpecs = new (string LoanNo, string OrderCode, string BankCode, string BankName, decimal Amt, decimal Ltv, int Tenor, decimal Rate, string Status, string? GuarNo, int DaysAgo)[]
        {
            ("LN2603001", "SO2603200003", "TCB", "Techcombank Auto", 500_000_000m, 70m, 60, 7.9m, "Submitted", null, 2),
            ("LN2603002", "SO2603200004", "VPB", "VPBank Auto", 650_000_000m, 71m, 72, 8.4m, "Appraised", null, 3),
            ("LN2603003", "SO2603200005", "VCB", "Vietcombank", 504_000_000m, 91m, 60, 7.5m, "Disbursed", "BL-VCB-260305", 9),
            ("LN2603004", "SO2603200006", "BIDV", "BIDV", 980_000_000m, 70m, 60, 7.6m, "GuaranteeIssued", "BL-BIDV-260320", 3),
            ("LN2603005", "SO2603200011", "VIB", "VIB Auto", 1_049_000_000m, 100m, 84, 8.1m, "Disbursed", "BL-VIB-260311", 16)
        };
        foreach (var bl in bankSpecs)
        {
            if (!await db.BankLoans.AnyAsync(x => x.OrgId == orgId && x.LoanNo == bl.LoanNo)
                && allOrders.TryGetValue(bl.OrderCode, out var ord))
            {
                db.BankLoans.Add(new BankLoanProfile
                {
                    OrgId = orgId, LoanNo = bl.LoanNo, OrderId = ord.Id, OrderCode = ord.Code,
                    CustomerName = ord.CustomerName, Phone = ord.Phone, BankCode = bl.BankCode, BankName = bl.BankName,
                    LoanAmount = bl.Amt, LtvPercent = bl.Ltv, TenorMonths = bl.Tenor, InterestRate = bl.Rate,
                    Status = bl.Status, GuaranteeNo = bl.GuarNo, SubmittedAt = now.AddDays(-bl.DaysAgo),
                    ApprovedAt = bl.Status is "GuaranteeIssued" or "Disbursed" ? now.AddDays(-bl.DaysAgo + 1) : null,
                    DisbursedAt = bl.Status == "Disbursed" ? now.AddDays(-bl.DaysAgo + 2) : null,
                    Note = bl.Status == "GuaranteeIssued" ? "Đã có Thư bảo lãnh cho phép xuất kho" : "Đang thẩm định hồ sơ tín dụng"
                });
                if (bl.Status is "GuaranteeIssued" or "Disbursed") ord.HasBankGuarantee = true;
            }
        }
        await db.SaveChangesAsync();

        // 11. Seed RefundVouchers (3 Phiếu chi Hoàn cọc / Hủy đơn)
        var refundSpecs = new (string VNo, string OrderCode, decimal Paid, decimal Forfeit, decimal Refund, string Reason, string Status, string? Approver)[]
        {
            ("PC2603001", "SO2603200016", 50_000_000m, 10_000_000m, 40_000_000m, "Khách đổi sang dòng xe 7 chỗ ngoài danh mục", "Paid", "director@minisales.local"),
            ("PC2603002", "SO2603200012", 100_000_000m, 0m, 100_000_000m, "Đề xuất hoàn cọc do trễ lịch giao xe nhập khẩu", "Pending", null),
            ("PC2603003", "SO2603200010", 30_000_000m, 5_000_000m, 25_000_000m, "Khách chuyển phương án vay ngân hàng khác", "Approved", "ketoan@minisales.local")
        };
        foreach (var rv in refundSpecs)
        {
            if (!await db.RefundVouchers.AnyAsync(x => x.OrgId == orgId && x.VoucherNo == rv.VNo)
                && allOrders.TryGetValue(rv.OrderCode, out var ord))
            {
                db.RefundVouchers.Add(new RefundVoucher
                {
                    OrgId = orgId, VoucherNo = rv.VNo, OrderId = ord.Id, OrderCode = ord.Code,
                    CustomerName = ord.CustomerName, PaidTotal = rv.Paid, ForfeitFee = rv.Forfeit,
                    RefundAmount = rv.Refund, Reason = rv.Reason, Status = rv.Status,
                    ApprovedBy = rv.Approver,
                    ApprovedAt = rv.Status is "Approved" or "Paid" ? now.AddDays(-2) : null,
                    PaidAt = rv.Status == "Paid" ? now.AddDays(-1) : null
                });
            }
        }
        await db.SaveChangesAsync();

        // 12. Seed SlaAlerts (5 Cảnh báo SLA tự động AUTO-01..AUTO-05)
        var slaSpecs = new (string Code, string RuleId, string Sev, string Type, string Ref, string Title, string Msg, string Assigned, string Status)[]
        {
            ("SLA-2603-01", "AUTO-01", "Medium", "Quotation", "BG26030115", "Báo giá quá hạn hiệu lực 15 ngày", "Báo giá BG26030115 đã quá hạn ValidUntil — tự động chuyển Expired.", "Trần Bảo Ngọc", "Resolved"),
            ("SLA-2603-02", "AUTO-02", "High", "VehicleUnit", "KMHE281BBSA334455", "VIN giữ chỗ quá 48h chờ giải ngân", "VIN KMHE281BBSA334455 (HĐ SO2603200003) sắp chạm ngưỡng tự nhả 72h.", "Phạm Văn Hải", "Open"),
            ("SLA-2603-03", "AUTO-03", "High", "SalesLead", "LD26030116", "Lead TikTok quá 15 phút chưa liên hệ", "Lead Chu Văn Tuấn (TikTok) chưa cập nhật log liên hệ đầu tiên.", "Nguyễn Đức Mạnh", "Open"),
            ("SLA-2603-04", "AUTO-04", "Medium", "DeliveryOrder", "DO2603250015", "Lệnh giao xe chờ duyệt xuất kho > 24h", "Lệnh DO2603250015 (SO2603200010) đang chờ điều phối xe lồng tuyến 5B.", "Kho / Điều vận", "Acknowledged"),
            ("SLA-2603-05", "AUTO-05", "High", "SalesOrder", "SO2603200006", "Hồ sơ vay NH chờ giải ngân phần đối ứng", "HĐ SO2603200006 đã có Bảo lãnh BIDV — theo dõi giải ngân 1.210.000.000 đ.", "Kế toán công nợ", "Open")
        };
        foreach (var al in slaSpecs)
        {
            if (!await db.SlaAlerts.AnyAsync(x => x.OrgId == orgId && x.AlertCode == al.Code))
            {
                db.SlaAlerts.Add(new SlaAlert
                {
                    OrgId = orgId, AlertCode = al.Code, RuleId = al.RuleId, Severity = al.Sev,
                    EntityType = al.Type, EntityCode = al.Ref, Title = al.Title, Message = al.Msg,
                    AssignedTo = al.Assigned, Status = al.Status,
                    ResolvedAt = al.Status == "Resolved" ? now.AddDays(-1) : null
                });
            }
        }
        await db.SaveChangesAsync();

        // 13. Seed AuditLogs if empty
        if (!await db.AuditLogs.AnyAsync(a => a.OrgId == orgId))
        {
            db.AuditLogs.AddRange(
                new AuditLog { OrgId = orgId, EntityType = "Quotation", EntityCode = "BG26030111", Action = "ApproveDiscount", FromStatus = "PendingApproval", ToStatus = "Approved", Actor = "director@minisales.local", Detail = "Duyệt chiết khấu vượt khung 11.34% cho lô B2B Accent", CreatedAt = now.AddDays(-1) },
                new AuditLog { OrgId = orgId, EntityType = "SalesOrder", EntityCode = "SO2603010001", Action = "AssignVin", FromStatus = "Signed", ToStatus = "Paid", Actor = "ketoan@minisales.local", Detail = "Gán VIN KMHE281BBSA129841 & thu đủ 1.320.000.000 đ", CreatedAt = now.AddDays(-4) },
                new AuditLog { OrgId = orgId, EntityType = "DeliveryOrder", EntityCode = "DO2602150002", Action = "Complete", FromStatus = "Approved", ToStatus = "Delivered", Actor = "logistics@minisales.local", Detail = "Hoàn tất bàn giao xe Tucson 2.0 AT cho khách Nguyễn Văn Hùng", CreatedAt = now.AddDays(-10) }
            );
            await db.SaveChangesAsync();
        }
    }
}

public static class VietnameseMoneyHelper
{
    private static readonly string[] Digits = ["không", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín"];
    private static readonly string[] Units = ["", "nghìn", "triệu", "tỷ", "nghìn tỷ"];

    public static string ReadAmount(decimal amount)
    {
        var n = (long)Math.Round(Math.Abs(amount), 0);
        if (n == 0) return "Không đồng chẵn.";
        var groups = new List<int>();
        while (n > 0)
        {
            groups.Add((int)(n % 1000));
            n /= 1000;
        }
        var parts = new List<string>();
        for (int i = groups.Count - 1; i >= 0; i--)
        {
            int g = groups[i];
            if (g == 0) continue;
            bool needZeroHundred = i < groups.Count - 1;
            var text = ReadThreeDigits(g, needZeroHundred);
            if (!string.IsNullOrEmpty(Units[i])) text += " " + Units[i];
            parts.Add(text);
        }
        var s = string.Join(" ", parts).Trim();
        return char.ToUpper(s[0]) + s[1..] + " đồng chẵn.";
    }

    private static string ReadThreeDigits(int n, bool full)
    {
        int h = n / 100;
        int t = (n % 100) / 10;
        int u = n % 10;
        var sb = new List<string>();
        if (h > 0 || full)
        {
            sb.Add(Digits[h] + " trăm");
        }
        if (t > 1)
        {
            sb.Add(Digits[t] + " mươi");
            if (u == 1) sb.Add("mốt");
            else if (u == 5) sb.Add("lăm");
            else if (u > 0) sb.Add(Digits[u]);
        }
        else if (t == 1)
        {
            sb.Add("mười");
            if (u == 5) sb.Add("lăm");
            else if (u > 0) sb.Add(Digits[u]);
        }
        else if (u > 0)
        {
            if (h > 0 || full) sb.Add("lẻ");
            sb.Add(Digits[u]);
        }
        return string.Join(" ", sb);
    }
}

public static class InvoiceXmlBuilder
{
    public static string BuildTt78Xml(SalesInvoice inv)
    {
        var esc = System.Security.SecurityElement.Escape;
        var words = inv.AmountInWords ?? VietnameseMoneyHelper.ReadAmount(inv.TotalAmount);
        return $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<HDon>
  <DLHDon Id=""ID_{esc(inv.InvoiceNo)}"">
    <TTChung>
      <PBan>2.1.0</PBan>
      <THDon>Hóa đơn giá trị gia tăng</THDon>
      <KHMSHDon>{esc(inv.TemplateCode)}</KHMSHDon>
      <KHHDon>{esc(inv.SeriesCode)}</KHHDon>
      <SHDon>{esc(inv.InvoiceNo)}</SHDon>
      <NLap>{inv.IssuedAt:yyyy-MM-dd}</NLap>
      <DVTTe>VND</DVTTe>
      <TGia>1</TGia>
      <HTTToan>TM/CK</HTTToan>
    </TTChung>
    <NDHDon>
      <NBan>
        <Ten>Showroom Hyundai Đông Đô</Ten>
        <MST>0101234567</MST>
        <DChi>11 Hoàng Cầu, Đống Đa, Hà Nội</DChi>
      </NBan>
      <NMua>
        <Ten>{esc(inv.CustomerName)}</Ten>
        <MST>{esc(inv.TaxCode ?? "")}</MST>
        <DChi>{esc(inv.Address ?? "Việt Nam")}</DChi>
      </NMua>
      <DSHHDVu>
        <HHDVu>
          <STT>1</STT>
          <THHDVu>{esc(inv.Model)} (VIN: {esc(inv.Vin ?? "N/A")})</THHDVu>
          <DVTinh>Chiếc</DVTinh>
          <SLuong>1</SLuong>
          <DGia>{inv.Subtotal:0}</DGia>
          <ThTien>{inv.Subtotal:0}</ThTien>
          <TSuat>{inv.VatRate:0}%</TSuat>
        </HHDVu>
      </DSHHDVu>
      <TToan>
        <TgTCThue>{inv.Subtotal:0}</TgTCThue>
        <TgTThue>{inv.VatAmount:0}</TgTThue>
        <TgTTTBSo>{inv.TotalAmount:0}</TgTTTBSo>
        <TgTTTBChu>{esc(words)}</TgTTTBChu>
      </TToan>
    </NDHDon>
  </DLHDon>
  <MCCQT>{esc(inv.CqtCode ?? "CHUA-CAP-MA")}</MCCQT>
</HDon>";
    }
}
