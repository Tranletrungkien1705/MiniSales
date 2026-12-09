import React, { useEffect, useState } from 'react';
import { Plus, Printer } from 'lucide-react';
import { apiFetch, downloadBinary, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { ModalBackdrop } from '../components/BackdropModal';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const OrdersPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [q, setQ] = useState('');

  const [detail, setDetail] = useState<any>(null);
  const [availableVins, setAvailableVins] = useState<any[]>([]);
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ customerName: '', phone: '', vin: '', model: 'Tucson 2.0 Đặc Biệt', dealerCode: 'VN001', channel: 'Showroom', listPrice: 939000000, discount: 20000000, vatRate: 10, promoCode: '' });

  const [payModal, setPayModal] = useState<{ code: string; kind: 'Deposit' | 'Payment'; amount: number; methodCode: string; refNo: string } | null>(null);
  const [vinModal, setVinModal] = useState<{ code: string; vin: string } | null>(null);
  const [invModal, setInvModal] = useState<{ code: string; taxCode: string; address: string; vatRate: number } | null>(null);
  const [cancelModal, setCancelModal] = useState<{ code: string; paid: number; reason: string; forfeitFee: number; mode: 'cancel' | 'request-cancel' | 'request-return' } | null>(null);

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

  useVinaPageExport({
    title: 'Đơn Bán hàng & Thu tiền (SalesOrder)',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Đơn Bán hàng và Thu tiền (SalesOrder)',
      ['Mã Đơn', 'Khách hàng', 'SĐT', 'Dòng xe', 'Đại lý', 'Kênh', 'Số khung VIN', 'Giá trị ròng', 'Đã thu', 'Còn phải thu', 'Trạng thái', 'Ngày tạo'],
      rows.map((r) => [r.code, r.customerName, r.phone, r.model, r.dealerCode, r.channel, r.vin || '', r.netPrice, r.paid, r.outstanding, r.status, fmtDT(r.createdAt)]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH ĐƠN BÁN HÀNG & THU TIỀN (SALESORDER)',
      ['Mã Đơn', 'Khách hàng', 'Dòng xe / VIN', 'Giá trị ròng', 'Đã thu', 'Còn nợ', 'Trạng thái'],
      rows.map((r) => [r.code, `${r.customerName} (${r.phone})`, `${r.model}${r.vin ? ` · ${r.vin}` : ''}`, fmtMoney(r.netPrice), fmtMoney(r.paid), fmtMoney(r.outstanding), r.status]),
      () => openLogin()
    ),
  }, [rows, openLogin]);

  const openDetail = async (code: string) => {
    try {
      const d = await apiFetch(`/api/orders/${encodeURIComponent(code)}`, {}, () => openLogin());
      setDetail(d);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const openAssignVin = async (code: string, currentVin?: string) => {
    try {
      const r = await apiFetch<any>('/api/v1/masters/vins?status=Available&page=1&pageSize=50', {}, () => openLogin());
      setAvailableVins(r.items || []);
      setVinModal({ code, vin: currentVin || (r.items?.[0]?.vin || '') });
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const r = await apiFetch<any>('/api/orders', { method: 'POST', body: JSON.stringify(form) }, () => openLogin());
      showFlash(true, `Đã tạo Đơn bán hàng ${r.code}`);
      setCreateOpen(false);
      await load(1, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const doSign = async (code: string) => {
    try {
      await apiFetch(`/api/v1/orders/${encodeURIComponent(code)}/sign`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã ký xác nhận đơn ${code}`);
      await load(page, pageSize);
      if (detail?.code === code) await openDetail(code);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const doClose = async (code: string) => {
    try {
      await apiFetch(`/api/v1/orders/${encodeURIComponent(code)}/close`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã đóng hồ sơ hoàn tất ${code}`);
      await load(page, pageSize);
      if (detail?.code === code) await openDetail(code);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleAssignVin = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!vinModal) return;
    try {
      await apiFetch(`/api/v1/orders/${encodeURIComponent(vinModal.code)}/assign-vin`, {
        method: 'POST',
        body: JSON.stringify({ vin: vinModal.vin }),
      }, () => openLogin());
      showFlash(true, `Đã gán VIN ${vinModal.vin} cho đơn ${vinModal.code}`);
      const c = vinModal.code;
      setVinModal(null);
      await load(page, pageSize);
      if (detail?.code === c) await openDetail(c);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handlePay = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!payModal) return;
    try {
      const ep = payModal.kind === 'Deposit' ? 'deposit' : 'pay';
      const r = await apiFetch<any>(`/api/orders/${encodeURIComponent(payModal.code)}/${ep}`, {
        method: 'POST',
        body: JSON.stringify({ amount: Number(payModal.amount), refNo: payModal.refNo, methodCode: payModal.methodCode }),
      }, () => openLogin());
      showFlash(true, `Thu tiền ${payModal.code}: ${r.status}`);
      const c = payModal.code;
      setPayModal(null);
      await load(page, pageSize);
      if (detail?.code === c) await openDetail(c);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleInvoice = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!invModal) return;
    try {
      const r = await apiFetch<any>(`/api/orders/${encodeURIComponent(invModal.code)}/invoice`, {
        method: 'POST',
        body: JSON.stringify({ taxCode: invModal.taxCode, address: invModal.address, vatRate: Number(invModal.vatRate) }),
      }, () => openLogin());
      showFlash(true, `Đã phát hành HĐĐT TT78 ${r.invoiceNo}`);
      const c = invModal.code;
      setInvModal(null);
      await load(page, pageSize);
      if (detail?.code === c) await openDetail(c);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleCancel = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!cancelModal) return;
    try {
      const ep = cancelModal.mode === 'request-cancel'
        ? `/api/v1/orders/${encodeURIComponent(cancelModal.code)}/request-cancel`
        : cancelModal.mode === 'request-return'
          ? `/api/v1/orders/${encodeURIComponent(cancelModal.code)}/request-return`
          : `/api/v1/orders/${encodeURIComponent(cancelModal.code)}/cancel`;
      const body = cancelModal.mode === 'request-return'
        ? { reason: cancelModal.reason, restockingFee: Number(cancelModal.forfeitFee) }
        : { reason: cancelModal.reason, forfeitFee: Number(cancelModal.forfeitFee) };
      const r = await apiFetch<any>(ep, {
        method: 'POST',
        body: JSON.stringify(body),
      }, () => openLogin());
      showFlash(true, `Cập nhật ${r.code}: ${r.status}`);
      const c = cancelModal.code;
      setCancelModal(null);
      await load(page, pageSize);
      if (detail?.code === c) await openDetail(c);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const doCompleteReturn = async (code: string) => {
    try {
      await apiFetch(`/api/v1/orders/${encodeURIComponent(code)}/complete-return`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã nhập hoàn kho VIN & lập chứng từ hoàn trả (${code})`);
      await load(page, pageSize);
      if (detail?.code === code) await openDetail(code);
    } catch (err: any) { showFlash(false, err.message); }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'code', title: 'Mã Đơn', render: (r) => <span className="mono">{r.code}</span> },
    { key: 'customer', title: 'Khách hàng', render: (r) => <><strong>{r.customerName}</strong><div className="muted">{r.phone}</div></> },
    { key: 'model', title: 'Dòng xe / Kênh', render: (r) => <><strong>{r.model}</strong><div className="muted">{r.dealerCode} · {r.channel}</div></> },
    { key: 'vin', title: 'Số khung VIN', render: (r) => <span className="mono">{r.vin || 'Chưa gán'}</span> },
    { key: 'netPrice', title: 'Giá trị ròng', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.netPrice)}</span> },
    { key: 'paid', title: 'Đã thu', align: 'right', render: (r) => <span className="tnum" style={{ color: 'var(--ok)', fontWeight: 600 }}>{fmtMoney(r.paid)}</span> },
    { key: 'outstanding', title: 'Còn phải thu', align: 'right', render: (r) => <span className="tnum" style={{ color: r.outstanding > 0 ? 'var(--err)' : 'var(--muted)' }}>{fmtMoney(r.outstanding)}</span> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'createdAt', title: 'Ngày tạo', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
  ];

  const orderStepOrder = ['Draft', 'Signed', 'Deposited', 'Paid', 'Delivered', 'Closed'];
  const currStepIdx = detail ? orderStepOrder.indexOf(detail.status) : -1;

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Đơn Bán hàng &amp; Thu tiền (SalesOrder)</h2>
          <div className="muted">Draft → Signed → Deposited → BankPending → Paid → Delivered (qua DO) → Closed | CancelRequested / ReturnRequested</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}><Plus size={14} /> Tạo Đơn bán mới</button>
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
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Mã đơn, Khách hàng, VIN, Dòng xe..." />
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
        onRowClick={(r) => openDetail(r.code)}
        rowKey={(r) => r.code}
      />

      {detail && (
        <ModalBackdrop className="drawer-bg" onClose={() => setDetail(null)}>
          <div className="drawer">
            <div className="drawer-head">
              <h2>Chi tiết Đơn bán — {detail.code}</h2>
              <button type="button" className="btn xs gray" onClick={() => setDetail(null)}>Đóng</button>
            </div>
            <div className="drawer-body">
              {detail.status !== 'Cancelled' && (
                <div className="stepper">
                  {orderStepOrder.map((st, idx) => (
                    <div key={st} className={`step-node ${idx < currStepIdx ? 'done' : idx === currStepIdx ? 'active' : ''}`}>
                      <span className="step-dot">{idx < currStepIdx ? '✓' : idx + 1}</span>
                      <span className="step-label">{st}</span>
                      {idx < orderStepOrder.length - 1 && <span className="step-line" />}
                    </div>
                  ))}
                </div>
              )}

              <div className="dl">
                <div className="dl-item"><span className="k">Khách hàng</span><span className="v">{detail.customerName} ({detail.phone})</span></div>
                <div className="dl-item"><span className="k">Dòng xe / VIN</span><span className="v">{detail.model}<div className="mono">{detail.vin || 'Chưa gán VIN'}</div></span></div>
                <div className="dl-item"><span className="k">Giá trị ròng</span><span className="v">{fmtMoney(detail.netPrice)} (VAT {detail.vatRate}%){detail.appliedPromoCode && <div className="muted">CTKM: {detail.appliedPromoCode} (-{fmtMoney(detail.promoDiscount)})</div>}</span></div>
                <div className="dl-item"><span className="k">Đã thu / Còn lại</span><span className="v">{fmtMoney(detail.paid)} / <strong style={{ color: detail.outstanding > 0 ? 'var(--err)' : 'var(--ok)' }}>{fmtMoney(detail.outstanding)}</strong></span></div>
              </div>

              {(detail.items || []).length > 0 && (
                <>
                  <div className="section-h">Chi tiết Dòng Sản phẩm &amp; Phụ kiện ({detail.items.length})</div>
                  <div className="table-wrap" style={{ marginBottom: 14 }}>
                    <table>
                      <thead><tr><th>Loại</th><th>Dòng xe / SKU</th><th>VIN</th><th className="right">SL</th><th className="right">Thành tiền</th></tr></thead>
                      <tbody>
                        {detail.items.map((it: any) => (
                          <tr key={it.id}>
                            <td><span className="badge info">{it.skuType}</span></td>
                            <td><strong>{it.model}</strong><div className="muted">{it.note || '—'}</div></td>
                            <td className="mono">{it.vin || '—'}</td>
                            <td className="right tnum">{it.quantity}</td>
                            <td className="right tnum"><strong>{fmtMoney(it.lineTotal)}</strong></td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </>
              )}

              <div className="section-h">Phiếu thu / Hoàn cọc ({detail.payments?.length || 0})</div>
              <div className="table-wrap" style={{ marginBottom: 14 }}>
                <table>
                  <thead>
                    <tr>
                      <th>Loại</th>
                      <th>Phương thức</th>
                      <th>Mã chứng từ</th>
                      <th className="right">Số tiền</th>
                      <th>Thời gian</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(detail.payments || []).length === 0 ? (
                      <tr><td colSpan={5} className="muted">Chưa có giao dịch thanh toán.</td></tr>
                    ) : (
                      detail.payments.map((p: any, idx: number) => (
                        <tr key={idx}>
                          <td><span className={`badge ${p.kind === 'Refund' ? 'danger' : 'success'}`}>{p.kind}</span></td>
                          <td>{p.methodCode}</td>
                          <td className="mono">{p.refNo || '—'}</td>
                          <td className="right tnum">{fmtMoney(p.amount)}</td>
                          <td className="muted">{fmtDT(p.at)}</td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>

              <div className="section-h">Lịch sử Kiểm toán (Audit History)</div>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Hành động</th>
                      <th>Chuyển trạng thái</th>
                      <th>Chi tiết</th>
                      <th>Thời gian</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(detail.auditLogs || []).length === 0 ? (
                      <tr><td colSpan={4} className="muted">Chưa có lịch sử kiểm toán.</td></tr>
                    ) : (
                      detail.auditLogs.map((a: any, idx: number) => (
                        <tr key={idx}>
                          <td><strong>{a.action}</strong></td>
                          <td>{a.fromStatus || '—'} → {a.toStatus || '—'}</td>
                          <td className="muted">{a.detail}</td>
                          <td className="muted">{fmtDT(a.createdAt)}</td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>
            </div>
            <div className="drawer-foot">
              <button type="button" className="btn xs ghost" onClick={() => downloadBinary(`/api/v1/export/orders/${encodeURIComponent(detail.code)}/contract.pdf`, `hop-dong-${detail.code}.pdf`, () => openLogin())}>
                <Printer size={13} /> In HĐ PDF
              </button>
              <button type="button" className="btn xs ghost" onClick={() => downloadBinary(`/api/v1/export/orders/${encodeURIComponent(detail.code)}/delivery.pdf`, `phieu-giao-xe-${detail.code}.pdf`, () => openLogin())}>
                <Printer size={13} /> In Phiếu giao
              </button>
              {detail.status === 'Draft' && (
                <button type="button" className="btn xs primary" onClick={() => doSign(detail.code)}>Ký HĐ</button>
              )}
              {detail.status !== 'Delivered' && detail.status !== 'Closed' && detail.status !== 'Cancelled' && detail.status !== 'Returned' && (
                <>
                  <button type="button" className="btn xs ghost" onClick={() => openAssignVin(detail.code, detail.vin)}>Gán VIN</button>
                  {detail.outstanding > 0 && (
                    <>
                      <button type="button" className="btn xs warning" onClick={() => setPayModal({ code: detail.code, kind: 'Deposit', amount: Math.min(50000000, detail.outstanding), methodCode: 'VietQR', refNo: `DEP-${detail.code}` })}>Thu Cọc</button>
                      <button type="button" className="btn xs success" onClick={() => setPayModal({ code: detail.code, kind: 'Payment', amount: detail.outstanding, methodCode: 'BankTransfer', refNo: `PAY-${detail.code}` })}>Thu Đủ</button>
                    </>
                  )}
                  <button type="button" className="btn xs warning" onClick={() => setCancelModal({ code: detail.code, paid: detail.paid, reason: '', forfeitFee: 0, mode: 'request-cancel' })}>Đề xuất Hủy</button>
                  <button type="button" className="btn xs danger" onClick={() => setCancelModal({ code: detail.code, paid: detail.paid, reason: '', forfeitFee: 0, mode: 'cancel' })}>Hủy HĐ</button>
                </>
              )}
              {detail.status === 'Delivered' && (
                <button type="button" className="btn xs warning" onClick={() => setCancelModal({ code: detail.code, paid: detail.paid, reason: '', forfeitFee: 0, mode: 'request-return' })}>Yêu cầu Hoàn trả</button>
              )}
              {detail.status === 'ReturnRequested' && (
                <button type="button" className="btn xs danger" onClick={() => doCompleteReturn(detail.code)}>Chốt Hoàn kho &amp; Nhả VIN</button>
              )}
              {(detail.status === 'Paid' || detail.status === 'Delivered' || detail.status === 'Closed') && !detail.invoiceNo && (
                <button type="button" className="btn xs teal" onClick={() => setInvModal({ code: detail.code, taxCode: '', address: '', vatRate: detail.vatRate || 10 })}>Xuất HĐĐT TT78</button>
              )}
              {detail.status === 'Delivered' && detail.invoiceNo && (
                <button type="button" className="btn xs success" onClick={() => doClose(detail.code)}>Đóng hồ sơ (Close)</button>
              )}
            </div>
          </div>
        </ModalBackdrop>
      )}

      {createOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setCreateOpen(false)}>
          <form className="modal" onSubmit={handleCreate}>
            <div className="modal-head">
              <h2>Tạo Đơn Bán hàng (SalesOrder)</h2>
              <button type="button" className="btn xs gray" onClick={() => setCreateOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div><label>Khách hàng *</label><input required value={form.customerName} onChange={(e) => setForm({ ...form, customerName: e.target.value })} /></div>
              <div><label>SĐT *</label><input required value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} /></div>
              <div><label>Dòng xe *</label><input required value={form.model} onChange={(e) => setForm({ ...form, model: e.target.value })} /></div>
              <div><label>Số khung VIN (tuỳ chọn)</label><input value={form.vin} onChange={(e) => setForm({ ...form, vin: e.target.value })} /></div>
              <div><label>Đại lý</label><input value={form.dealerCode} onChange={(e) => setForm({ ...form, dealerCode: e.target.value })} /></div>
              <div>
                <label>Kênh bán</label>
                <select value={form.channel} onChange={(e) => setForm({ ...form, channel: e.target.value })}>
                  <option value="Showroom">Showroom</option>
                  <option value="Website">Website</option>
                  <option value="TikTok">TikTok</option>
                  <option value="Shopee">Shopee</option>
                  <option value="B2B_Fleet">B2B_Fleet</option>
                </select>
              </div>
              <div><label>Giá niêm yết (đ) *</label><input type="number" required value={form.listPrice} onChange={(e) => setForm({ ...form, listPrice: Number(e.target.value) })} /></div>
              <div><label>Giảm giá (đ)</label><input type="number" value={form.discount} onChange={(e) => setForm({ ...form, discount: Number(e.target.value) })} /></div>
              <div><label>Mã Khuyến mãi (CTKM)</label><input value={form.promoCode} onChange={(e) => setForm({ ...form, promoCode: e.target.value })} placeholder="VD: KM-TET-26" /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Tạo Đơn</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {vinModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setVinModal(null)}>
          <form className="modal" style={{ width: 'min(520px, 100%)' }} onSubmit={handleAssignVin}>
            <div className="modal-head">
              <h2>Gán Số khung VIN từ Kho — {vinModal.code}</h2>
              <button type="button" className="btn xs gray" onClick={() => setVinModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <div style={{ marginBottom: 10 }}>
                <label>Chọn nhanh VIN sẵn sàng trong kho ({availableVins.length} xe)</label>
                <select value={vinModal.vin} onChange={(e) => setVinModal({ ...vinModal, vin: e.target.value })}>
                  <option value="">-- Nhập tay hoặc chọn VIN --</option>
                  {availableVins.map((v) => (
                    <option key={v.vin} value={v.vin}>{v.vin} · {v.modelName} ({v.colorName}) — {v.warehouseName}</option>
                  ))}
                </select>
              </div>
              <div>
                <label>Số khung VIN *</label>
                <input required value={vinModal.vin} onChange={(e) => setVinModal({ ...vinModal, vin: e.target.value })} />
              </div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setVinModal(null)}>Hủy</button>
              <button type="submit" className="btn sm">Xác nhận Gán VIN</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {payModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setPayModal(null)}>
          <form className="modal" style={{ width: 'min(480px, 100%)' }} onSubmit={handlePay}>
            <div className="modal-head">
              <h2>{payModal.kind === 'Deposit' ? 'Thu tiền Đặt cọc' : 'Thu Thanh toán'} — {payModal.code}</h2>
              <button type="button" className="btn xs gray" onClick={() => setPayModal(null)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div><label>Số tiền thu (đ) *</label><input type="number" required min={1} value={payModal.amount} onChange={(e) => setPayModal({ ...payModal, amount: Number(e.target.value) })} /></div>
              <div>
                <label>Phương thức</label>
                <select value={payModal.methodCode} onChange={(e) => setPayModal({ ...payModal, methodCode: e.target.value })}>
                  <option value="VietQR">VietQR</option>
                  <option value="MiniPay">MiniPay</option>
                  <option value="BankTransfer">Chuyển khoản NH</option>
                  <option value="BankLoan">Giải ngân Ngân hàng</option>
                  <option value="Cash">Tiền mặt</option>
                </select>
              </div>
              <div style={{ gridColumn: '1 / -1' }}><label>Mã chứng từ / RefNo *</label><input required value={payModal.refNo} onChange={(e) => setPayModal({ ...payModal, refNo: e.target.value })} /></div>
              {(payModal.methodCode === 'VietQR' || payModal.methodCode === 'BankTransfer') && (
                <div style={{ gridColumn: '1 / -1', background: '#f0f9ff', border: '1px solid #bae6fd', borderRadius: 10, padding: 12, display: 'flex', gap: 12, alignItems: 'center' }}>
                  <svg width="64" height="64" viewBox="0 0 64 64" aria-label="VietQR Deposit">
                    <rect width="64" height="64" rx="6" fill="#fff" stroke="#0284c7" strokeWidth="2" />
                    <rect x="8" y="8" width="16" height="16" fill="#0f172a" />
                    <rect x="40" y="8" width="16" height="16" fill="#0f172a" />
                    <rect x="8" y="40" width="16" height="16" fill="#0f172a" />
                    <rect x="28" y="28" width="8" height="8" fill="#0284c7" />
                    <rect x="40" y="32" width="14" height="6" fill="#0f172a" />
                    <rect x="30" y="42" width="18" height="14" fill="#0f172a" />
                  </svg>
                  <div style={{ fontSize: 12 }}>
                    <div style={{ fontWeight: 700, color: '#0369a1' }}>Mã VietQR Thu Cọc / Thanh toán Showroom</div>
                    <div>NH Techcombank · STK: <strong className="mono">1903888999001</strong></div>
                    <div>Số tiền: <strong>{fmtMoney(payModal.amount)}</strong> · ND: <strong className="mono">{payModal.refNo || `COC ${payModal.code}`}</strong></div>
                  </div>
                </div>
              )}
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setPayModal(null)}>Hủy</button>
              <button type="submit" className="btn success sm">Xác nhận Thu tiền</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {invModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setInvModal(null)}>
          <form className="modal" style={{ width: 'min(480px, 100%)' }} onSubmit={handleInvoice}>
            <div className="modal-head">
              <h2>Phát hành Hóa đơn GTGT TT78 — {invModal.code}</h2>
              <button type="button" className="btn xs gray" onClick={() => setInvModal(null)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div><label>Mã số thuế / CCCD người mua *</label><input required value={invModal.taxCode} onChange={(e) => setInvModal({ ...invModal, taxCode: e.target.value })} placeholder="Nhập MST thực tế..." /></div>
              <div>
                <label>Thuế suất GTGT</label>
                <select value={invModal.vatRate} onChange={(e) => setInvModal({ ...invModal, vatRate: Number(e.target.value) })}>
                  <option value={10}>10%</option>
                  <option value={8}>8% (Nghị quyết giảm VAT)</option>
                  <option value={5}>5%</option>
                  <option value={0}>0%</option>
                </select>
              </div>
              <div style={{ gridColumn: '1 / -1' }}><label>Địa chỉ xuất hóa đơn *</label><input required value={invModal.address} onChange={(e) => setInvModal({ ...invModal, address: e.target.value })} placeholder="Nhập địa chỉ khách hàng..." /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setInvModal(null)}>Hủy</button>
              <button type="submit" className="btn teal sm">Phát hành HĐĐT</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {cancelModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setCancelModal(null)}>
          <form className="modal" style={{ width: 'min(480px, 100%)' }} onSubmit={handleCancel}>
            <div className="modal-head">
              <h2>
                {cancelModal.mode === 'request-cancel'
                  ? 'Đề xuất Hủy HĐ & Lập Phiếu hoàn cọc'
                  : cancelModal.mode === 'request-return'
                    ? 'Yêu cầu Hoàn trả xe (Return)'
                    : 'Hủy Hợp đồng & Hoàn cọc'} — {cancelModal.code}
              </h2>
              <button type="button" className="btn xs gray" onClick={() => setCancelModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <div className="muted" style={{ marginBottom: 10 }}>
                Số tiền khách đã nộp: <strong>{fmtMoney(cancelModal.paid)}</strong>.{' '}
                {cancelModal.mode === 'request-cancel'
                  ? 'Hệ thống sẽ chuyển đơn sang CancelRequested và tạo Phiếu chi hoàn cọc chờ kế toán duyệt.'
                  : cancelModal.mode === 'request-return'
                    ? 'Sau khi xác nhận hoàn kho, VIN sẽ được nhả về Available và lập chứng từ hoàn trả.'
                    : 'Hệ thống sẽ tự động nhả VIN và hủy Lệnh giao xe đang mở.'}
              </div>
              {(cancelModal.paid > 0 || cancelModal.mode === 'request-return') && (
                <div style={{ marginBottom: 10 }}>
                  <label>
                    {cancelModal.mode === 'request-return' ? 'Phí hoàn trả / khấu hao (đ)' : 'Phí phạt hủy cọc (đ)'} — Hoàn lại:{' '}
                    {fmtMoney(Math.max(0, cancelModal.paid - cancelModal.forfeitFee))}
                  </label>
                  <input type="number" min={0} max={Math.max(cancelModal.paid, 9999999999)} value={cancelModal.forfeitFee} onChange={(e) => setCancelModal({ ...cancelModal, forfeitFee: Number(e.target.value) })} />
                </div>
              )}
              <div>
                <label>{cancelModal.mode === 'request-return' ? 'Lý do hoàn trả xe *' : 'Lý do hủy hợp đồng *'}</label>
                <textarea required rows={3} value={cancelModal.reason} onChange={(e) => setCancelModal({ ...cancelModal, reason: e.target.value })} placeholder="Nhập lý do thực tế..." />
              </div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCancelModal(null)}>Đóng</button>
              <button type="submit" className="btn danger sm">
                {cancelModal.mode === 'request-cancel' ? 'Gửi Đề xuất Hủy' : cancelModal.mode === 'request-return' ? 'Gửi Yêu cầu Hoàn trả' : 'Xác nhận Hủy HĐ'}
              </button>
            </div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
