import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Car, CheckCircle2, Clock, DollarSign, FileSpreadsheet, FileText, Printer, TrendingUp, Users } from 'lucide-react';
import { apiFetch, downloadBinary, fmtM, fmtMoney, fmtDT } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';

export const DashboardPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const navigate = useNavigate();
  const [stats, setStats] = useState<any>(null);
  const [doStats, setDoStats] = useState<any>(null);
  const [dealerStats, setDealerStats] = useState<any>(null);
  const [recentOrders, setRecentOrders] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);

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

  return (
    <div>
      <div className="card" style={{ padding: '12px 16px', display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 10 }}>
        <div>
          <strong style={{ fontSize: 15 }}>Trung tâm Điều hành Lead-to-Cash &amp; Phân phối Đại lý</strong>
          <div className="muted" style={{ fontSize: 12 }}>
            Lead → Qualified → Báo giá (Guard CK &gt;10%) → HĐMB → Đơn bán → DO/VIN → Hóa đơn TT78 → Đóng hồ sơ
          </div>
        </div>
        <div className="row">
          <button
            type="button"
            className="btn sm teal"
            onClick={() => downloadBinary('/api/v1/export/sales.xlsx', 'minisales-bao-cao-ban-hang.xlsx', () => openLogin())}
          >
            <FileSpreadsheet size={14} /> Xuất Excel (.xlsx)
          </button>
          <button
            type="button"
            className="btn sm"
            onClick={() => downloadBinary('/api/v1/export/sales.pdf', 'minisales-bao-cao-ban-hang.pdf', () => openLogin())}
          >
            <Printer size={14} /> In / Tải PDF
          </button>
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
                <tr key={o.code} className="clickable" onClick={() => navigate('/orders')}>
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
