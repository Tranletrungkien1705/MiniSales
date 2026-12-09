import React, { useEffect, useState } from 'react';
import { Plus } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { ModalBackdrop } from '../components/BackdropModal';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const LeadsPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [q, setQ] = useState('');

  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ customerName: '', phone: '', email: '', interestedModel: 'Tucson 2.0 Đặc Biệt', dealerCode: 'VN001', source: 'Showroom', salesConsultant: 'Phạm Văn Hải', note: '' });

  const [lostModal, setLostModal] = useState<{ code: string; reasonCode: string; note: string } | null>(null);
  const [quoteModal, setQuoteModal] = useState<{ code: string; customerName: string; model: string; listPrice: number; discount: number } | null>(null);

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      if (q.trim()) qs.set('q', q.trim());
      const r = await apiFetch<any>(`/api/leads?${qs}`, {}, () => openLogin());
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
    title: 'Danh sách Khách hàng Tiềm năng (Lead Pipeline)',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Danh sách Khách hàng Tiềm năng (Lead)',
      ['Mã Lead', 'Khách hàng', 'SĐT', 'Email', 'Dòng xe quan tâm', 'Nguồn', 'Đại lý', 'TVBH', 'Trạng thái', 'Ngày tạo'],
      rows.map((r) => [r.code, r.customerName, r.phone, r.email || '', r.interestedModel, r.source, r.dealerCode, r.salesConsultant || '', r.status, fmtDT(r.createdAt)]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH KHÁCH HÀNG TIỀM NĂNG (LEAD PIPELINE)',
      ['Mã Lead', 'Khách hàng', 'SĐT', 'Dòng xe', 'Nguồn / ĐL', 'TVBH', 'Trạng thái'],
      rows.map((r) => [r.code, r.customerName, r.phone, r.interestedModel, `${r.source} · ${r.dealerCode}`, r.salesConsultant || '—', r.status]),
      () => openLogin()
    ),
  }, [rows, openLogin]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const r = await apiFetch<any>('/api/leads', { method: 'POST', body: JSON.stringify(form) }, () => openLogin());
      showFlash(true, `Đã tiếp nhận Lead ${r.code}`);
      setCreateOpen(false);
      setForm({ customerName: '', phone: '', email: '', interestedModel: 'Tucson 2.0 Đặc Biệt', dealerCode: 'VN001', source: 'Showroom', salesConsultant: 'Phạm Văn Hải', note: '' });
      await load(1, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const transition = async (code: string, action: 'contact' | 'qualify') => {
    try {
      await apiFetch(`/api/v1/leads/${encodeURIComponent(code)}/${action}`, { method: 'POST', body: JSON.stringify({ note: action === 'contact' ? 'Đã liên hệ tư vấn' : 'Đủ điều kiện tài chính & nhu cầu' }) }, () => openLogin());
      showFlash(true, `Cập nhật Lead ${code} -> ${action === 'contact' ? 'Contacted' : 'Qualified'}`);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleLost = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!lostModal) return;
    try {
      await apiFetch(`/api/v1/leads/${encodeURIComponent(lostModal.code)}/lost`, {
        method: 'POST',
        body: JSON.stringify({ reasonCode: lostModal.reasonCode, note: lostModal.note }),
      }, () => openLogin());
      showFlash(true, `Đã đóng Lead ${lostModal.code} (${lostModal.reasonCode})`);
      setLostModal(null);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleConvertQuote = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!quoteModal) return;
    try {
      const r = await apiFetch<any>(`/api/leads/${encodeURIComponent(quoteModal.code)}/convert-quote`, {
        method: 'POST',
        body: JSON.stringify({ listPrice: Number(quoteModal.listPrice), discount: Number(quoteModal.discount) }),
      }, () => openLogin());
      showFlash(true, `Đã lập Báo giá ${r.quoteNo} (CK ${r.discountPercent}%${r.requiresApproval ? ' — Cần duyệt >10%' : ''})`);
      setQuoteModal(null);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'code', title: 'Mã Lead', render: (r) => <span className="mono">{r.code}</span> },
    { key: 'customer', title: 'Khách hàng', render: (r) => <><strong>{r.customerName}</strong><div className="muted">{r.phone} {r.email ? `· ${r.email}` : ''}</div></> },
    { key: 'model', title: 'Xe quan tâm', render: (r) => r.interestedModel },
    { key: 'source', title: 'Nguồn / ĐL', render: (r) => <><span className="badge secondary">{r.source}</span> <span className="mono">{r.dealerCode}</span></> },
    { key: 'rep', title: 'TVBH', render: (r) => r.salesConsultant || '—' },
    { key: 'status', title: 'Trạng thái', render: (r) => <><StatusBadge status={r.status} />{r.lostReasonCode && <div className="muted" style={{ fontSize: 11 }}>{r.lostReasonCode}</div>}</> },
    { key: 'createdAt', title: 'Ngày tạo', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
    {
      key: 'actions',
      title: 'Luồng Lead-to-Cash',
      render: (r) => (
        <div className="row" style={{ gap: 5 }}>
          {r.status === 'New' && (
            <button type="button" className="btn xs ghost" onClick={() => transition(r.code, 'contact')}>Liên hệ</button>
          )}
          {(r.status === 'New' || r.status === 'Contacted') && (
            <button type="button" className="btn xs primary" onClick={() => transition(r.code, 'qualify')}>Qualify</button>
          )}
          {(r.status === 'New' || r.status === 'Contacted' || r.status === 'Qualified') && (
            <>
              <button
                type="button"
                className="btn xs success"
                onClick={() => setQuoteModal({ code: r.code, customerName: r.customerName, model: r.interestedModel, listPrice: 939000000, discount: 20000000 })}
              >
                Lập Báo giá
              </button>
              <button
                type="button"
                className="btn xs danger"
                onClick={() => setLostModal({ code: r.code, reasonCode: 'PRICE_HIGH', note: '' })}
              >
                Lost
              </button>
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
          <h2 className="card-title">Khách hàng Tiềm năng (Lead Pipeline)</h2>
          <div className="muted">New → Contacted → Qualified → Quoted → Converted | Lost (với Mã lý do chuẩn)</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
            <Plus size={14} /> Tiếp nhận Lead mới
          </button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái Lead</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả trạng thái</option>
            <option value="New">New (Mới tiếp nhận)</option>
            <option value="Contacted">Contacted (Đã liên hệ)</option>
            <option value="Qualified">Qualified (Đủ điều kiện)</option>
            <option value="Quoted">Quoted (Đã báo giá)</option>
            <option value="Converted">Converted (Đã chuyển HĐ)</option>
            <option value="Lost">Lost (Mất khách)</option>
          </select>
        </div>
        <div className="f-item">
          <label>Tìm kiếm</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Mã Lead, Tên, SĐT, Dòng xe..." />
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
        rowKey={(r) => r.code}
      />

      {createOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setCreateOpen(false)}>
          <form className="modal" onSubmit={handleCreate}>
            <div className="modal-head">
              <h2>Tiếp nhận Khách hàng Tiềm năng (Lead)</h2>
              <button type="button" className="btn xs gray" onClick={() => setCreateOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div><label>Họ tên khách hàng *</label><input required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} /></div>
              <div><label>Số điện thoại *</label><input required value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></div>
              <div><label>Email</label><input value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} /></div>
              <div><label>Dòng xe quan tâm *</label><input required value={form.interestedModel} onChange={(e) => setForm({ ...form, interestedModel: e.target.value })} /></div>
              <div><label>Đại lý</label><input value={form.dealerCode} onChange={(e) => setForm({ ...form, dealerCode: e.target.value })} /></div>
              <div>
                <label>Nguồn kênh</label>
                <select value={form.source} onChange={(e) => setForm({ ...form, source: e.target.value })}>
                  <option value="Showroom">Showroom</option>
                  <option value="Website">Website</option>
                  <option value="TikTok">TikTok</option>
                  <option value="Shopee">Shopee</option>
                  <option value="Hotline">Hotline</option>
                  <option value="Event">Event</option>
                </select>
              </div>
              <div><label>TVBH phụ trách</label><input value={form.salesConsultant} onChange={(e) => setForm({ ...form, salesConsultant: e.target.value })} /></div>
              <div><label>Ghi chú</label><input value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Lưu Lead</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {lostModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setLostModal(null)}>
          <form className="modal" style={{ width: 'min(460px, 100%)' }} onSubmit={handleLost}>
            <div className="modal-head">
              <h2>Đóng Lead (Lost) — {lostModal.code}</h2>
              <button type="button" className="btn xs gray" onClick={() => setLostModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <div style={{ marginBottom: 12 }}>
                <label>Mã lý do mất khách *</label>
                <select value={lostModal.reasonCode} onChange={(e) => setLostModal({ ...lostModal, reasonCode: e.target.value })}>
                  <option value="PRICE_HIGH">PRICE_HIGH — Giá cao / Chưa khớp ưu đãi</option>
                  <option value="COMPETITOR">COMPETITOR — Chọn hãng đối thủ</option>
                  <option value="FINANCE_FAIL">FINANCE_FAIL — Không đạt vay ngân hàng</option>
                  <option value="OUT_OF_STOCK">OUT_OF_STOCK — Không sẵn xe / màu</option>
                  <option value="POSTPONED">POSTPONED — Tạm hoãn kế hoạch</option>
                </select>
              </div>
              <div>
                <label>Ghi chú chi tiết *</label>
                <textarea required rows={3} value={lostModal.note} onChange={(e) => setLostModal({ ...lostModal, note: e.target.value })} placeholder="Nhập phản hồi thực tế của khách hàng..." />
              </div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setLostModal(null)}>Hủy</button>
              <button type="submit" className="btn danger sm">Xác nhận Lost</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {quoteModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setQuoteModal(null)}>
          <form className="modal" style={{ width: 'min(480px, 100%)' }} onSubmit={handleConvertQuote}>
            <div className="modal-head">
              <h2>Chuyển Lead thành Báo giá — {quoteModal.code}</h2>
              <button type="button" className="btn xs gray" onClick={() => setQuoteModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <div className="muted" style={{ marginBottom: 12 }}>
                Khách: <strong>{quoteModal.customerName}</strong> · Xe: <strong>{quoteModal.model}</strong>
              </div>
              <div className="form-grid">
                <div>
                  <label>Giá niêm yết (đ) *</label>
                  <input type="number" required min={1000000} value={quoteModal.listPrice} onChange={(e) => setQuoteModal({ ...quoteModal, listPrice: Number(e.target.value) })} />
                </div>
                <div>
                  <label>Chiết khấu đề xuất (đ)</label>
                  <input type="number" min={0} value={quoteModal.discount} onChange={(e) => setQuoteModal({ ...quoteModal, discount: Number(e.target.value) })} />
                </div>
              </div>
              {quoteModal.listPrice > 0 && (quoteModal.discount / quoteModal.listPrice) * 100 > 10 && (
                <div className="flash err" style={{ marginTop: 12, marginBottom: 0 }}>
                  Chiết khấu {(quoteModal.discount / quoteModal.listPrice * 100).toFixed(1)}% vượt 10% — Báo giá sẽ bị khóa gửi khách đến khi được Phê duyệt!
                </div>
              )}
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setQuoteModal(null)}>Hủy</button>
              <button type="submit" className="btn sm">Tạo Báo giá</button>
            </div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
