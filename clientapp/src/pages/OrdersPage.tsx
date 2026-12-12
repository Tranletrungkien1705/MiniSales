import React, { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { ArrowRight, Plus } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const OrdersPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const navigate = useNavigate();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [q, setQ] = useState('');

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      if (q.trim()) qs.set('q', q.trim());
      const r = await apiFetch<any>(`/api/orders?${qs}`, {}, () => openLogin());
      setRows(r.items || []);
      setTotalCount(r.totalCount || r.count || 0);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  useEffect(() => {
    void load(page, pageSize);
  }, [page, pageSize, status]);

  useVinaPageExport(
    {
      title: 'Đơn Bán hàng & Thu tiền (SalesOrder)',
      onExportExcel: () =>
        exportCurrentTable(
          'xlsx',
          'Đơn Bán hàng và Thu tiền (SalesOrder)',
          ['Mã Đơn', 'Khách hàng', 'SĐT', 'Dòng xe', 'Đại lý', 'Kênh', 'Số khung VIN', 'Giá trị ròng', 'Đã thu', 'Còn phải thu', 'Trạng thái', 'Ngày tạo'],
          rows.map((r) => [r.code, r.customerName, r.phone, r.model, r.dealerCode, r.channel, r.vin || '', r.netPrice, r.paid, r.outstanding, r.status, fmtDT(r.createdAt)]),
          () => openLogin()
        ),
      onExportPdf: () =>
        exportCurrentTable(
          'pdf',
          'DANH SÁCH ĐƠN BÁN HÀNG & THU TIỀN (SALESORDER)',
          ['Mã Đơn', 'Khách hàng', 'Dòng xe / VIN', 'Giá trị ròng', 'Đã thu', 'Còn nợ', 'Trạng thái'],
          rows.map((r) => [r.code, `${r.customerName} (${r.phone})`, `${r.model}${r.vin ? ` · ${r.vin}` : ''}`, fmtMoney(r.netPrice), fmtMoney(r.paid), fmtMoney(r.outstanding), r.status]),
          () => openLogin()
        ),
    },
    [rows, openLogin]
  );

  const cols: ColumnDef<any>[] = [
    {
      key: 'code',
      title: 'Mã Đơn',
      render: (r) => (
        <Link to={`/orders/${encodeURIComponent(r.code)}`} className="mono" style={{ color: 'var(--brand)', fontWeight: 700, textDecoration: 'none' }} onClick={(e) => e.stopPropagation()}>
          {r.code}
        </Link>
      ),
    },
    { key: 'customer', title: 'Khách hàng', render: (r) => <><strong>{r.customerName}</strong><div className="muted">{r.phone}</div></> },
    { key: 'model', title: 'Dòng xe / Kênh', render: (r) => <><strong>{r.model}</strong><div className="muted">{r.dealerCode} · {r.channel}</div></> },
    { key: 'vin', title: 'Số khung VIN', render: (r) => <span className="mono">{r.vin || 'Chưa gán'}</span> },
    { key: 'netPrice', title: 'Giá trị ròng', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.netPrice)}</span> },
    { key: 'paid', title: 'Đã thu', align: 'right', render: (r) => <span className="tnum" style={{ color: 'var(--ok)', fontWeight: 600 }}>{fmtMoney(r.paid)}</span> },
    { key: 'outstanding', title: 'Còn phải thu', align: 'right', render: (r) => <span className="tnum" style={{ color: r.outstanding > 0 ? 'var(--err)' : 'var(--muted)' }}>{fmtMoney(r.outstanding)}</span> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'createdAt', title: 'Ngày tạo', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
    {
      key: 'open',
      title: 'Hồ sơ',
      align: 'right',
      render: (r) => (
        <Link className="btn xs ghost" to={`/orders/${encodeURIComponent(r.code)}`} onClick={(e) => e.stopPropagation()}>
          Chi tiết <ArrowRight size={12} />
        </Link>
      ),
    },
  ];

  return (
    <div className="card" data-no-row-detail="true">
      <div className="card-header">
        <div>
          <h2 className="card-title">Đơn Bán hàng &amp; Thu tiền (SalesOrder)</h2>
          <div className="muted">Draft → Signed → Deposited → BankPending → Paid → Delivered (qua DO) → Closed | Bấm vào dòng để mở không gian chi tiết toàn trang</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm" onClick={() => navigate('/orders/new')}>
            <Plus size={14} /> Tạo Đơn bán mới
          </button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả trạng thái</option>
            <option value="Draft">Draft (Nháp)</option>
            <option value="Signed">Signed (Đã ký)</option>
            <option value="Deposited">Deposited (Đã đặt cọc)</option>
            <option value="BankPending">BankPending (Chờ giải ngân NH)</option>
            <option value="Paid">Paid (Thanh toán đủ)</option>
            <option value="Delivered">Delivered (Đã bàn giao)</option>
            <option value="Closed">Closed (Đã đóng hồ sơ)</option>
            <option value="CancelRequested">CancelRequested (Chờ duyệt hủy)</option>
            <option value="Cancelled">Cancelled (Đã hủy)</option>
            <option value="ReturnRequested">ReturnRequested (Chờ hoàn hàng)</option>
            <option value="Returned">Returned (Đã hoàn kho)</option>
          </select>
        </div>
        <div className="f-item">
          <label>Tìm kiếm</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && load(1, pageSize)} placeholder="Mã đơn, Khách hàng, VIN, Dòng xe..." />
        </div>
        <button type="button" className="btn sm" onClick={() => { setPage(1); void load(1, pageSize); }}>Lọc dữ liệu</button>
      </div>

      <DataGrid
        rows={rows}
        columns={cols}
        page={page}
        pageSize={pageSize}
        totalCount={totalCount}
        onPageChange={setPage}
        onPageSizeChange={(s) => { setPageSize(s); setPage(1); }}
        onRowClick={(r) => navigate(`/orders/${encodeURIComponent(r.code)}`)}
        rowKey={(r) => r.code}
      />
    </div>
  );
};
