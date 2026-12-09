import React, { useEffect, useState } from 'react';
import { Landmark, Plus } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { ModalBackdrop } from '../components/BackdropModal';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const BankLoansPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [q, setQ] = useState('');

  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ orderCode: '', bankCode: 'TCB', loanAmount: 500000000, tenorMonths: 60, interestRate: 7.9, note: '' });
  const [actModal, setActModal] = useState<{ loanNo: string; status: string; guaranteeNo: string; rejectReason: string } | null>(null);

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      if (q.trim()) qs.set('q', q.trim());
      const r = await apiFetch<any>(`/api/v1/bank-loans?${qs}`, {}, () => openLogin());
      setRows(r.items || []);
      setTotalCount(r.totalCount || 0);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  useEffect(() => { void load(page, pageSize); }, [page, pageSize, status]);

  useVinaPageExport({
    title: 'Hồ sơ Vay & Bảo lãnh Ngân hàng',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Hồ sơ Vay và Bảo lãnh Ngân hàng',
      ['Mã Hồ sơ', 'Mã HĐ', 'Khách hàng', 'SĐT', 'Ngân hàng', 'LTV %', 'Kỳ hạn (tháng)', 'Lãi suất %', 'Số tiền vay (đ)', 'Thư bảo lãnh', 'Trạng thái', 'Ngày nộp'],
      rows.map((r) => [r.loanNo, r.orderCode, r.customerName, r.phone, r.bankName, r.ltvPercent, r.tenorMonths, r.interestRate, r.loanAmount, r.guaranteeNo || '', r.status, fmtDT(r.submittedAt)]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH HỒ SƠ VAY & BẢO LÃNH NGÂN HÀNG',
      ['Mã HS', 'Mã HĐ', 'Khách hàng', 'Ngân hàng', 'Số tiền vay', 'Thư bảo lãnh', 'Trạng thái'],
      rows.map((r) => [r.loanNo, r.orderCode, r.customerName, r.bankName, fmtMoney(r.loanAmount), r.guaranteeNo || '—', r.status]),
      () => openLogin()
    ),
  }, [rows, openLogin]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const r = await apiFetch<any>('/api/v1/bank-loans', {
        method: 'POST',
        body: JSON.stringify({
          orderCode: form.orderCode,
          bankCode: form.bankCode,
          loanAmount: Number(form.loanAmount),
          tenorMonths: Number(form.tenorMonths),
          interestRate: Number(form.interestRate),
          note: form.note,
        }),
      }, () => openLogin());
      showFlash(true, `Đã lập hồ sơ vay ${r.loanNo}`);
      setCreateOpen(false);
      await load(1, pageSize);
    } catch (err: any) { showFlash(false, err.message); }
  };

  const handleTransition = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!actModal) return;
    try {
      await apiFetch(`/api/v1/bank-loans/${encodeURIComponent(actModal.loanNo)}/transition`, {
        method: 'POST',
        body: JSON.stringify({ status: actModal.status, guaranteeNo: actModal.guaranteeNo, rejectReason: actModal.rejectReason }),
      }, () => openLogin());
      showFlash(true, `Đã cập nhật hồ sơ ${actModal.loanNo} -> ${actModal.status}`);
      setActModal(null);
      await load(page, pageSize);
    } catch (err: any) { showFlash(false, err.message); }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'loanNo', title: 'Mã Hồ sơ', render: (r) => <><span className="mono">{r.loanNo}</span><div className="muted">{r.orderCode}</div></> },
    { key: 'customer', title: 'Khách hàng', render: (r) => <><strong>{r.customerName}</strong><div className="muted">{r.phone}</div></> },
    { key: 'bank', title: 'Ngân hàng', render: (r) => <><strong>{r.bankName}</strong><div className="muted">LTV {r.ltvPercent}% · {r.tenorMonths} tháng · {r.interestRate}%</div></> },
    { key: 'amount', title: 'Số tiền vay', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.loanAmount)}</strong> },
    { key: 'guarantee', title: 'Thư bảo lãnh', render: (r) => <span className="mono">{r.guaranteeNo || '—'}</span> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'submittedAt', title: 'Ngày nộp', render: (r) => <span className="muted">{fmtDT(r.submittedAt)}</span> },
    {
      key: 'actions', title: 'Xử lý Tín dụng', render: (r) => (
        <div className="row" style={{ gap: 5 }}>
          {r.status === 'Submitted' && <button type="button" className="btn xs primary" onClick={() => setActModal({ loanNo: r.loanNo, status: 'Appraised', guaranteeNo: '', rejectReason: '' })}>Thẩm định</button>}
          {(r.status === 'Submitted' || r.status === 'Appraised') && <button type="button" className="btn xs teal" onClick={() => setActModal({ loanNo: r.loanNo, status: 'GuaranteeIssued', guaranteeNo: `BL-${r.bankCode}-${r.loanNo}`, rejectReason: '' })}>Cấp Bảo lãnh</button>}
          {(r.status === 'GuaranteeIssued' || r.status === 'Appraised') && <button type="button" className="btn xs success" onClick={() => setActModal({ loanNo: r.loanNo, status: 'Disbursed', guaranteeNo: r.guaranteeNo || `BL-${r.loanNo}`, rejectReason: '' })}>Giải ngân</button>}
          {r.status !== 'Disbursed' && r.status !== 'Rejected' && <button type="button" className="btn xs danger" onClick={() => setActModal({ loanNo: r.loanNo, status: 'Rejected', guaranteeNo: '', rejectReason: '' })}>Từ chối</button>}
        </div>
      ),
    },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title"><Landmark size={16} style={{ verticalAlign: 'text-bottom' }} /> Hồ sơ Vay &amp; Bảo lãnh Ngân hàng (Bank Loan Pipeline)</h2>
          <div className="muted">Submitted → Appraised → GuaranteeIssued (mở khóa DO xuất xe) → Disbursed (tự ghi nhận phiếu thu) | Rejected</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}><Plus size={14} /> Nộp Hồ sơ Vay</button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Submitted">Submitted (Đã nộp)</option>
            <option value="Appraised">Appraised (Đang thẩm định)</option>
            <option value="GuaranteeIssued">GuaranteeIssued (Có Bảo lãnh)</option>
            <option value="Disbursed">Disbursed (Đã giải ngân)</option>
            <option value="Rejected">Rejected (Từ chối)</option>
          </select>
        </div>
        <div className="f-item"><label>Tìm kiếm</label><input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Mã hồ sơ, Mã HĐ, Khách hàng..." /></div>
        <button type="button" className="btn sm" onClick={() => { setPage(1); void load(1, pageSize); }}>Lọc</button>
      </div>

      <DataGrid rows={rows} columns={cols} page={page} pageSize={pageSize} totalCount={totalCount} onPageChange={setPage} onPageSizeChange={(s) => { setPageSize(s); setPage(1); }} rowKey={(r) => r.loanNo} />

      {createOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setCreateOpen(false)}>
          <form className="modal" onSubmit={handleCreate}>
            <div className="modal-head"><h2>Tạo Hồ sơ Vay Ngân hàng</h2><button type="button" className="btn xs gray" onClick={() => setCreateOpen(false)}>Đóng</button></div>
            <div className="modal-body form-grid">
              <div><label>Mã Hợp đồng (SO) *</label><input required value={form.orderCode} onChange={(e) => setForm({ ...form, orderCode: e.target.value })} placeholder="SO2603200003" /></div>
              <div>
                <label>Ngân hàng *</label>
                <select value={form.bankCode} onChange={(e) => setForm({ ...form, bankCode: e.target.value })}>
                  <option value="TCB">Techcombank Auto (TCB)</option>
                  <option value="VCB">Vietcombank (VCB)</option>
                  <option value="VPB">VPBank Auto (VPB)</option>
                  <option value="BIDV">BIDV</option>
                  <option value="VIB">VIB Auto (VIB)</option>
                </select>
              </div>
              <div><label>Số tiền đề nghị vay (đ) *</label><input type="number" min={10000000} required value={form.loanAmount} onChange={(e) => setForm({ ...form, loanAmount: Number(e.target.value) })} /></div>
              <div><label>Kỳ hạn (tháng)</label><input type="number" min={12} max={96} value={form.tenorMonths} onChange={(e) => setForm({ ...form, tenorMonths: Number(e.target.value) })} /></div>
              <div><label>Lãi suất (%/năm)</label><input type="number" step="0.1" value={form.interestRate} onChange={(e) => setForm({ ...form, interestRate: Number(e.target.value) })} /></div>
              <div><label>Ghi chú</label><input value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} /></div>
            </div>
            <div className="modal-foot"><button type="button" className="btn ghost sm" onClick={() => setCreateOpen(false)}>Hủy</button><button type="submit" className="btn sm">Nộp Hồ sơ</button></div>
          </form>
        </ModalBackdrop>
      )}

      {actModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setActModal(null)}>
          <form className="modal" style={{ width: 'min(460px, 100%)' }} onSubmit={handleTransition}>
            <div className="modal-head"><h2>Cập nhật Tín dụng — {actModal.loanNo} ({actModal.status})</h2><button type="button" className="btn xs gray" onClick={() => setActModal(null)}>Đóng</button></div>
            <div className="modal-body">
              {actModal.status === 'Rejected' ? (
                <><label>Lý do Ngân hàng từ chối *</label><textarea required rows={3} value={actModal.rejectReason} onChange={(e) => setActModal({ ...actModal, rejectReason: e.target.value })} /></>
              ) : (
                <><label>Số Thư bảo lãnh / Chứng từ giải ngân</label><input value={actModal.guaranteeNo} onChange={(e) => setActModal({ ...actModal, guaranteeNo: e.target.value })} /></>
              )}
            </div>
            <div className="modal-foot"><button type="button" className="btn ghost sm" onClick={() => setActModal(null)}>Hủy</button><button type="submit" className="btn sm">Xác nhận</button></div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
