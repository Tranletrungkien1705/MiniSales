import React, { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { ArrowRight, Plus } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const DealerOrdersPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const navigate = useNavigate();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [dealer, setDealer] = useState('');

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      if (dealer.trim()) qs.set('dealer', dealer.trim());
      const r = await apiFetch<any>(`/api/dealer-orders?${qs}`, {}, () => openLogin());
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
      title: 'Đơn Đặt hàng Đại lý B2B',
      onExportExcel: () =>
        exportCurrentTable(
          'xlsx',
          'Đơn Đặt hàng Đại lý B2B',
          ['Số Đơn ĐL', 'Mã ĐL', 'Tên Đại lý', 'Loại đơn', 'Tháng đặt', 'Chính sách', 'Tổng SL (xe)', 'Tổng giá trị (đ)', 'Trạng thái', 'Ngày lập'],
          rows.map((r) => [r.orderNo, r.dealerCode, r.dealerName, r.orderType, r.orderMonth, r.salesPolicyCode || 'STANDARD', r.totalQuantity, r.totalAmount, r.status, fmtDT(r.createdAt)]),
          () => openLogin()
        ),
      onExportPdf: () =>
        exportCurrentTable(
          'pdf',
          'DANH SÁCH ĐƠN ĐẶT HÀNG ĐẠI LÝ B2B',
          ['Số Đơn ĐL', 'Đại lý', 'Loại / Tháng', 'Chính sách', 'SL', 'Tổng giá trị', 'Trạng thái'],
          rows.map((r) => [r.orderNo, `${r.dealerCode} - ${r.dealerName}`, `${r.orderType} · ${r.orderMonth}`, r.salesPolicyCode || 'STANDARD', r.totalQuantity, fmtMoney(r.totalAmount), r.status]),
          () => openLogin()
        ),
    },
    [rows, openLogin]
  );

  const cols: ColumnDef<any>[] = [
    {
      key: 'orderNo',
      title: 'Số Đơn ĐL',
      render: (r) => (
        <Link to={`/dealer-orders/${encodeURIComponent(r.orderNo)}`} className="mono" style={{ color: 'var(--brand)', fontWeight: 700, textDecoration: 'none' }} onClick={(e) => e.stopPropagation()}>
          {r.orderNo}
        </Link>
      ),
    },
    { key: 'dealer', title: 'Đại lý', render: (r) => <><strong>{r.dealerName}</strong><div className="mono">{r.dealerCode}</div></> },
    { key: 'type', title: 'Loại / Tháng', render: (r) => <><span className="badge secondary">{r.orderType}</span> <span className="mono">{r.orderMonth}</span></> },
    { key: 'policy', title: 'Chính sách', render: (r) => <span className="badge primary">{r.salesPolicyCode || 'STANDARD'}</span> },
    { key: 'qty', title: 'Tổng SL', align: 'right', render: (r) => <strong className="tnum">{r.totalQuantity} xe</strong> },
    { key: 'amount', title: 'Tổng giá trị', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.totalAmount)}</strong> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'createdAt', title: 'Ngày lập', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
    {
      key: 'open',
      title: 'Hồ sơ',
      align: 'right',
      render: (r) => (
        <Link className="btn xs ghost" to={`/dealer-orders/${encodeURIComponent(r.orderNo)}`} onClick={(e) => e.stopPropagation()}>
          Chi tiết <ArrowRight size={12} />
        </Link>
      ),
    },
  ];

  return (
    <div className="card" data-no-row-detail="true">
      <div className="card-header">
        <div>
          <h2 className="card-title">Đơn Đặt hàng Đại lý B2B (Wholesale Plan &amp; Unplan)</h2>
          <div className="muted">Pending → CreditHold / Approved1 → Approved2 → VinAllocated → Dispatched → Completed | Bấm vào dòng để điều phối &amp; phân bổ VIN</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm" onClick={() => navigate('/dealer-orders/new')}>
            <Plus size={14} /> Tạo Đơn Đại lý đa dòng
          </button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Pending">Pending (Chờ duyệt C1)</option>
            <option value="CreditHold">CreditHold (Vượt hạn mức TD)</option>
            <option value="Approved1">Approved1 (Duyệt C1)</option>
            <option value="Approved2">Approved2 (Chốt C2)</option>
            <option value="VinAllocated">VinAllocated (Đã gán VIN)</option>
            <option value="Dispatched">Dispatched (Đang xuất B2B)</option>
            <option value="Completed">Completed (Hoàn tất)</option>
            <option value="Rejected">Rejected (Từ chối)</option>
            <option value="Cancelled">Cancelled (Đã hủy)</option>
          </select>
        </div>
        <div className="f-item">
          <label>Mã Đại lý</label>
          <input value={dealer} onChange={(e) => setDealer(e.target.value)} onKeyDown={(e) => e.key === 'Enter' && load(1, pageSize)} placeholder="VN001, OMNI-HN..." />
        </div>
        <button type="button" className="btn sm" onClick={() => { setPage(1); void load(1, pageSize); }}>Lọc</button>
      </div>

      <DataGrid
        rows={rows}
        columns={cols}
        page={page}
        pageSize={pageSize}
        totalCount={totalCount}
        onPageChange={setPage}
        onPageSizeChange={(s) => { setPageSize(s); setPage(1); }}
        onRowClick={(r) => navigate(`/dealer-orders/${encodeURIComponent(r.orderNo)}`)}
        rowKey={(r) => r.orderNo}
      />
    </div>
  );
};
