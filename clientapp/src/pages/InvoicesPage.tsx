import React, { useEffect, useState } from 'react';
import { FileCode2 } from 'lucide-react';
import { apiFetch, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { XmlTt78Modal } from '../components/XmlTt78Modal';

export const InvoicesPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [q, setQ] = useState('');
  const [xmlInv, setXmlInv] = useState<string | null>(null);
  const [cancelModal, setCancelModal] = useState<{ invoiceNo: string; reason: string } | null>(null);

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      if (q.trim()) qs.set('q', q.trim());
      const r = await apiFetch<any>(`/api/invoices?${qs}`, {}, () => openLogin());
      setRows(r.items || []);
      setTotalCount(r.totalCount || r.count || 0);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  useEffect(() => {
    void load(page, pageSize);
  }, [page, pageSize, status]);

  const handleCancel = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!cancelModal) return;
    try {
      await apiFetch(`/api/v1/invoices/${encodeURIComponent(cancelModal.invoiceNo)}/cancel`, {
        method: 'POST',
        body: JSON.stringify({ reason: cancelModal.reason }),
      }, () => openLogin());
      showFlash(true, `Đã hủy hóa đơn ${cancelModal.invoiceNo}`);
      setCancelModal(null);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'invoiceNo', title: 'Số Hóa đơn', render: (r) => <><span className="mono">{r.invoiceNo}</span><div className="muted">{r.templateCode}/{r.seriesCode}</div></> },
    { key: 'orderCode', title: 'Mã Đơn', render: (r) => <span className="mono">{r.orderCode}</span> },
    { key: 'customer', title: 'Khách hàng / MST', render: (r) => <><strong>{r.customerName}</strong><div className="muted">MST: {r.taxCode || '—'} · {r.address || '—'}</div></> },
    { key: 'model', title: 'Xe / VIN', render: (r) => <>{r.model}<div className="mono">{r.vin || '—'}</div></> },
    { key: 'vat', title: 'Tiền hàng / VAT', align: 'right', render: (r) => <><div className="tnum">{fmtMoney(r.subtotal)}</div><div className="muted">VAT {r.vatRate}%: {fmtMoney(r.vatAmount)}</div></> },
    { key: 'total', title: 'Tổng thanh toán', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.totalAmount)}</strong> },
    { key: 'cqt', title: 'Mã CQT / Trạng thái', render: (r) => <><StatusBadge status={r.status} /><div className="mono muted">{r.cqtCode || 'Chưa cấp mã'}</div></> },
    { key: 'issuedAt', title: 'Ngày phát hành', render: (r) => <span className="muted">{fmtDT(r.issuedAt)}</span> },
    {
      key: 'actions',
      title: 'TT78 / Hilo',
      render: (r) => (
        <div className="row" style={{ gap: 5 }}>
          <button type="button" className="btn xs teal" onClick={() => setXmlInv(r.invoiceNo)}>
            <FileCode2 size={12} /> XML TT78 / Hilo
          </button>
          {r.status === 'Issued' && (
            <button type="button" className="btn xs danger" onClick={() => setCancelModal({ invoiceNo: r.invoiceNo, reason: '' })}>Hủy</button>
          )}
        </div>
      ),
    },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Hóa đơn Điện tử GTGT (Chuẩn TT78 2.1.0 &amp; Hilo CQT)</h2>
          <div className="muted">Hỗ trợ thuế suất 0%/5%/8%/10%, đọc số tiền bằng chữ &lt;TgTTTBChu&gt;, kiểm định 12 tiêu chí XML TT78</div>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Issued">Issued (Đã phát hành)</option>
            <option value="Cancelled">Cancelled (Đã hủy)</option>
          </select>
        </div>
        <div className="f-item">
          <label>Tìm kiếm</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Số HĐ, Mã Đơn, Khách hàng..." />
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
        rowKey={(r) => r.invoiceNo}
      />

      <XmlTt78Modal invoiceNo={xmlInv} onClose={() => setXmlInv(null)} onUpdated={() => void load(page, pageSize)} />

      {cancelModal && (
        <div className="modal-bg" onClick={(e) => { if (e.target === e.currentTarget) setCancelModal(null); }}>
          <form className="modal" style={{ width: 'min(440px, 100%)' }} onSubmit={handleCancel}>
            <div className="modal-head">
              <h2>Hủy Hóa đơn GTGT — {cancelModal.invoiceNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setCancelModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <label>Lý do hủy / Biên bản thỏa thuận *</label>
              <textarea required rows={3} value={cancelModal.reason} onChange={(e) => setCancelModal({ ...cancelModal, reason: e.target.value })} placeholder="Nhập lý do hủy hóa đơn..." />
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCancelModal(null)}>Đóng</button>
              <button type="submit" className="btn danger sm">Xác nhận Hủy</button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
};
