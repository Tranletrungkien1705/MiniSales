import React, { useEffect, useState } from 'react';
import { Plus } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { ModalBackdrop } from '../components/BackdropModal';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const DeliveryOrdersPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [orderCode, setOrderCode] = useState('');

  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ orderCode: '', recipientName: '', recipientPhone: '', deliveryAddress: '', transporterName: 'Đội xe trung tâm', plateNo: '', remark: '' });

  const [completeModal, setCompleteModal] = useState<{ doNo: string; odoKm: number; keyCount: number; handoverNote: string } | null>(null);
  const [cancelModal, setCancelModal] = useState<{ doNo: string; reason: string; mode: 'cancel' | 'fail' } | null>(null);

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      if (orderCode.trim()) qs.set('orderCode', orderCode.trim());
      const r = await apiFetch<any>(`/api/delivery-orders?${qs}`, {}, () => openLogin());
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
    title: 'Lệnh Xuất kho & Bàn giao Xe (DO)',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Lệnh Xuất kho và Bàn giao Xe (DO)',
      ['Số Lệnh DO', 'Mã HĐ', 'Khách hàng', 'Người nhận', 'SĐT nhận', 'Dòng xe', 'VIN', 'Vận chuyển', 'Biển số', 'Đạt PDI', 'Trạng thái', 'Ngày lập'],
      rows.map((r) => [r.deliveryOrderNo, r.orderCode, r.customerName, r.recipientName, r.recipientPhone, r.model, r.vin || '', r.transporterName || '', r.plateNo || '', r.pdiPassed ? 'Đạt PDI' : 'Lỗi PDI', r.status, fmtDT(r.createdAt)]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH LỆNH XUẤT KHO & BÀN GIAO XE (DO)',
      ['Số DO', 'Mã HĐ', 'Khách hàng', 'Xe / VIN', 'Vận chuyển', 'PDI', 'Trạng thái'],
      rows.map((r) => [r.deliveryOrderNo, r.orderCode, `${r.customerName} (${r.recipientPhone})`, `${r.model}${r.vin ? ` · ${r.vin}` : ''}`, r.transporterName || '—', r.pdiPassed ? 'Đạt' : 'Lỗi', r.status]),
      () => openLogin()
    ),
  }, [rows, openLogin]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const r = await apiFetch<any>('/api/delivery-orders', { method: 'POST', body: JSON.stringify(form) }, () => openLogin());
      showFlash(true, `Đã lập Lệnh giao xe ${r.deliveryOrderNo}`);
      setCreateOpen(false);
      await load(1, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const act = async (doNo: string, endpoint: string, label: string) => {
    try {
      await apiFetch(`/api/${endpoint}`, { method: 'POST' }, () => openLogin());
      showFlash(true, `${label} (${doNo}) thành công`);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleComplete = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!completeModal) return;
    try {
      await apiFetch(`/api/delivery-orders/${encodeURIComponent(completeModal.doNo)}/complete`, {
        method: 'POST',
        body: JSON.stringify({
          handoverNote: completeModal.handoverNote,
          odoKm: Number(completeModal.odoKm),
          keyCount: Number(completeModal.keyCount),
        }),
      }, () => openLogin());
      showFlash(true, `Hoàn tất bàn giao xe ${completeModal.doNo} — Hợp đồng đã chuyển Delivered!`);
      setCompleteModal(null);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleCancel = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!cancelModal) return;
    try {
      const ep = cancelModal.mode === 'fail'
        ? `/api/v1/delivery-orders/${encodeURIComponent(cancelModal.doNo)}/fail`
        : `/api/delivery-orders/${encodeURIComponent(cancelModal.doNo)}/cancel`;
      await apiFetch(ep, {
        method: 'POST',
        body: JSON.stringify({ reason: cancelModal.reason }),
      }, () => openLogin());
      showFlash(true, `${cancelModal.mode === 'fail' ? 'Đã ghi nhận giao thất bại' : 'Đã hủy lệnh giao xe'} ${cancelModal.doNo}`);
      setCancelModal(null);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'doNo', title: 'Số Lệnh DO', render: (r) => <span className="mono">{r.deliveryOrderNo}</span> },
    { key: 'orderCode', title: 'Mã HĐ', render: (r) => <span className="mono">{r.orderCode}</span> },
    { key: 'customer', title: 'Khách hàng / Người nhận', render: (r) => <><strong>{r.customerName}</strong><div className="muted">Nhận: {r.recipientName} ({r.recipientPhone})</div></> },
    { key: 'model', title: 'Xe & VIN', render: (r) => <><strong>{r.model}</strong><div className="mono">{r.vin || '—'}</div></> },
    { key: 'trans', title: 'Vận chuyển / Địa chỉ', render: (r) => <>{r.transporterName || '—'} ({r.plateNo || '—'})<div className="muted">{r.deliveryAddress}</div></> },
    { key: 'pdi', title: 'PDI', render: (r) => <span className={`badge ${r.pdiPassed ? 'success' : 'danger'}`}>{r.pdiPassed ? 'Đạt PDI' : 'Lỗi PDI'}</span> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'createdAt', title: 'Ngày lập', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
    {
      key: 'actions',
      title: 'Thao tác',
      render: (r) => (
        <div className="row" style={{ gap: 5 }}>
          {r.status === 'Pending' && <button type="button" className="btn xs primary" onClick={() => act(r.deliveryOrderNo, `delivery-orders/${encodeURIComponent(r.deliveryOrderNo)}/approve`, 'Duyệt xuất kho')}>Duyệt xuất</button>}
          {r.status === 'Approved' && <button type="button" className="btn xs warning" onClick={() => act(r.deliveryOrderNo, `v1/delivery-orders/${encodeURIComponent(r.deliveryOrderNo)}/dispatch`, 'Xuất bãi')}>Xuất bãi</button>}
          {(r.status === 'Approved' || r.status === 'InTransit') && (
            <>
              <button type="button" className="btn xs success" onClick={() => setCompleteModal({ doNo: r.deliveryOrderNo, odoKm: 10, keyCount: 2, handoverNote: '' })}>Bàn giao</button>
              <button type="button" className="btn xs warning" onClick={() => setCancelModal({ doNo: r.deliveryOrderNo, reason: '', mode: 'fail' })}>Thất bại</button>
            </>
          )}
          {r.status === 'DeliveryFailed' && (
            <button type="button" className="btn xs primary" onClick={() => act(r.deliveryOrderNo, `v1/delivery-orders/${encodeURIComponent(r.deliveryOrderNo)}/reschedule`, 'Hẹn lịch giao lại')}>Hẹn lại</button>
          )}
          {r.status !== 'Delivered' && r.status !== 'Cancelled' && (
            <button type="button" className="btn xs danger" onClick={() => setCancelModal({ doNo: r.deliveryOrderNo, reason: '', mode: 'cancel' })}>Hủy</button>
          )}
        </div>
      ),
    },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Lệnh Xuất kho &amp; Bàn giao Xe (Delivery Order)</h2>
          <div className="muted">Pending → Approved → InTransit → Delivered | DeliveryFailed → Rescheduled (yêu cầu PDI Passed &amp; Đủ tiền/Bảo lãnh NH)</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}><Plus size={14} /> Lập Lệnh giao xe (DO)</button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái DO</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Pending">Pending (Chờ duyệt)</option>
            <option value="Approved">Approved (Đã duyệt xuất)</option>
            <option value="InTransit">InTransit (Đang vận chuyển)</option>
            <option value="Delivered">Delivered (Đã bàn giao)</option>
            <option value="DeliveryFailed">DeliveryFailed (Giao thất bại)</option>
            <option value="Rescheduled">Rescheduled (Đã hẹn lại)</option>
            <option value="Cancelled">Cancelled (Đã hủy)</option>
          </select>
        </div>
        <div className="f-item">
          <label>Mã Hợp đồng</label>
          <input value={orderCode} onChange={(e) => setOrderCode(e.target.value)} placeholder="SO..." />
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
        rowKey={(r) => r.deliveryOrderNo}
      />

      {createOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setCreateOpen(false)}>
          <form className="modal" onSubmit={handleCreate}>
            <div className="modal-head">
              <h2>Lập Lệnh Giao xe (DO)</h2>
              <button type="button" className="btn xs gray" onClick={() => setCreateOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div><label>Mã Hợp đồng (SalesOrder) *</label><input required value={form.orderCode} onChange={(e) => setForm({ ...form, orderCode: e.target.value })} placeholder="SO2603010001" /></div>
              <div><label>Người nhận xe / Tài xế *</label><input required value={form.recipientName} onChange={(e) => setForm({ ...form, recipientName: e.target.value })} /></div>
              <div><label>SĐT người nhận *</label><input required value={form.recipientPhone} onChange={(e) => setForm({ ...form, recipientPhone: e.target.value })} /></div>
              <div><label>Địa điểm giao *</label><input required value={form.deliveryAddress} onChange={(e) => setForm({ ...form, deliveryAddress: e.target.value })} /></div>
              <div><label>Đơn vị vận tải</label><input value={form.transporterName} onChange={(e) => setForm({ ...form, transporterName: e.target.value })} /></div>
              <div><label>Biển số xe lồng</label><input value={form.plateNo} onChange={(e) => setForm({ ...form, plateNo: e.target.value })} /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Lập DO</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {completeModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setCompleteModal(null)}>
          <form className="modal" style={{ width: 'min(480px, 100%)' }} onSubmit={handleComplete}>
            <div className="modal-head">
              <h2>Xác nhận Biên bản Bàn giao — {completeModal.doNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setCompleteModal(null)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div><label>ODO thực tế (km) *</label><input type="number" min={0} required value={completeModal.odoKm} onChange={(e) => setCompleteModal({ ...completeModal, odoKm: Number(e.target.value) })} /></div>
              <div><label>Số chìa khóa bàn giao *</label><input type="number" min={1} required value={completeModal.keyCount} onChange={(e) => setCompleteModal({ ...completeModal, keyCount: Number(e.target.value) })} /></div>
              <div style={{ gridColumn: '1 / -1' }}><label>Ghi chú biên bản bàn giao *</label><textarea required rows={3} value={completeModal.handoverNote} onChange={(e) => setCompleteModal({ ...completeModal, handoverNote: e.target.value })} placeholder="Nhập tình trạng xe, phụ kiện & chữ ký bàn giao thực tế..." /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCompleteModal(null)}>Hủy</button>
              <button type="submit" className="btn success sm">Hoàn tất Bàn giao</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {cancelModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setCancelModal(null)}>
          <form className="modal" style={{ width: 'min(440px, 100%)' }} onSubmit={handleCancel}>
            <div className="modal-head">
              <h2>Hủy Lệnh Giao xe — {cancelModal.doNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setCancelModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <label>Lý do hủy lệnh *</label>
              <textarea required rows={3} value={cancelModal.reason} onChange={(e) => setCancelModal({ ...cancelModal, reason: e.target.value })} placeholder="Nhập lý do điều chỉnh..." />
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCancelModal(null)}>Đóng</button>
              <button type="submit" className="btn danger sm">Xác nhận Hủy</button>
            </div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
