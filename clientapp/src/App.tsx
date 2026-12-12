import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, useAuth } from './context/AuthContext';
import { AppShell } from './components/AppShell';
import { VinaCopilotDrawer, VinaPageExportProvider, VinaRowDetailHost } from './vinacore-ui/index.js';
import { DashboardPage } from './pages/DashboardPage';
import { BiReportsPage } from './pages/BiReportsPage';
import { AuditLogsPage } from './pages/AuditLogsPage';
import { LeadsPage } from './pages/LeadsPage';
import { QuotationsPage } from './pages/QuotationsPage';
import { QuotationDetailPage } from './pages/QuotationDetailPage';
import { ContractsPage } from './pages/ContractsPage';
import { OrdersPage } from './pages/OrdersPage';
import { OrderDetailPage } from './pages/OrderDetailPage';
import { DeliveryOrdersPage } from './pages/DeliveryOrdersPage';
import { DealerOrdersPage } from './pages/DealerOrdersPage';
import { DealerOrderDetailPage } from './pages/DealerOrderDetailPage';
import { InvoicesPage } from './pages/InvoicesPage';
import { MasterDataPage } from './pages/MasterDataPage';
import { BankLoansPage } from './pages/BankLoansPage';
import { RefundVouchersPage } from './pages/RefundVouchersPage';
import { SlaAlertsPage } from './pages/SlaAlertsPage';
import { ApprovalsDeskPage } from './pages/ApprovalsDeskPage';
import { VinAllocationPage } from './pages/VinAllocationPage';

const SalesCopilotMount: React.FC = () => {
  const { session, showFlash } = useAuth();
  return (
    <VinaCopilotDrawer
      key={session.email || 'guest'}
      botName="SalesCopilot"
      ssoLoginUrl="/api/auth/sso/login"
      providerLabel="Gemini 3.5 Flash"
      roleLabel={session.roles?.length ? session.roles.join(', ') : 'TVBH & Trưởng phòng KD'}
      suggestedPrompts={[
        'Kiểm tra tồn kho xe Tucson',
        'Tính báo giá Tucson chiết khấu 12%',
        'Tạo lead khách hàng anh Hùng 0903123456 quan tâm Accent',
        'Lập đơn bán hàng cho chị Lan 0912345678 xe Creta',
        'Xem báo cáo KPI doanh số',
      ]}
      welcomeMessage="Xin chào! Tôi là SalesCopilot của MiniSales. Tôi có thể kiểm tra tồn kho VIN, tính báo giá & ngưỡng CK >10%, tạo Lead hoặc lập Đơn bán hàng (luôn xác nhận trước khi ghi DB)."
      onActionConfirmed={(data: any) => {
        if (data?.entityCode) {
          showFlash(true, `SalesCopilot đã xác nhận thao tác (${data.entityCode}).`);
        }
      }}
    />
  );
};

export const App: React.FC = () => {
  return (
    <AuthProvider>
      <VinaPageExportProvider>
        <BrowserRouter>
          <VinaRowDetailHost />
          <AppShell>
            <Routes>
              <Route path="/" element={<DashboardPage />} />
              <Route path="/reports/bi" element={<BiReportsPage />} />
              <Route path="/sla-alerts" element={<SlaAlertsPage />} />
              <Route path="/audit" element={<AuditLogsPage />} />

              <Route path="/leads" element={<LeadsPage />} />
              <Route path="/quotations" element={<QuotationsPage />} />
              <Route path="/quotations/new" element={<QuotationDetailPage />} />
              <Route path="/quotations/:quoteNo" element={<QuotationDetailPage />} />
              <Route path="/approvals" element={<ApprovalsDeskPage />} />
              <Route path="/contracts" element={<ContractsPage />} />
              <Route path="/orders" element={<OrdersPage />} />
              <Route path="/orders/new" element={<OrderDetailPage />} />
              <Route path="/orders/:code" element={<OrderDetailPage />} />
              <Route path="/vin-allocation" element={<VinAllocationPage />} />
              <Route path="/bank-loans" element={<BankLoansPage />} />
              <Route path="/refunds" element={<RefundVouchersPage />} />
              <Route path="/invoices" element={<InvoicesPage />} />

              <Route path="/delivery-orders" element={<DeliveryOrdersPage />} />
              <Route path="/dealer-orders" element={<DealerOrdersPage />} />
              <Route path="/dealer-orders/new" element={<DealerOrderDetailPage />} />
              <Route path="/dealer-orders/:orderNo" element={<DealerOrderDetailPage />} />

              <Route path="/masters/customers" element={<MasterDataPage resource="customers" />} />
              <Route path="/masters/models" element={<MasterDataPage resource="models" />} />
              <Route path="/masters/colors" element={<MasterDataPage resource="colors" />} />
              <Route path="/masters/dealers" element={<MasterDataPage resource="dealers" />} />
              <Route path="/masters/sales-reps" element={<MasterDataPage resource="sales-reps" />} />
              <Route path="/masters/price-rules" element={<MasterDataPage resource="price-rules" />} />
              <Route path="/masters/promotions" element={<MasterDataPage resource="promotions" />} />
              <Route path="/masters/vins" element={<MasterDataPage resource="vins" />} />
              <Route path="/masters/warehouses" element={<MasterDataPage resource="warehouses" />} />
              <Route path="/masters/transporters" element={<MasterDataPage resource="transporters" />} />
              <Route path="/masters/banks" element={<MasterDataPage resource="banks" />} />
              <Route path="/masters/payment-methods" element={<MasterDataPage resource="payment-methods" />} />
              <Route path="/masters/invoice-series" element={<MasterDataPage resource="invoice-series" />} />

              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </AppShell>
          <SalesCopilotMount />
        </BrowserRouter>
      </VinaPageExportProvider>
    </AuthProvider>
  );
};

export default App;
