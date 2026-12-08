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

export const App: React.FC = () => {
  return (
    <AuthProvider>
      <BrowserRouter>
        <AppShell>
          <Routes>
            <Route path="/" element={<DashboardPage />} />
            <Route path="/reports/bi" element={<BiReportsPage />} />
            <Route path="/audit" element={<AuditLogsPage />} />

            <Route path="/leads" element={<LeadsPage />} />
            <Route path="/quotations" element={<QuotationsPage />} />
            <Route path="/contracts" element={<ContractsPage />} />
            <Route path="/orders" element={<OrdersPage />} />
            <Route path="/invoices" element={<InvoicesPage />} />

            <Route path="/delivery-orders" element={<DeliveryOrdersPage />} />
            <Route path="/dealer-orders" element={<DealerOrdersPage />} />

            <Route path="/masters/customers" element={<MasterDataPage resource="customers" />} />
            <Route path="/masters/models" element={<MasterDataPage resource="models" />} />
            <Route path="/masters/dealers" element={<MasterDataPage resource="dealers" />} />
            <Route path="/masters/sales-reps" element={<MasterDataPage resource="sales-reps" />} />
            <Route path="/masters/price-rules" element={<MasterDataPage resource="price-rules" />} />
            <Route path="/masters/vins" element={<MasterDataPage resource="vins" />} />

            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </AppShell>
      </BrowserRouter>
    </AuthProvider>
  );
};

export default App;
