import React, { useEffect, useState } from 'react';
import { FileCode2 } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { XmlTt78Modal } from '../components/XmlTt78Modal';
import { ModalBackdrop } from '../components/BackdropModal';
import { useVinaPageExport } from '../vinacore-ui/index.js';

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
  const [nd70Modal, setNd70Modal] = useState<{ invoiceNo: string; actionType: 'Adjust' | 'Replace' | 'CancelWithMinute'; reason: string; adjustAmount: number; minuteNo: string } | null>(null);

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

  useVinaPageExport({
    title: 'Hóa đơn Điện tử GTGT (TT78 / NĐ 70)',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Hóa đơn Điện tử GTGT TT78',
      ['Số Hóa đơn', 'Mẫu/Ký hiệu', 'Mã Đơn', 'Khách hàng', 'MST', 'Dòng xe', 'VIN', 'Tiền hàng (đ)', 'VAT %', 'Tiền VAT (đ)', 'Tổng thanh toán (đ)', 'Mã CQT', 'Trạng thái', 'Ngày phát hành'],
      rows.map((r) => [r.invoiceNo, `${r.templateCode}/${r.seriesCode}`, r.orderCode, r.customerName, r.taxCode || '', r.model, r.vin || '', r.subtotal, r.vatRate, r.vatAmount, r.totalAmount, r.cqtCode || '', r.status, fmtDT(r.issuedAt)]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH HÓA ĐƠN ĐIỆN TỬ GTGT (TT78 2.1.0)',
      ['Số HĐ', 'Mã Đơn', 'Khách hàng / MST', 'Xe', 'Tiền hàng', 'Tổng TT', 'Mã CQT / TT'],
      rows.map((r) => [r.invoiceNo, r.orderCode, `${r.customerName} (${r.taxCode || '—'})`, r.model, fmtMoney(r.subtotal), fmtMoney(r.totalAmount), `${r.status}${r.cqtCode ? ` · ${r.cqtCode}` : ''}`]),
      () => openLogin()
    ),
  }, [rows, openLogin]);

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

  const handleNd70 = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!nd70Modal) return;
    try {
      const r = await apiFetch<any>(`/api/v1/invoices/${encodeURIComponent(nd70Modal.invoiceNo)}/nd70`, {
        method: 'POST',
        body: JSON.stringify({
          actionType: nd70Modal.actionType,
          reason: nd70Modal.reason,
          adjustAmount: Number(nd70Modal.adjustAmount || 0),
          minuteNo: nd70Modal.minuteNo,
        }),
      }, () => openLogin());
      showFlash(true, `Đã xử lý NĐ 70/2025 cho ${nd70Modal.invoiceNo} (${r.newInvoiceNo || r.status})`);
      setNd70Modal(null);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'invoiceNo', title: 'Số Hóa đơn', render: (r) => <><span className="mono">{r.invoiceNo}</span><div className="muted">{r.templateCode}/{r.seriesCode} · {r.actionType || 'Original'}</div></> },
    { key: 'orderCode', title: 'Mã Đơn', render: (r) => <><span className="mono">{r.orderCode}</span>{r.refInvoiceNo && <div className="muted">Gốc: {r.refInvoiceNo}</div>}</> },
    { key: 'customer', title: 'Khách hàng / MST', render: (r) => <><strong>{r.customerName}</strong><div className="muted">MST: {r.taxCode || '—'} · {r.address || '—'}</div></> },
    { key: 'model', title: 'Xe / VIN', render: (r) => <>{r.model}<div className="mono">{r.vin || '—'}</div></> },
    { key: 'vat', title: 'Tiền hàng / VAT', align: 'right', render: (r) => <><div className="tnum">{fmtMoney(r.subtotal)}</div><div className="muted">VAT {r.vatRate}%: {fmtMoney(r.vatAmount)}</div></> },
    { key: 'total', title: 'Tổng thanh toán', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.totalAmount)}</strong> },
    { key: 'cqt', title: 'Mã CQT / Trạng thái', render: (r) => <><StatusBadge status={r.status} /><div className="mono muted">{r.cqtCode || 'Chưa cấp mã'}</div></> },
    { key: 'issuedAt', title: 'Ngày phát hành', render: (r) => <span className="muted">{fmtDT(r.issuedAt)}</span> },
    {
      key: 'actions',
      title: 'TT78 / NĐ 70',
      render: (r) => (
        <div className="row" style={{ gap: 5 }}>
          <button type="button" className="btn xs teal" onClick={() => setXmlInv(r.invoiceNo)}>
            <FileCode2 size={12} /> XML TT78 / Hilo
          </button>
          {r.status === 'Issued' && (
            <>
              <button type="button" className="btn xs warning" onClick={() => setNd70Modal({ invoiceNo: r.invoiceNo, actionType: 'Adjust', reason: '', adjustAmount: 0, minuteNo: '' })}>NĐ 70</button>
              <button type="button" className="btn xs danger" onClick={() => setCancelModal({ invoiceNo: r.invoiceNo, reason: '' })}>Hủy</button>
            </>
          )}
        </div>
      ),
    },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Hóa đơn Điện tử GTGT (Chuẩn TT78 2.1.0, NĐ 70/2025 &amp; Hilo CQT)</h2>
          <div className="muted">Thuế suất 0%/5%/8%/10%/KCT, Điều chỉnh / Thay thế / Hủy kèm Biên bản điện tử, kiểm định 12 tiêu chí XML</div>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Issued">Issued (Đã phát hành)</option>
            <option value="Adjusted">Adjusted (Đã điều chỉnh)</option>
            <option value="Replaced">Replaced (Đã thay thế)</option>
            <option value="CancelledWithMinute">CancelledWithMinute (Hủy kèm BB)</option>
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
        <ModalBackdrop className="modal-bg" onClose={() => setCancelModal(null)}>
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
        </ModalBackdrop>
      )}
      {nd70Modal && (
        <ModalBackdrop className="modal-bg" onClose={() => setNd70Modal(null)}>
          <form className="modal" style={{ width: 'min(520px, 100%)' }} onSubmit={handleNd70}>
            <div className="modal-head">
              <h2>Nghiệp vụ Hóa đơn NĐ 70/2025 — {nd70Modal.invoiceNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setNd70Modal(null)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div>
                <label>Loại xử lý NĐ 70/2025</label>
                <select value={nd70Modal.actionType} onChange={(e) => setNd70Modal({ ...nd70Modal, actionType: e.target.value as any })}>
                  <option value="Adjust">Điều chỉnh tăng/giảm (Adjust)</option>
                  <option value="Replace">Thay thế hóa đơn mới (Replace)</option>
                  <option value="CancelWithMinute">Hủy kèm Biên bản 2 bên</option>
                </select>
              </div>
              <div><label>Số Biên bản thỏa thuận</label><input value={nd70Modal.minuteNo} onChange={(e) => setNd70Modal({ ...nd70Modal, minuteNo: e.target.value })} placeholder="Để trống tự sinh BB70..." /></div>
              {nd70Modal.actionType === 'Adjust' && (
                <div style={{ gridColumn: '1 / -1' }}><label>Số tiền điều chỉnh (+/- đ)</label><input type="number" value={nd70Modal.adjustAmount} onChange={(e) => setNd70Modal({ ...nd70Modal, adjustAmount: Number(e.target.value) })} /></div>
              )}
              <div style={{ gridColumn: '1 / -1' }}><label>Lý do điều chỉnh / thay thế / hủy *</label><textarea required rows={3} value={nd70Modal.reason} onChange={(e) => setNd70Modal({ ...nd70Modal, reason: e.target.value })} /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setNd70Modal(null)}>Đóng</button>
              <button type="submit" className="btn warning sm">Thực hiện NĐ 70</button>
            </div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
