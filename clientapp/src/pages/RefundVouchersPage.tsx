import React, { useEffect, useState } from 'react';
import { FileSpreadsheet, Printer, RotateCcw } from 'lucide-react';
import { apiFetch, downloadBinary, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';

export const RefundVouchersPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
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
      const r = await apiFetch<any>(`/api/v1/refunds?${qs}`, {}, () => openLogin());
      setRows(r.items || []);
      setTotalCount(r.totalCount || 0);
    } catch (e: any) { showFlash(false, e.message); }
  };

  useEffect(() => { void load(page, pageSize); }, [page, pageSize, status]);

  const act = async (voucherNo: string, action: 'Approve' | 'Pay' | 'Reject') => {
    try {
      await apiFetch(`/api/v1/refunds/${encodeURIComponent(voucherNo)}/action`, {
        method: 'POST',
        body: JSON.stringify({ action, methodCode: 'BankTransfer' }),
      }, () => openLogin());
      showFlash(true, `Đã xử lý phiếu chi ${voucherNo} (${action})`);
      await load(page, pageSize);
    } catch (e: any) { showFlash(false, e.message); }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'voucherNo', title: 'Số Phiếu chi', render: (r) => <><span className="mono">{r.voucherNo}</span><div className="muted">HĐ: {r.orderCode}</div></> },
    { key: 'customer', title: 'Khách hàng', render: (r) => <><strong>{r.customerName}</strong><div className="muted">{r.reason}</div></> },
    { key: 'paid', title: 'Đã nộp', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.paidTotal)}</span> },
    { key: 'forfeit', title: 'Phạt hủy cọc', align: 'right', render: (r) => <span className="tnum" style={{ color: 'var(--warn)' }}>{fmtMoney(r.forfeitFee)}</span> },
    { key: 'refund', title: 'Số tiền hoàn trả', align: 'right', render: (r) => <strong className="tnum" style={{ color: 'var(--err)' }}>{fmtMoney(r.refundAmount)}</strong> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'createdAt', title: 'Ngày lập', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
    {
      key: 'actions', title: 'Phê duyệt Chi', render: (r) => (
        <div className="row" style={{ gap: 5 }}>
          {r.status === 'Pending' && <button type="button" className="btn xs primary" onClick={() => act(r.voucherNo, 'Approve')}>Duyệt chi</button>}
          {(r.status === 'Pending' || r.status === 'Approved') && <button type="button" className="btn xs success" onClick={() => act(r.voucherNo, 'Pay')}>Chi hoàn &amp; Hủy HĐ</button>}
          {r.status === 'Pending' && <button type="button" className="btn xs danger" onClick={() => act(r.voucherNo, 'Reject')}>Từ chối</button>}
        </div>
      ),
    },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title"><RotateCcw size={16} style={{ verticalAlign: 'text-bottom' }} /> Phiếu chi Hoàn cọc &amp; Thanh lý Hợp đồng (Refund Vouchers)</h2>
          <div className="muted">Pending → Approved → Paid (tự chốt hủy HĐ, nhả VIN về kho &amp; đóng DO liên quan) | Rejected</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm teal" onClick={() => downloadBinary('/api/v1/export/sales.xlsx', 'minisales-bao-cao-ban-hang.xlsx', () => openLogin())}><FileSpreadsheet size={14} /> Xuất Excel (.xlsx)</button>
          <button type="button" className="btn sm ghost" onClick={() => downloadBinary('/api/v1/export/sales.pdf', 'minisales-bao-cao-ban-hang.pdf', () => openLogin())}><Printer size={14} /> In / Tải PDF</button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Pending">Pending (Chờ duyệt)</option>
            <option value="Approved">Approved (Đã duyệt chi)</option>
            <option value="Paid">Paid (Đã chi hoàn)</option>
            <option value="Rejected">Rejected (Từ chối)</option>
          </select>
        </div>
        <div className="f-item"><label>Tìm kiếm</label><input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Số phiếu, Mã HĐ, Khách hàng..." /></div>
        <button type="button" className="btn sm" onClick={() => { setPage(1); void load(1, pageSize); }}>Lọc</button>
      </div>

      <DataGrid rows={rows} columns={cols} page={page} pageSize={pageSize} totalCount={totalCount} onPageChange={setPage} onPageSizeChange={(s) => { setPageSize(s); setPage(1); }} rowKey={(r) => r.voucherNo} />
    </div>
  );
};
