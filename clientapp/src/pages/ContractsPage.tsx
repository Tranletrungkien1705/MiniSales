import React, { useEffect, useState } from 'react';
import { Plus } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { ModalBackdrop } from '../components/BackdropModal';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const ContractsPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [q, setQ] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ customerName: '', phone: '', taxCode: '', dealerCode: 'VN001', model: 'Santa Fe 2.5 HTRAC', listPrice: 1365000000, discount: 25000000, depositRequired: 100000000, salesConsultant: 'Phạm Văn Hải', note: '' });

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      if (q.trim()) qs.set('q', q.trim());
      const r = await apiFetch<any>(`/api/v1/contracts?${qs}`, {}, () => openLogin());
      setRows(r.items || []);
      setTotalCount(r.totalCount || 0);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  useEffect(() => {
    void load(page, pageSize);
  }, [page, pageSize, status]);

  useVinaPageExport({
    title: 'Hợp đồng Mua bán Xe (HĐMB)',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Hợp đồng Mua bán Xe (HĐMB)',
      ['Số HĐMB', 'Số Báo giá', 'Mã Đơn bán', 'Khách hàng', 'SĐT', 'MST', 'Dòng xe', 'Giá trị HĐMB', 'Cọc yêu cầu', 'Trạng thái', 'Ngày ký'],
      rows.map((r) => [r.contractNo, r.quoteNo || '', r.orderCode || '', r.customerName, r.phone, r.taxCode || '', r.model, r.totalValue, r.depositRequired, r.status, fmtDT(r.signedAt || r.createdAt)]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH HỢP ĐỒNG MUA BÁN XE (HĐMB)',
      ['Số HĐMB', 'Đơn bán', 'Khách hàng', 'Dòng xe', 'Giá trị HĐMB', 'Cọc YC', 'Trạng thái'],
      rows.map((r) => [r.contractNo, r.orderCode || '—', `${r.customerName} (${r.phone})`, r.model, fmtMoney(r.totalValue), fmtMoney(r.depositRequired), r.status]),
      () => openLogin()
    ),
  }, [rows, openLogin]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const r = await apiFetch<any>('/api/v1/contracts', { method: 'POST', body: JSON.stringify(form) }, () => openLogin());
      showFlash(true, `Đã lập HĐMB ${r.contractNo}`);
      setCreateOpen(false);
      await load(1, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const sign = async (contractNo: string) => {
    try {
      await apiFetch(`/api/v1/contracts/${encodeURIComponent(contractNo)}/sign`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã ký HĐMB ${contractNo}`);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const convertToOrder = async (contractNo: string) => {
    try {
      const r = await apiFetch<any>(`/api/v1/contracts/${encodeURIComponent(contractNo)}/convert-order`, { method: 'POST', body: JSON.stringify({ channel: 'Showroom' }) }, () => openLogin());
      showFlash(true, `Đã tạo Đơn bán hàng ${r.orderCode} từ HĐMB ${contractNo}`);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'contractNo', title: 'Số HĐMB', render: (r) => <span className="mono">{r.contractNo}</span> },
    { key: 'quoteNo', title: 'Báo giá / Đơn bán', render: (r) => <span className="mono">{r.quoteNo || '—'} → {r.orderCode || '—'}</span> },
    { key: 'customer', title: 'Khách hàng', render: (r) => <><strong>{r.customerName}</strong><div className="muted">{r.phone} {r.taxCode ? `· MST: ${r.taxCode}` : ''}</div></> },
    { key: 'model', title: 'Dòng xe', render: (r) => r.model },
    { key: 'totalValue', title: 'Giá trị HĐMB', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.totalValue)}</strong> },
    { key: 'depositRequired', title: 'Cọc yêu cầu', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.depositRequired)}</span> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'signedAt', title: 'Ngày ký', render: (r) => <span className="muted">{fmtDT(r.signedAt || r.createdAt)}</span> },
    {
      key: 'actions',
      title: 'Thao tác',
      render: (r) => (
        <div className="row" style={{ gap: 5 }}>
          {r.status === 'Draft' && <button type="button" className="btn xs primary" onClick={() => sign(r.contractNo)}>Ký HĐMB</button>}
          {r.status === 'Signed' && <button type="button" className="btn xs teal" onClick={() => convertToOrder(r.contractNo)}>Tạo SalesOrder</button>}
        </div>
      ),
    },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Hợp đồng Mua bán (SalesContract)</h2>
          <div className="muted">Quản lý ký kết HĐMB (Draft → Signed → Converted thành SalesOrder)</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
            <Plus size={14} /> Lập HĐMB mới
          </button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Draft">Draft (Nháp)</option>
            <option value="Signed">Signed (Đã ký)</option>
            <option value="Converted">Converted (Đã tạo Đơn bán)</option>
          </select>
        </div>
        <div className="f-item">
          <label>Tìm kiếm</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Số HĐMB, Khách hàng, Dòng xe..." />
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
        rowKey={(r) => r.contractNo}
      />

      {createOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setCreateOpen(false)}>
          <form className="modal" onSubmit={handleCreate}>
            <div className="modal-head">
              <h2>Lập Hợp đồng Mua bán Xe (HĐMB)</h2>
              <button type="button" className="btn xs gray" onClick={() => setCreateOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div><label>Khách hàng *</label><input required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} /></div>
              <div><label>SĐT *</label><input required value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></div>
              <div><label>Mã số thuế</label><input value={form.taxCode} onChange={(e) => setForm({ ...form, taxCode: e.target.value })} /></div>
              <div><label>Dòng xe *</label><input required value={form.model} onChange={(e) => setForm({ ...form, model: e.target.value })} /></div>
              <div><label>Giá niêm yết (đ) *</label><input type="number" required value={form.listPrice} onChange={(e) => setForm({ ...form, listPrice: Number(e.target.value) })} /></div>
              <div><label>Chiết khấu (đ)</label><input type="number" value={form.discount} onChange={(e) => setForm({ ...form, discount: Number(e.target.value) })} /></div>
              <div><label>Tiền cọc yêu cầu (đ)</label><input type="number" value={form.depositRequired} onChange={(e) => setForm({ ...form, depositRequired: Number(e.target.value) })} /></div>
              <div><label>TVBH</label><input value={form.salesConsultant} onChange={(e) => setForm({ ...form, salesConsultant: e.target.value })} /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Tạo HĐMB</button>
            </div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
