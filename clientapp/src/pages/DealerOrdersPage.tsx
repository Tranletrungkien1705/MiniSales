import React, { useEffect, useState } from 'react';
import { Plus } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { ModalBackdrop } from '../components/BackdropModal';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const DealerOrdersPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [dealer, setDealer] = useState('');

  const [detail, setDetail] = useState<any>(null);
  const [app1Qtys, setApp1Qtys] = useState<Record<string, number>>({});
  const [rejectModal, setRejectModal] = useState<{ orderNo: string; reason: string; mode: 'reject' | 'override' } | null>(null);
  const [vinAllocInput, setVinAllocInput] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [form, setForm] = useState({ dealerCode: 'VN001', dealerName: 'Hyundai Đông Đô', orderType: 'Plan', orderMonth: '2026-05', salesPolicyCode: 'CSC', model: 'Santa Fe 2.5 HTRAC', specCode: 'SF25-PRE', colorCode: 'Trắng', requestedQuantity: 3, unitPrice: 1240000000, remark: '' });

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

  useVinaPageExport({
    title: 'Đơn Đặt hàng Đại lý B2B',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Đơn Đặt hàng Đại lý B2B',
      ['Số Đơn ĐL', 'Mã ĐL', 'Tên Đại lý', 'Loại đơn', 'Tháng đặt', 'Chính sách', 'Tổng SL (xe)', 'Tổng giá trị (đ)', 'Trạng thái', 'Ngày lập'],
      rows.map((r) => [r.orderNo, r.dealerCode, r.dealerName, r.orderType, r.orderMonth, r.salesPolicyCode || 'STANDARD', r.totalQuantity, r.totalAmount, r.status, fmtDT(r.createdAt)]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH ĐƠN ĐẶT HÀNG ĐẠI LÝ B2B',
      ['Số Đơn ĐL', 'Đại lý', 'Loại / Tháng', 'Chính sách', 'SL', 'Tổng giá trị', 'Trạng thái'],
      rows.map((r) => [r.orderNo, `${r.dealerCode} - ${r.dealerName}`, `${r.orderType} · ${r.orderMonth}`, r.salesPolicyCode || 'STANDARD', r.totalQuantity, fmtMoney(r.totalAmount), r.status]),
      () => openLogin()
    ),
  }, [rows, openLogin]);

  const openDetail = async (orderNo: string) => {
    try {
      const d = await apiFetch<any>(`/api/dealer-orders/${encodeURIComponent(orderNo)}`, {}, () => openLogin());
      setDetail(d);
      const qMap: Record<string, number> = {};
      (d.items || []).forEach((it: any) => {
        qMap[it.id] = it.approvedQuantity > 0 ? it.approvedQuantity : it.requestedQuantity;
      });
      setApp1Qtys(qMap);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const r = await apiFetch<any>('/api/dealer-orders', {
        method: 'POST',
        body: JSON.stringify({
          dealerCode: form.dealerCode,
          dealerName: form.dealerName,
          orderType: form.orderType,
          orderMonth: form.orderMonth,
          salesPolicyCode: form.salesPolicyCode,
          remark: form.remark,
          items: [{ model: form.model, specCode: form.specCode, colorCode: form.colorCode, requestedQuantity: Number(form.requestedQuantity), unitPrice: Number(form.unitPrice) }],
        }),
      }, () => openLogin());
      showFlash(true, `Đã lập Đơn Đại lý ${r.orderNo}`);
      setCreateOpen(false);
      await load(1, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const approve1 = async () => {
    if (!detail) return;
    try {
      const itemQuantities = (detail.items || []).map((it: any) => ({
        model: it.model,
        colorCode: it.colorCode,
        approvedQuantity: Number(app1Qtys[it.id] ?? it.requestedQuantity),
      }));
      await apiFetch(`/api/dealer-orders/${encodeURIComponent(detail.orderNo)}/approve1`, {
        method: 'POST',
        body: JSON.stringify({ itemQuantities, remark: 'Điều phối số lượng cấp 1' }),
      }, () => openLogin());
      showFlash(true, `Đã duyệt Cấp 1 & đồng bộ lại tổng tiền ${detail.orderNo}`);
      await load(page, pageSize);
      await openDetail(detail.orderNo);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const approve2 = async (orderNo: string) => {
    try {
      await apiFetch(`/api/dealer-orders/${encodeURIComponent(orderNo)}/approve2`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã chốt duyệt Cấp 2 (${orderNo})`);
      await load(page, pageSize);
      if (detail?.orderNo === orderNo) await openDetail(orderNo);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleReject = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!rejectModal) return;
    try {
      const ep = rejectModal.mode === 'override'
        ? `/api/v1/dealer-orders/${encodeURIComponent(rejectModal.orderNo)}/credit-override`
        : `/api/dealer-orders/${encodeURIComponent(rejectModal.orderNo)}/reject`;
      await apiFetch(ep, {
        method: 'POST',
        body: JSON.stringify({ reason: rejectModal.reason }),
      }, () => openLogin());
      showFlash(true, `${rejectModal.mode === 'override' ? 'Đã mở khóa CreditHold' : 'Đã từ chối đơn'} ${rejectModal.orderNo}`);
      setRejectModal(null);
      await load(page, pageSize);
      if (detail?.orderNo === rejectModal.orderNo) await openDetail(rejectModal.orderNo);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const b2bAction = async (orderNo: string, subPath: string, body?: any) => {
    try {
      await apiFetch(`/api/v1/dealer-orders/${encodeURIComponent(orderNo)}/${subPath}`, {
        method: 'POST',
        body: body ? JSON.stringify(body) : undefined,
      }, () => openLogin());
      showFlash(true, `Đã cập nhật ${orderNo} (${subPath})`);
      await load(page, pageSize);
      if (detail?.orderNo === orderNo) await openDetail(orderNo);
    } catch (err: any) { showFlash(false, err.message); }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'orderNo', title: 'Số Đơn ĐL', render: (r) => <span className="mono">{r.orderNo}</span> },
    { key: 'dealer', title: 'Đại lý', render: (r) => <><strong>{r.dealerName}</strong><div className="mono">{r.dealerCode}</div></> },
    { key: 'type', title: 'Loại / Tháng', render: (r) => <><span className="badge secondary">{r.orderType}</span> <span className="mono">{r.orderMonth}</span></> },
    { key: 'policy', title: 'Chính sách', render: (r) => <span className="badge primary">{r.salesPolicyCode || 'STANDARD'}</span> },
    { key: 'qty', title: 'Tổng SL', align: 'right', render: (r) => <strong className="tnum">{r.totalQuantity} xe</strong> },
    { key: 'amount', title: 'Tổng giá trị', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.totalAmount)}</strong> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'createdAt', title: 'Ngày lập', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Đơn Đặt hàng Đại lý B2B (Wholesale Plan &amp; Unplan)</h2>
          <div className="muted">Pending → CreditHold / Approved1 → Approved2 → VinAllocated → Dispatched → Completed</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}><Plus size={14} /> Tạo Đơn Đại lý</button>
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
          <input value={dealer} onChange={(e) => setDealer(e.target.value)} placeholder="VN001, OMNI-HN..." />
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
        onRowClick={(r) => openDetail(r.orderNo)}
        rowKey={(r) => r.orderNo}
      />

      {detail && (
        <ModalBackdrop className="drawer-bg" onClose={() => setDetail(null)}>
          <div className="drawer">
            <div className="drawer-head">
              <h2>Chi tiết Đơn Đại lý — {detail.orderNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setDetail(null)}>Đóng</button>
            </div>
            <div className="drawer-body">
              <div className="dl">
                <div className="dl-item"><span className="k">Đại lý</span><span className="v">{detail.dealerName} ({detail.dealerCode})</span></div>
                <div className="dl-item"><span className="k">Trạng thái</span><span className="v"><StatusBadge status={detail.status} /></span></div>
                <div className="dl-item"><span className="k">Tổng số lượng</span><span className="v">{detail.totalQuantity} xe</span></div>
                <div className="dl-item"><span className="k">Tổng giá trị DB</span><span className="v">{fmtMoney(detail.totalAmount)}</span></div>
              </div>

              <div className="section-h">Chi tiết dòng xe ({detail.items?.length || 0})</div>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Dòng xe / Màu</th>
                      <th className="right">SL Đặt</th>
                      <th className="right">SL Duyệt</th>
                      <th className="right">Đơn giá</th>
                      <th className="right">Thành tiền</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(detail.items || []).map((it: any) => (
                      <tr key={it.id}>
                        <td><strong>{it.model}</strong><div className="muted">{it.specCode} · {it.colorCode}</div></td>
                        <td className="right tnum">{it.requestedQuantity}</td>
                        <td className="right tnum">
                          {detail.status === 'Pending' ? (
                            <input
                              type="number"
                              min={0}
                              max={it.requestedQuantity}
                              style={{ width: 64, textAlign: 'right' }}
                              value={app1Qtys[it.id] ?? it.requestedQuantity}
                              onChange={(e) => setApp1Qtys({ ...app1Qtys, [it.id]: Number(e.target.value) })}
                            />
                          ) : (
                            it.approvedQuantity
                          )}
                        </td>
                        <td className="right tnum">{fmtMoney(it.unitPrice)}</td>
                        <td className="right tnum"><strong>{fmtMoney(it.totalAmount)}</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              {detail.rejectReason && <div className="flash err" style={{ marginTop: 12 }}>Lý do từ chối: {detail.rejectReason}</div>}
              {detail.status === 'Approved2' && (
                <div style={{ marginTop: 12 }}>
                  <label>Phân bổ Số khung VIN xuất kho B2B (cách nhau dấu phẩy)</label>
                  <div className="row">
                    <input value={vinAllocInput} onChange={(e) => setVinAllocInput(e.target.value)} placeholder="KMHS26VIN00000101, KMHT26VIN00000201" />
                    <button type="button" className="btn sm primary" onClick={() => b2bAction(detail.orderNo, 'allocate-vins', { vins: vinAllocInput.split(',').map((s) => s.trim()).filter(Boolean) })}>Phân bổ VIN</button>
                  </div>
                </div>
              )}
            </div>
            <div className="drawer-foot">
              {detail.status === 'Pending' && <button type="button" className="btn sm primary" onClick={approve1}>Duyệt Cấp 1 (Lưu SL duyệt)</button>}
              {detail.status === 'CreditHold' && <button type="button" className="btn sm warning" onClick={() => setRejectModal({ orderNo: detail.orderNo, reason: '', mode: 'override' })}>Mở khóa Tín dụng (CFO)</button>}
              {detail.status === 'Approved1' && <button type="button" className="btn sm success" onClick={() => approve2(detail.orderNo)}>Chốt Duyệt Cấp 2</button>}
              {(detail.status === 'Approved2' || detail.status === 'VinAllocated') && <button type="button" className="btn sm teal" onClick={() => b2bAction(detail.orderNo, 'dispatch')}>Xuất kho B2B</button>}
              {(detail.status === 'Dispatched' || detail.status === 'VinAllocated') && <button type="button" className="btn sm success" onClick={() => b2bAction(detail.orderNo, 'complete')}>Hoàn tất B2B</button>}
              {(detail.status === 'Pending' || detail.status === 'Approved1' || detail.status === 'CreditHold') && (
                <button type="button" className="btn sm danger" onClick={() => setRejectModal({ orderNo: detail.orderNo, reason: '', mode: 'reject' })}>Từ chối</button>
              )}
            </div>
          </div>
        </ModalBackdrop>
      )}

      {createOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setCreateOpen(false)}>
          <form className="modal" onSubmit={handleCreate}>
            <div className="modal-head">
              <h2>Tạo Đơn Đặt hàng Đại lý</h2>
              <button type="button" className="btn xs gray" onClick={() => setCreateOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div><label>Mã Đại lý *</label><input required value={form.dealerCode} onChange={(e) => setForm({ ...form, dealerCode: e.target.value })} /></div>
              <div><label>Tên Đại lý</label><input value={form.dealerName} onChange={(e) => setForm({ ...form, dealerName: e.target.value })} /></div>
              <div>
                <label>Loại đơn</label>
                <select value={form.orderType} onChange={(e) => setForm({ ...form, orderType: e.target.value })}>
                  <option value="Plan">Plan (Kế hoạch)</option>
                  <option value="Unplan">Unplan (Bổ sung)</option>
                </select>
              </div>
              <div><label>Tháng đặt (yyyy-MM) *</label><input required value={form.orderMonth} onChange={(e) => setForm({ ...form, orderMonth: e.target.value })} /></div>
              <div><label>Dòng xe *</label><input required value={form.model} onChange={(e) => setForm({ ...form, model: e.target.value })} /></div>
              <div><label>Màu xe</label><input value={form.colorCode} onChange={(e) => setForm({ ...form, colorCode: e.target.value })} /></div>
              <div><label>Số lượng *</label><input type="number" min={1} required value={form.requestedQuantity} onChange={(e) => setForm({ ...form, requestedQuantity: Number(e.target.value) })} /></div>
              <div><label>Đơn giá bán buôn (đ) *</label><input type="number" min={1} required value={form.unitPrice} onChange={(e) => setForm({ ...form, unitPrice: Number(e.target.value) })} /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Gửi Đơn Đại lý</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {rejectModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setRejectModal(null)}>
          <form className="modal" style={{ width: 'min(440px, 100%)' }} onSubmit={handleReject}>
            <div className="modal-head">
              <h2>{rejectModal.mode === 'override' ? 'Mở khóa CreditHold' : 'Từ chối Đơn Đại lý'} — {rejectModal.orderNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setRejectModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <label>{rejectModal.mode === 'override' ? 'Lý do phê duyệt vượt hạn mức tín dụng *' : 'Lý do từ chối *'}</label>
              <textarea required rows={3} value={rejectModal.reason} onChange={(e) => setRejectModal({ ...rejectModal, reason: e.target.value })} placeholder="Nhập nội dung thực tế..." />
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setRejectModal(null)}>Đóng</button>
              <button type="submit" className={`btn sm ${rejectModal.mode === 'override' ? 'warning' : 'danger'}`}>{rejectModal.mode === 'override' ? 'Mở khóa' : 'Xác nhận Từ chối'}</button>
            </div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
