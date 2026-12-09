import React, { useEffect, useState } from 'react';
import { AlertTriangle, BellRing, CheckCircle2, ShieldAlert, ShieldCheck, XCircle } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';
import { ModalBackdrop } from '../components/BackdropModal';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const ApprovalsDeskPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [tab, setTab] = useState<'quotes' | 'credit' | 'sla'>('quotes');
  const [quotes, setQuotes] = useState<any[]>([]);
  const [dealerOrders, setDealerOrders] = useState<any[]>([]);
  const [slaAlerts, setSlaAlerts] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [reasonModal, setReasonModal] = useState<{ kind: 'quote-reject' | 'dealer-reject' | 'dealer-override'; code: string; reason: string } | null>(null);

  const loadAll = async () => {
    setLoading(true);
    try {
      const [qRes, dRes, sRes] = await Promise.all([
        apiFetch<any>('/api/quotations?page=1&pageSize=100', {}, () => openLogin()),
        apiFetch<any>('/api/dealer-orders?page=1&pageSize=100', {}, () => openLogin()),
        apiFetch<any>('/api/v1/sla-alerts?status=Open&page=1&pageSize=50', {}, () => openLogin()),
      ]);
      const allQuotes: any[] = qRes.items || [];
      setQuotes(allQuotes.filter((x) => x.status === 'PendingApproval' || (x.status === 'Draft' && x.requiresApproval)));
      const allDealers: any[] = dRes.items || [];
      setDealerOrders(allDealers.filter((x) => ['Pending', 'CreditHold', 'Approved1'].includes(x.status)));
      setSlaAlerts(sRes.items || []);
    } catch (e: any) {
      showFlash(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadAll();
  }, []);

  useVinaPageExport({
    title: 'Bàn Phê duyệt Chiết khấu & Hạn mức Đại lý',
    onExportExcel: () => {
      if (tab === 'quotes') {
        return exportCurrentTable(
          'xlsx',
          'Hàng đợi Duyệt Chiết khấu Báo giá',
          ['Số Báo giá', 'Khách hàng', 'SĐT', 'Dòng xe', 'Đại lý', 'TVBH', 'Giá niêm yết', 'Chiết khấu %', 'Giá sau giảm', 'Trạng thái'],
          quotes.map((q) => [q.quoteNo, q.customerName, q.phone, q.model, q.dealerCode, q.salesConsultant || '', q.listPrice, q.discountPercent, q.totalPrice, q.status]),
          () => openLogin()
        );
      }
      if (tab === 'credit') {
        return exportCurrentTable(
          'xlsx',
          'Hàng đợi Duyệt Hạn mức Đơn Đại lý',
          ['Số Đơn ĐL', 'Mã ĐL', 'Tên Đại lý', 'Loại đơn', 'Tổng SL', 'Tổng giá trị', 'Trạng thái', 'Ngày lập'],
          dealerOrders.map((d) => [d.orderNo, d.dealerCode, d.dealerName, d.orderType, d.totalQuantity, d.totalAmount, d.status, fmtDT(d.createdAt)]),
          () => openLogin()
        );
      }
      return exportCurrentTable(
        'xlsx',
        'Cảnh báo SLA Đang mở',
        ['Mã cảnh báo', 'Quy tắc', 'Mức độ', 'Chứng từ', 'Tiêu đề', 'Nội dung', 'Phụ trách', 'Trạng thái'],
        slaAlerts.map((s) => [s.alertCode, s.ruleId, s.severity, s.entityCode, s.title, s.message, s.assignedTo || '', s.status]),
        () => openLogin()
      );
    },
    onExportPdf: () => {
      if (tab === 'quotes') {
        return exportCurrentTable(
          'pdf',
          'HÀNG ĐỢI PHÊ DUYỆT CHIẾT KHẤU (>10%)',
          ['Số Báo giá', 'Khách hàng', 'Dòng xe', 'Niêm yết', 'CK %', 'Sau giảm', 'Trạng thái'],
          quotes.map((q) => [q.quoteNo, q.customerName, q.model, fmtMoney(q.listPrice), `${q.discountPercent}%`, fmtMoney(q.totalPrice), q.status]),
          () => openLogin()
        );
      }
      if (tab === 'credit') {
        return exportCurrentTable(
          'pdf',
          'HÀNG ĐỢI DUYỆT HẠN MỨC & ĐƠN ĐẠI LÝ',
          ['Số Đơn ĐL', 'Đại lý', 'Loại', 'SL', 'Tổng giá trị', 'Trạng thái'],
          dealerOrders.map((d) => [d.orderNo, `${d.dealerCode} - ${d.dealerName}`, d.orderType, d.totalQuantity, fmtMoney(d.totalAmount), d.status]),
          () => openLogin()
        );
      }
      return exportCurrentTable(
        'pdf',
        'CẢNH BÁO SLA ĐANG MỞ',
        ['Mã SLA', 'Mức độ', 'Chứng từ', 'Nội dung', 'Phụ trách', 'Trạng thái'],
        slaAlerts.map((s) => [s.alertCode, s.severity, s.entityCode, s.title, s.assignedTo || '—', s.status]),
        () => openLogin()
      );
    },
  }, [tab, quotes, dealerOrders, slaAlerts, openLogin]);

  const actQuote = async (quoteNo: string, op: 'submit-approval' | 'approve') => {
    try {
      await apiFetch(`/api/v1/quotations/${encodeURIComponent(quoteNo)}/${op}`, { method: 'POST' }, () => openLogin());
      showFlash(true, op === 'approve' ? `Đã phê duyệt chiết khấu ${quoteNo}` : `Đã trình duyệt ${quoteNo}`);
      await loadAll();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const actDealer = async (orderNo: string, op: 'approve1' | 'approve2') => {
    try {
      await apiFetch(`/api/dealer-orders/${encodeURIComponent(orderNo)}/${op}`, { method: 'POST', body: op === 'approve1' ? JSON.stringify({ remark: 'TPKD duyệt cấp 1 trên Bàn Duyệt B3' }) : undefined }, () => openLogin());
      showFlash(true, `Đã xử lý ${op.toUpperCase()} cho đơn ĐL ${orderNo}`);
      await loadAll();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const submitReason = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!reasonModal) return;
    try {
      if (reasonModal.kind === 'quote-reject') {
        await apiFetch(`/api/v1/quotations/${encodeURIComponent(reasonModal.code)}/reject`, {
          method: 'POST',
          body: JSON.stringify({ reason: reasonModal.reason }),
        }, () => openLogin());
        showFlash(true, `Đã từ chối báo giá ${reasonModal.code}`);
      } else if (reasonModal.kind === 'dealer-override') {
        await apiFetch(`/api/v1/dealer-orders/${encodeURIComponent(reasonModal.code)}/credit-override`, {
          method: 'POST',
          body: JSON.stringify({ reason: reasonModal.reason }),
        }, () => openLogin());
        showFlash(true, `Đã mở khóa hạn mức CreditHold cho ${reasonModal.code}`);
      } else {
        await apiFetch(`/api/dealer-orders/${encodeURIComponent(reasonModal.code)}/reject`, {
          method: 'POST',
          body: JSON.stringify({ reason: reasonModal.reason }),
        }, () => openLogin());
        showFlash(true, `Đã từ chối đơn ĐL ${reasonModal.code}`);
      }
      setReasonModal(null);
      await loadAll();
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const runSlaSweep = async () => {
    try {
      const res = await apiFetch<any>('/api/v1/sla-alerts/sweep', { method: 'POST' }, () => openLogin());
      showFlash(true, `Quét SLA xong: tạo ${res.createdAlerts || 0} cảnh báo mới.`);
      await loadAll();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const resolveSla = async (alertCode: string) => {
    try {
      await apiFetch(`/api/v1/sla-alerts/${encodeURIComponent(alertCode)}/resolve`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã đóng cảnh báo ${alertCode}`);
      await loadAll();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h2 className="card-title">B3 · Bàn Phê duyệt Chiết khấu (&gt;10%) &amp; Hạn mức Đại lý (TPKD)</h2>
            <div className="muted">Kiểm soát rò rỉ biên lợi nhuận, duyệt báo giá vượt ngưỡng TVBH và giải tỏa CreditHold B2B</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm ghost" onClick={() => void loadAll()}>Làm mới</button>
            <button type="button" className="btn sm warning" onClick={() => void runSlaSweep()}>
              <BellRing size={14} /> Quét SLA Tự động
            </button>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginBottom: 12 }}>
          <div className="kpi" onClick={() => setTab('quotes')}>
            <div className="kpi-top"><span className="kpi-label">Báo giá chờ duyệt CK &gt;10%</span><span className="kpi-icon"><AlertTriangle size={16} /></span></div>
            <div className="kpi-val" style={{ color: quotes.length > 0 ? 'var(--warn)' : 'var(--ok)' }}>{quotes.length}</div>
            <div className="kpi-sub">Ngưỡng TVBH ≤10% · Trên 10% cần TPKD duyệt</div>
          </div>
          <div className="kpi" onClick={() => setTab('credit')}>
            <div className="kpi-top"><span className="kpi-label">Đơn ĐL chờ duyệt / CreditHold</span><span className="kpi-icon"><ShieldAlert size={16} /></span></div>
            <div className="kpi-val" style={{ color: dealerOrders.some((d) => d.status === 'CreditHold') ? 'var(--err)' : 'var(--brand)' }}>{dealerOrders.length}</div>
            <div className="kpi-sub">CreditHold: {dealerOrders.filter((d) => d.status === 'CreditHold').length} · Chờ C1/C2: {dealerOrders.filter((d) => d.status !== 'CreditHold').length}</div>
          </div>
          <div className="kpi" onClick={() => setTab('sla')}>
            <div className="kpi-top"><span className="kpi-label">Cảnh báo SLA đang mở</span><span className="kpi-icon"><BellRing size={16} /></span></div>
            <div className="kpi-val">{slaAlerts.length}</div>
            <div className="kpi-sub">Báo giá sắp hết hạn / Quá hạn cọc</div>
          </div>
        </div>

        <div className="row" style={{ gap: 8, borderBottom: '1px solid var(--border)', paddingBottom: 10 }}>
          <button type="button" className={`btn sm ${tab === 'quotes' ? '' : 'ghost'}`} onClick={() => setTab('quotes')}>
            1. Duyệt Chiết khấu Báo giá ({quotes.length})
          </button>
          <button type="button" className={`btn sm ${tab === 'credit' ? '' : 'ghost'}`} onClick={() => setTab('credit')}>
            2. Duyệt Hạn mức &amp; Đơn Đại lý ({dealerOrders.length})
          </button>
          <button type="button" className={`btn sm ${tab === 'sla' ? '' : 'ghost'}`} onClick={() => setTab('sla')}>
            3. Cảnh báo SLA ({slaAlerts.length})
          </button>
        </div>
      </div>

      {loading && <div className="card muted">Đang tải hàng đợi phê duyệt...</div>}

      {!loading && tab === 'quotes' && (
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Hàng đợi Phê duyệt Chiết khấu Báo giá (&gt;10% Guard)</h3>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Số Báo giá</th>
                  <th>Khách hàng</th>
                  <th>Dòng xe / Đại lý</th>
                  <th className="right">Niêm yết</th>
                  <th className="right">Chiết khấu</th>
                  <th className="right">Giá sau giảm</th>
                  <th>Trạng thái</th>
                  <th>Thao tác TPKD</th>
                </tr>
              </thead>
              <tbody>
                {quotes.length === 0 && (
                  <tr><td colSpan={8} className="muted" style={{ padding: 18 }}>Không có báo giá nào chờ duyệt chiết khấu.</td></tr>
                )}
                {quotes.map((q) => (
                  <tr key={q.quoteNo}>
                    <td className="mono"><strong>{q.quoteNo}</strong></td>
                    <td><strong>{q.customerName}</strong><div className="muted">{q.phone}</div></td>
                    <td>{q.model}<div className="muted">{q.dealerCode} · {q.salesConsultant || 'TVBH'}</div></td>
                    <td className="right tnum">{fmtMoney(q.listPrice)}</td>
                    <td className="right"><span className="badge danger">{q.discountPercent}%</span></td>
                    <td className="right tnum"><strong>{fmtMoney(q.totalPrice)}</strong></td>
                    <td><StatusBadge status={q.status} /></td>
                    <td>
                      <div className="row" style={{ gap: 6 }}>
                        {q.status === 'Draft' && (
                          <button type="button" className="btn xs warning" onClick={() => void actQuote(q.quoteNo, 'submit-approval')}>Trình duyệt</button>
                        )}
                        {q.status === 'PendingApproval' && (
                          <>
                            <button type="button" className="btn xs success" onClick={() => void actQuote(q.quoteNo, 'approve')}>
                              <CheckCircle2 size={12} /> Phê duyệt
                            </button>
                            <button type="button" className="btn xs danger" onClick={() => setReasonModal({ kind: 'quote-reject', code: q.quoteNo, reason: '' })}>
                              <XCircle size={12} /> Từ chối
                            </button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {!loading && tab === 'credit' && (
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Hàng đợi Duyệt Hạn mức Đại lý B2B (C1 / C2 / CreditOverride)</h3>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Số Đơn ĐL</th>
                  <th>Đại lý</th>
                  <th>Loại / Chính sách</th>
                  <th className="right">SL Xe</th>
                  <th className="right">Tổng giá trị</th>
                  <th>Trạng thái</th>
                  <th>Ngày lập</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {dealerOrders.length === 0 && (
                  <tr><td colSpan={8} className="muted" style={{ padding: 18 }}>Không có đơn đại lý nào đang chờ duyệt hoặc khóa hạn mức.</td></tr>
                )}
                {dealerOrders.map((d) => (
                  <tr key={d.orderNo}>
                    <td className="mono"><strong>{d.orderNo}</strong></td>
                    <td><strong>{d.dealerName}</strong><div className="mono muted">{d.dealerCode}</div></td>
                    <td><span className="badge secondary">{d.orderType}</span> <span className="badge primary">{d.salesPolicyCode || 'CSC'}</span></td>
                    <td className="right tnum">{d.totalQuantity} xe</td>
                    <td className="right tnum"><strong>{fmtMoney(d.totalAmount)}</strong></td>
                    <td><StatusBadge status={d.status} /></td>
                    <td className="muted">{fmtDT(d.createdAt)}</td>
                    <td>
                      <div className="row" style={{ gap: 6 }}>
                        {d.status === 'Pending' && (
                          <button type="button" className="btn xs primary" onClick={() => void actDealer(d.orderNo, 'approve1')}>Duyệt C1</button>
                        )}
                        {d.status === 'Approved1' && (
                          <button type="button" className="btn xs success" onClick={() => void actDealer(d.orderNo, 'approve2')}>Chốt C2</button>
                        )}
                        {d.status === 'CreditHold' && (
                          <button type="button" className="btn xs warning" onClick={() => setReasonModal({ kind: 'dealer-override', code: d.orderNo, reason: 'Đã bổ sung bảo lãnh thanh toán NH' })}>
                            <ShieldCheck size={12} /> Mở CreditHold
                          </button>
                        )}
                        <button type="button" className="btn xs danger" onClick={() => setReasonModal({ kind: 'dealer-reject', code: d.orderNo, reason: '' })}>Từ chối</button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {!loading && tab === 'sla' && (
        <div className="card">
          <div className="card-header">
            <h3 className="card-title">Cảnh báo SLA Tự động đang mở</h3>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã Alert</th>
                  <th>Rule</th>
                  <th>Mức độ</th>
                  <th>Chứng từ</th>
                  <th>Nội dung</th>
                  <th>Phụ trách</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {slaAlerts.length === 0 && (
                  <tr><td colSpan={7} className="muted" style={{ padding: 18 }}>Không có cảnh báo SLA nào đang mở.</td></tr>
                )}
                {slaAlerts.map((a) => (
                  <tr key={a.alertCode}>
                    <td className="mono">{a.alertCode}</td>
                    <td className="mono">{a.ruleId}</td>
                    <td><StatusBadge status={a.severity} /></td>
                    <td className="mono">{a.entityCode}</td>
                    <td><strong>{a.title}</strong><div className="muted">{a.message}</div></td>
                    <td>{a.assignedTo}</td>
                    <td>
                      <button type="button" className="btn xs success" onClick={() => void resolveSla(a.alertCode)}>Đóng Alert</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {reasonModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setReasonModal(null)}>
          <form className="modal" style={{ width: 'min(460px, 100%)' }} onSubmit={submitReason}>
            <div className="modal-head">
              <h2>
                {reasonModal.kind === 'dealer-override' ? 'Mở khóa Hạn mức (Credit Override)' : 'Nhập Lý do Từ chối'} — {reasonModal.code}
              </h2>
              <button type="button" className="btn xs gray" onClick={() => setReasonModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <label>Lý do / Ghi chú kiểm soát *</label>
              <textarea required rows={3} value={reasonModal.reason} onChange={(e) => setReasonModal({ ...reasonModal, reason: e.target.value })} placeholder="Nhập lý do nghiệp vụ..." />
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setReasonModal(null)}>Hủy</button>
              <button type="submit" className={`btn sm ${reasonModal.kind === 'dealer-override' ? 'warning' : 'danger'}`}>Xác nhận</button>
            </div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
