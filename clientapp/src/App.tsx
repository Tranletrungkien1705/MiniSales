import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider } from './context/AuthContext';
import { AppShell } from './components/AppShell';
import { DashboardPage } from './pages/DashboardPage';
import { BiReportsPage } from './pages/BiReportsPage';
import { AuditLogsPage } from './pages/AuditLogsPage';
import { LeadsPage } from './pages/LeadsPage';
import { QuotationsPage } from './pages/QuotationsPage';
import { ContractsPage } from './pages/ContractsPage';
import { OrdersPage } from './pages/OrdersPage';
import { DeliveryOrdersPage } from './pages/DeliveryOrdersPage';
import { DealerOrdersPage } from './pages/DealerOrdersPage';
import { InvoicesPage } from './pages/InvoicesPage';
import { MasterDataPage } from './pages/MasterDataPage';
import { BankLoansPage } from './pages/BankLoansPage';
import { RefundVouchersPage } from './pages/RefundVouchersPage';
import { SlaAlertsPage } from './pages/SlaAlertsPage';

export const App: React.FC = () => {
  return (
    <AuthProvider>
      <BrowserRouter>
        <AppShell>
          <Routes>
            <Route path="/" element={<DashboardPage />} />
            <Route path="/reports/bi" element={<BiReportsPage />} />
            <Route path="/sla-alerts" element={<SlaAlertsPage />} />
            <Route path="/audit" element={<AuditLogsPage />} />

            <Route path="/leads" element={<LeadsPage />} />
            <Route path="/quotations" element={<QuotationsPage />} />
            <Route path="/contracts" element={<ContractsPage />} />
            <Route path="/orders" element={<OrdersPage />} />
            <Route path="/bank-loans" element={<BankLoansPage />} />
            <Route path="/refunds" element={<RefundVouchersPage />} />
            <Route path="/invoices" element={<InvoicesPage />} />

            <Route path="/delivery-orders" element={<DeliveryOrdersPage />} />
            <Route path="/dealer-orders" element={<DealerOrdersPage />} />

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
      </BrowserRouter>
    </AuthProvider>
  );
};

export default App;
