import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Car, CheckCircle2, Clock, DollarSign, FileText, TrendingUp, Users } from 'lucide-react';
import { apiFetch, downloadBinary, fmtM, fmtMoney, fmtDT } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';
import { VinaPageExportProvider, VinaWorkflowMap, useVinaPageExport } from '../vinacore-ui/index.js';

export const DashboardPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const navigate = useNavigate();
  const [stats, setStats] = useState<any>(null);
  const [doStats, setDoStats] = useState<any>(null);
  const [dealerStats, setDealerStats] = useState<any>(null);
  const [recentOrders, setRecentOrders] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);

  useVinaPageExport({
    title: 'Tổng quan Điều hành Bán hàng O2C',
    onExportExcel: () => downloadBinary('/api/v1/export/sales.xlsx', 'minisales-bao-cao-ban-hang.xlsx', () => openLogin()),
    onExportPdf: () => downloadBinary('/api/v1/export/sales.pdf', 'minisales-bao-cao-ban-hang.pdf', () => openLogin()),
  }, [openLogin]);

  useEffect(() => {
    setLoading(true);
    Promise.all([
      apiFetch('/api/stats', {}, () => openLogin()),
      apiFetch('/api/delivery-orders/stats', {}, () => openLogin()),
      apiFetch('/api/dealer-orders/stats', {}, () => openLogin()),
      apiFetch('/api/orders?page=1&pageSize=8', {}, () => openLogin()),
    ])
      .then(([s, d, dl, ord]) => {
        setStats(s);
        setDoStats(d);
        setDealerStats(dl);
        setRecentOrders(ord.items || []);
      })
      .catch((e: Error) => showFlash(false, e.message))
      .finally(() => setLoading(false));
  }, [openLogin, showFlash]);

  if (loading) return <div className="card muted">Đang tải dữ liệu điều hành...</div>;

  const byModel: { model: string; count: number; revenue: number }[] = stats?.byModel || [];
  const maxRev = Math.max(1, ...byModel.map((m) => m.revenue));

  const approvePending = (stats?.pendingQuoteApprovals || 0) + (stats?.dealerCreditHold || 0);
  const vinPending = (stats?.ordersAwaitingVin || 0) + (stats?.vinsPdiFailed || 0);
  const financeActive = (stats?.doPending || 0) + (stats?.bankLoansOpen || 0);

  const workflowSteps = [
    {
      id: 'B1',
      stepNo: 1,
      phase: 'input',
      title: 'Tiếp nhận Lead & Hồ sơ Khách hàng',
      subtitle: 'Ghi nhận nhu cầu xe, phân công TVBH & quản lý khách hàng',
      role: 'TVBH',
      count: stats?.leadsActive ?? stats?.leads ?? 0,
      countLabel: 'Lead mở',
      status: 'ok',
      route: '/leads',
    },
    {
      id: 'B2',
      stepNo: 2,
      phase: 'input',
      title: 'Lập Báo giá & Dự toán Lăn bánh',
      subtitle: 'Báo giá đa dòng, dự toán LPTB 2026 & so sánh trả góp NH',
      role: 'TVBH',
      count: stats?.quotations ?? 0,
      countLabel: 'Báo giá',
      status: 'ok',
      route: '/quotations',
      passLabel: 'Ký HĐ & Thu Cọc',
      passRoute: '/contracts',
      failLabel: 'Duyệt CK >10%',
      failRoute: '/approvals',
    },
    {
      id: 'B3',
      stepNo: 3,
      phase: 'approve',
      title: 'Duyệt Chiết khấu & Hạn mức Đại lý',
      subtitle: 'Kiểm soát CK >10%, duyệt hạn mức C1/C2 & giải tỏa CreditHold',
      role: 'TPKD',
      pendingCount: approvePending,
      countLabel: 'chờ duyệt',
      status: approvePending > 0 ? 'warn' : 'ok',
      route: '/approvals',
      passLabel: 'HĐMB & Thu Cọc',
      passRoute: '/contracts',
      failLabel: 'Cảnh báo SLA / ĐL',
      failRoute: '/sla-alerts',
    },
    {
      id: 'B4',
      stepNo: 4,
      phase: 'process',
      title: 'Ký Hợp đồng & Thu Cọc',
      subtitle: 'Ký HĐMB, sinh SalesOrder & thu tiền cọc qua VietQR/NH',
      role: 'Kế toán',
      count: (stats?.contractsPending || 0) + (stats?.draft || 0) + (stats?.signed || 0),
      countLabel: 'HĐ/Cọc',
      status: 'ok',
      route: '/contracts',
    },
    {
      id: 'B5',
      stepNo: 5,
      phase: 'process',
      title: 'Phân bổ VIN & Kiểm tra PDI',
      subtitle: 'Ghép số khung sẵn sàng & khóa xuất khi PDI chưa Passed',
      role: 'Điều phối',
      pendingCount: vinPending,
      countLabel: 'chờ VIN/PDI',
      status: (stats?.vinsPdiFailed || 0) > 0 ? 'danger' : vinPending > 0 ? 'warn' : 'ok',
      route: '/vin-allocation',
      passLabel: 'Lệnh Giao xe DO',
      passRoute: '/delivery-orders',
      failLabel: 'Kho VIN / PDI',
      failRoute: '/masters/vins',
    },
    {
      id: 'B6',
      stepNo: 6,
      phase: 'finance',
      title: 'Lệnh Giao xe (DO), Vay NH & HĐĐT',
      subtitle: 'Xuất lệnh DO, giải ngân bảo lãnh NH & phát hành HĐĐT TT78',
      role: 'Kế toán',
      count: financeActive,
      countLabel: 'DO/NH mở',
      status: financeActive > 0 ? 'warn' : 'ok',
      route: '/delivery-orders',
      passLabel: 'Báo cáo P&L',
      passRoute: '/reports/bi',
      failLabel: 'Phiếu Hoàn tiền',
      failRoute: '/refunds',
    },
    {
      id: 'B7',
      stepNo: 7,
      phase: 'done',
      title: 'Bàn giao Xe & Báo cáo Doanh thu P&L',
      subtitle: 'Đóng hồ sơ giao xe, phân tích biên lãi gộp & công nợ AR',
      role: 'Quản lý',
      count: stats?.delivered ?? 0,
      countLabel: 'xe giao',
      status: 'ok',
      route: '/reports/bi',
    },
  ];

  return (
    <div>
      <VinaWorkflowMap
        title="Luồng Nghiệp vụ Bán xe Ô tô O2C (7 Bước Chuẩn Enterprise)"
        subtitle="Theo dõi số lượng hồ sơ sống theo từng khâu · Lọc theo vai trò hoặc bấm 1 lần để vào đúng màn hình xử lý."
        steps={workflowSteps}
        activeStepId="B1"
        onSelectStep={(step: any) => step?.route && navigate(step.route)}
      />

      <div className="card" style={{ padding: '12px 16px', display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 10 }}>
        <div>
          <strong style={{ fontSize: 15 }}>Trung tâm Điều hành Lead-to-Cash &amp; Phân phối Đại lý</strong>
          <div className="muted" style={{ fontSize: 12 }}>
            Lead → Qualified → Báo giá (Guard CK &gt;10%) → HĐMB → Đơn bán → DO/VIN → Hóa đơn TT78 → Đóng hồ sơ
          </div>
        </div>
        <div className="row">
          <button type="button" className="btn sm ghost" onClick={() => navigate('/reports/bi')}>
            Mở Báo cáo BI →
          </button>
        </div>
      </div>

      <div className="kpi-grid">
        <div className="kpi" onClick={() => navigate('/orders')}>
          <div className="kpi-top">
            <span className="kpi-label">Doanh thu đã bàn giao</span>
            <span className="kpi-icon"><DollarSign size={16} /></span>
          </div>
          <div className="kpi-val">{fmtM(stats?.revenueDelivered)}</div>
          <div className="kpi-sub">{stats?.delivered || 0} xe đã giao / đóng hồ sơ</div>
        </div>

        <div className="kpi" onClick={() => navigate('/orders')}>
          <div className="kpi-top">
            <span className="kpi-label">Công nợ phải thu (AR)</span>
            <span className="kpi-icon"><Clock size={16} /></span>
          </div>
          <div className="kpi-val">{fmtM(stats?.totalReceivable)}</div>
          <div className="kpi-sub">Đặt cọc: {stats?.deposited || 0} · Đủ tiền: {stats?.paid || 0}</div>
        </div>

        <div className="kpi" onClick={() => navigate('/leads')}>
          <div className="kpi-top">
            <span className="kpi-label">Phễu Lead → Báo giá</span>
            <span className="kpi-icon"><Users size={16} /></span>
          </div>
          <div className="kpi-val">{stats?.leads || 0} / {stats?.quotations || 0}</div>
          <div className="kpi-sub">{stats?.pendingQuoteApprovals || 0} báo giá chờ duyệt CK &gt;10%</div>
        </div>

        <div className="kpi" onClick={() => navigate('/delivery-orders')}>
          <div className="kpi-top">
            <span className="kpi-label">Lệnh giao xe (DO)</span>
            <span className="kpi-icon"><Car size={16} /></span>
          </div>
          <div className="kpi-val">{doStats?.total || 0}</div>
          <div className="kpi-sub">Chờ duyệt: {doStats?.pending || 0} · Đã duyệt: {doStats?.approved || 0}</div>
        </div>

        <div className="kpi" onClick={() => navigate('/dealer-orders')}>
          <div className="kpi-top">
            <span className="kpi-label">Đơn Đại lý B2B (C2)</span>
            <span className="kpi-icon"><TrendingUp size={16} /></span>
          </div>
          <div className="kpi-val">{fmtM(dealerStats?.totalAmount)}</div>
          <div className="kpi-sub">Chốt C2: {dealerStats?.approved2 || 0} / {dealerStats?.total || 0} đơn</div>
        </div>

        <div className="kpi" onClick={() => navigate('/invoices')}>
          <div className="kpi-top">
            <span className="kpi-label">HĐĐT TT78 &amp; HĐMB</span>
            <span className="kpi-icon"><CheckCircle2 size={16} /></span>
          </div>
          <div className="kpi-val">{stats?.invoices || 0} / {stats?.contracts || 0}</div>
          <div className="kpi-sub">Hóa đơn đã phát hành / HĐMB</div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Doanh số xác nhận theo Dòng xe (Loại trừ Nháp &amp; Hủy)</h3>
            <span className="muted">Đơn vị: VNĐ</span>
          </div>
          {byModel.length === 0 ? (
            <div className="muted">Chưa có dữ liệu dòng xe.</div>
          ) : (
            <svg width="100%" height={Math.max(200, byModel.slice(0, 8).length * 32)} viewBox={`0 0 600 ${Math.max(200, byModel.slice(0, 8).length * 32)}`}>
              {byModel.slice(0, 8).map((m, i) => {
                const y = i * 32 + 8;
                const w = Math.max(12, Math.round((m.revenue / maxRev) * 320));
                return (
                  <g key={m.model} transform={`translate(0, ${y})`}>
                    <text x="0" y="16" fontSize="11.5" fill="#334155" fontWeight="600">
                      {m.model.length > 24 ? m.model.slice(0, 23) + '…' : m.model}
                    </text>
                    <rect x="175" y="4" width={w} height="18" rx="4" fill="#1d4ed8" opacity="0.88" />
                    <text x={182 + w} y="16" fontSize="11" fill="#0f172a" fontWeight="700">
                      {fmtM(m.revenue)} ({m.count} xe)
                    </text>
                  </g>
                );
              })}
            </svg>
          )}
        </div>

        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Truy cập nhanh Danh mục &amp; Nghiệp vụ</h3>
          </div>
          <div className="form-grid" style={{ gap: 10 }}>
            <button type="button" className="btn ghost" onClick={() => navigate('/leads')}><Users size={15} /> Quản lý Lead</button>
            <button type="button" className="btn ghost" onClick={() => navigate('/quotations')}><FileText size={15} /> Báo giá &amp; Duyệt CK</button>
            <button type="button" className="btn ghost" onClick={() => navigate('/contracts')}><FileText size={15} /> Hợp đồng mua bán</button>
            <button type="button" className="btn ghost" onClick={() => navigate('/masters/customers')}>Master Khách hàng</button>
            <button type="button" className="btn ghost" onClick={() => navigate('/masters/models')}>Master Dòng xe</button>
            <button type="button" className="btn ghost" onClick={() => navigate('/masters/dealers')}>Master Đại lý</button>
            <button type="button" className="btn ghost" onClick={() => navigate('/masters/sales-reps')}>Master TVBH &amp; HH</button>
            <button type="button" className="btn ghost" onClick={() => navigate('/masters/price-rules')}>Master Bảng giá</button>
            <button type="button" className="btn ghost" onClick={() => navigate('/masters/vins')}>Master Kho VIN</button>
          </div>
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h3 className="card-title">Hợp đồng bán hàng gần nhất</h3>
          <button type="button" className="btn xs ghost" onClick={() => navigate('/orders')}>Xem tất cả →</button>
        </div>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã HĐ</th>
                <th>Khách hàng</th>
                <th>Dòng xe</th>
                <th>Đại lý / Kênh</th>
                <th>VIN</th>
                <th className="right">Giá trị ròng</th>
                <th className="right">Đã thu</th>
                <th>Trạng thái</th>
                <th>Ngày tạo</th>
              </tr>
            </thead>
            <tbody>
              {recentOrders.map((o) => (
                <tr key={o.code} className="clickable" onClick={() => navigate(`/orders/${encodeURIComponent(o.code)}`)}>
                  <td className="mono">{o.code}</td>
                  <td><strong>{o.customerName}</strong></td>
                  <td>{o.model}</td>
                  <td>{o.dealerCode} · <span className="muted">{o.channel}</span></td>
                  <td className="mono">{o.vin || '—'}</td>
                  <td className="right tnum">{fmtMoney(o.netPrice)}</td>
                  <td className="right tnum">{fmtMoney(o.paid)}</td>
                  <td><StatusBadge status={o.status} /></td>
                  <td className="muted">{fmtDT(o.createdAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
};
