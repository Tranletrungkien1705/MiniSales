import React, { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  ArrowLeft,
  Building2,
  CheckCircle2,
  KeyRound,
  Layers,
  Plus,
  ShieldCheck,
  Trash2,
  Truck,
} from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';
import { useVinaPageExport } from '../vinacore-ui/index.js';

interface WholesaleLine {
  model: string;
  specCode: string;
  colorCode: string;
  requestedQuantity: number;
  unitPrice: number;
}

type DealerTab = 'info' | 'lines' | 'approval';

const B2B_STEPS = ['Pending', 'Approved1', 'Approved2', 'VinAllocated', 'Dispatched', 'Completed'];

export const DealerOrderDetailPage: React.FC = () => {
  const { orderNo } = useParams<{ orderNo?: string }>();
  const isNew = !orderNo || orderNo === 'new';
  const navigate = useNavigate();
  const { openLogin, showFlash } = useAuth();

  const [tab, setTab] = useState<DealerTab>('info');
  const [loading, setLoading] = useState(!isNew);
  const [saving, setSaving] = useState(false);

  const [detail, setDetail] = useState<any>(null);
  const [dealers, setDealers] = useState<any[]>([]);
  const [models, setModels] = useState<any[]>([]);
  const [availableVins, setAvailableVins] = useState<any[]>([]);

  // Multi-line B2B wholesale builder (/dealer-orders/new)
  const [headerForm, setHeaderForm] = useState({
    dealerCode: 'VN001',
    dealerName: 'Hyundai Đông Đô',
    orderType: 'Plan',
    orderMonth: '2026-05',
    salesPolicyCode: 'CSC',
    remark: '',
  });
  const [lines, setLines] = useState<WholesaleLine[]>([
    { model: 'Santa Fe 2.5 HTRAC', specCode: 'SF25-PRE', colorCode: 'Trắng', requestedQuantity: 3, unitPrice: 1240000000 },
    { model: 'Tucson 2.0 Đặc Biệt', specCode: 'TUC-SPE', colorCode: 'Đen', requestedQuantity: 2, unitPrice: 880000000 },
  ]);

  // Detail workflow state
  const [app1Qtys, setApp1Qtys] = useState<Record<string, number>>({});
  const [vinAllocInput, setVinAllocInput] = useState('');
  const [selectedVins, setSelectedVins] = useState<string[]>([]);
  const [reasonMode, setReasonMode] = useState<'none' | 'reject' | 'override'>('none');
  const [reasonText, setReasonText] = useState('');

  const loadMasters = useCallback(async () => {
    const [dRes, mRes, vRes] = await Promise.all([
      apiFetch<any>('/api/v1/masters/dealers?page=1&pageSize=60', {}, () => openLogin()).catch(() => ({ items: [] })),
      apiFetch<any>('/api/v1/masters/models?page=1&pageSize=60', {}, () => openLogin()).catch(() => ({ items: [] })),
      apiFetch<any>('/api/v1/masters/vins?status=Available&page=1&pageSize=100', {}, () => openLogin()).catch(() => ({ items: [] })),
    ]);
    setDealers(dRes.items || []);
    setModels(mRes.items || []);
    setAvailableVins(vRes.items || []);
  }, [openLogin]);

  const loadDetail = useCallback(async () => {
    if (isNew || !orderNo) return;
    setLoading(true);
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
    } finally {
      setLoading(false);
    }
  }, [isNew, openLogin, orderNo, showFlash]);

  useEffect(() => {
    void loadMasters();
    if (!isNew) void loadDetail();
  }, [isNew, loadDetail, loadMasters]);

  useVinaPageExport(
    {
      title: isNew ? 'Lập Đơn Đặt hàng Đại lý B2B' : `Đơn Đặt hàng Đại lý ${detail?.orderNo || orderNo}`,
      onExportExcel: detail
        ? () =>
            exportCurrentTable(
              'xlsx',
              `Don Dat Hang Dai Ly ${detail.orderNo}`,
              ['Dòng xe', 'Phiên bản', 'Màu', 'SL Đặt', 'SL Duyệt', 'Đơn giá', 'Thành tiền'],
              (detail.items || []).map((it: any) => [
                it.model,
                it.specCode,
                it.colorCode,
                it.requestedQuantity,
                it.approvedQuantity,
                it.unitPrice,
                it.totalAmount,
              ]),
              () => openLogin()
            )
        : undefined,
      onExportPdf: detail
        ? () =>
            exportCurrentTable(
              'pdf',
              `CHI TIẾT ĐƠN ĐẠI LÝ B2B ${detail.orderNo} — ${detail.dealerName}`,
              ['Dòng xe', 'SL Đặt', 'SL Duyệt', 'Đơn giá', 'Thành tiền'],
              (detail.items || []).map((it: any) => [
                `${it.model} (${it.colorCode})`,
                it.requestedQuantity,
                it.approvedQuantity,
                fmtMoney(it.unitPrice),
                fmtMoney(it.totalAmount),
              ]),
              () => openLogin()
            )
        : undefined,
    },
    [detail, isNew, orderNo, openLogin]
  );

  const builderTotalQty = lines.reduce((s, l) => s + Number(l.requestedQuantity || 0), 0);
  const builderTotalAmt = lines.reduce((s, l) => s + Number(l.requestedQuantity || 0) * Number(l.unitPrice || 0), 0);
  const matchedDealer = dealers.find(
    (d) => d.dealerCode === (isNew ? headerForm.dealerCode : detail?.dealerCode)
  );

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const r = await apiFetch<any>(
        '/api/dealer-orders',
        {
          method: 'POST',
          body: JSON.stringify({
            ...headerForm,
            items: lines.map((l) => ({
              model: l.model,
              specCode: l.specCode,
              colorCode: l.colorCode,
              requestedQuantity: Number(l.requestedQuantity),
              unitPrice: Number(l.unitPrice),
            })),
          }),
        },
        () => openLogin()
      );
      showFlash(true, `Đã lập Đơn Đại lý đa dòng ${r.orderNo} (${builderTotalQty} xe)`);
      navigate(`/dealer-orders/${encodeURIComponent(r.orderNo)}`);
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const approve1 = async () => {
    if (!detail) return;
    setSaving(true);
    try {
      const itemQuantities = (detail.items || []).map((it: any) => ({
        model: it.model,
        colorCode: it.colorCode,
        approvedQuantity: Number(app1Qtys[it.id] ?? it.requestedQuantity),
      }));
      await apiFetch(
        `/api/dealer-orders/${encodeURIComponent(detail.orderNo)}/approve1`,
        { method: 'POST', body: JSON.stringify({ itemQuantities, remark: 'Điều phối số lượng cấp 1' }) },
        () => openLogin()
      );
      showFlash(true, `Đã duyệt Cấp 1 & đồng bộ lại tổng tiền ${detail.orderNo}`);
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const approve2 = async () => {
    if (!detail) return;
    setSaving(true);
    try {
      await apiFetch(`/api/dealer-orders/${encodeURIComponent(detail.orderNo)}/approve2`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã chốt duyệt Cấp 2 (${detail.orderNo})`);
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleReasonSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail || reasonMode === 'none') return;
    setSaving(true);
    try {
      const ep =
        reasonMode === 'override'
          ? `/api/v1/dealer-orders/${encodeURIComponent(detail.orderNo)}/credit-override`
          : `/api/dealer-orders/${encodeURIComponent(detail.orderNo)}/reject`;
      await apiFetch(ep, { method: 'POST', body: JSON.stringify({ reason: reasonText }) }, () => openLogin());
      showFlash(true, `${reasonMode === 'override' ? 'Đã mở khóa CreditHold' : 'Đã từ chối đơn'} ${detail.orderNo}`);
      setReasonMode('none');
      setReasonText('');
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const b2bAction = async (subPath: string, body?: any) => {
    if (!detail) return;
    setSaving(true);
    try {
      await apiFetch(
        `/api/v1/dealer-orders/${encodeURIComponent(detail.orderNo)}/${subPath}`,
        { method: 'POST', body: body ? JSON.stringify(body) : undefined },
        () => openLogin()
      );
      showFlash(true, `Đã cập nhật ${detail.orderNo} (${subPath})`);
      setSelectedVins([]);
      setVinAllocInput('');
      await Promise.all([loadDetail(), loadMasters()]);
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  // CREATE MODE (/dealer-orders/new) — Multi-line B2B wholesale builder!
  if (isNew) {
    const creditLimit = Number(matchedDealer?.creditLimit || 0);
    const currentDebt = Number(matchedDealer?.currentReceivable || 0);
    const overCredit = creditLimit > 0 && currentDebt + builderTotalAmt > creditLimit;

    return (
      <div className="card">
        <div className="fp-head">
          <div className="fp-head-left">
            <button type="button" className="btn ghost sm" onClick={() => navigate('/dealer-orders')}>
              <ArrowLeft size={14} /> Quay lại
            </button>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/dealer-orders" style={{ color: 'var(--brand)', textDecoration: 'none' }}>Đơn Đặt hàng Đại lý B2B</Link> / Tạo đơn đa dòng
              </div>
              <h2 className="fp-title">Tạo Đơn Đặt hàng Đại lý B2B Đa dòng (Wholesale Plan / Unplan)</h2>
            </div>
          </div>
        </div>

        <form onSubmit={handleCreate}>
          <div className="fp-box">
            <div className="section-h" style={{ marginTop: 0 }}>1. Thông tin Đại lý &amp; Chính sách B2B</div>
            <div className="form-grid">
              <div>
                <label>Chọn Đại lý từ Danh mục</label>
                <select
                  value={headerForm.dealerCode}
                  onChange={(e) => {
                    const d = dealers.find((x) => x.dealerCode === e.target.value);
                    setHeaderForm((p) => ({
                      ...p,
                      dealerCode: e.target.value,
                      dealerName: d?.dealerName || p.dealerName,
                    }));
                  }}
                >
                  {dealers.length === 0 && <option value="VN001">VN001 — Hyundai Đông Đô</option>}
                  {dealers.length > 0 && headerForm.dealerCode && !dealers.some((d) => d.dealerCode === headerForm.dealerCode) && (
                    <option value={headerForm.dealerCode}>{headerForm.dealerCode} — {headerForm.dealerName || headerForm.dealerCode}</option>
                  )}
                  {dealers.map((d) => (
                    <option key={d.dealerCode} value={d.dealerCode}>
                      {d.dealerCode} — {d.dealerName}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label>Tên Đại lý *</label>
                <input required value={headerForm.dealerName} onChange={(e) => setHeaderForm({ ...headerForm, dealerName: e.target.value })} />
              </div>
              <div>
                <label>Loại đơn hàng</label>
                <select value={headerForm.orderType} onChange={(e) => setHeaderForm({ ...headerForm, orderType: e.target.value })}>
                  <option value="Plan">Plan (Kế hoạch tháng)</option>
                  <option value="Unplan">Unplan (Đặt bổ sung)</option>
                </select>
              </div>
              <div>
                <label>Tháng đặt (yyyy-MM) *</label>
                <input required value={headerForm.orderMonth} onChange={(e) => setHeaderForm({ ...headerForm, orderMonth: e.target.value })} />
              </div>
              <div>
                <label>Chính sách bán buôn</label>
                <select value={headerForm.salesPolicyCode} onChange={(e) => setHeaderForm({ ...headerForm, salesPolicyCode: e.target.value })}>
                  <option value="CSC">CSC (Chiết khấu Đại lý chuẩn)</option>
                  <option value="STANDARD">STANDARD</option>
                  <option value="FLEET">FLEET (Đơn lô dự án)</option>
                </select>
              </div>
              <div>
                <label>Ghi chú đơn B2B</label>
                <input value={headerForm.remark} onChange={(e) => setHeaderForm({ ...headerForm, remark: e.target.value })} placeholder="Yêu cầu thời gian giao, phương thức thanh toán..." />
              </div>
            </div>
          </div>

          <div className="section-h" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <span>2. Danh sách Dòng xe đặt hàng ({lines.length} dòng · {builderTotalQty} xe)</span>
            <button
              type="button"
              className="btn xs ghost"
              onClick={() =>
                setLines([
                  ...lines,
                  { model: 'Accent 1.5 AT Đặc Biệt', specCode: 'ACC-SPE', colorCode: 'Bạc', requestedQuantity: 2, unitPrice: 529000000 },
                ])
              }
            >
              <Plus size={12} /> Thêm dòng xe
            </button>
          </div>

          <div className="table-wrap" style={{ marginBottom: 14 }}>
            <table>
              <thead>
                <tr>
                  <th style={{ minWidth: 210 }}>Dòng xe *</th>
                  <th style={{ minWidth: 110 }}>Mã bản</th>
                  <th style={{ minWidth: 100 }}>Màu sắc</th>
                  <th style={{ width: 90 }}>Số lượng *</th>
                  <th style={{ minWidth: 145 }}>Đơn giá bán buôn (đ) *</th>
                  <th className="right" style={{ minWidth: 145 }}>Thành tiền</th>
                  <th style={{ width: 46 }}></th>
                </tr>
              </thead>
              <tbody>
                {lines.map((ln, idx) => (
                  <tr key={idx}>
                    <td>
                      <select
                        required
                        value={ln.model || ''}
                        onChange={(e) => {
                          const next = [...lines];
                          const found = models.find((m) => m.modelName === e.target.value);
                          next[idx] = {
                            ...next[idx],
                            model: e.target.value,
                            specCode: found?.specCode || next[idx].specCode,
                            unitPrice: found?.baseListPrice ? Math.round(found.baseListPrice * 0.92) : next[idx].unitPrice,
                          };
                          setLines(next);
                        }}
                      >
                        <option value="">-- Chọn dòng xe --</option>
                        {models.map((m) => (
                          <option key={m.id || m.specCode || m.modelName} value={m.modelName}>
                            {m.modelName}{m.specCode ? ` (${m.specCode})` : ''}
                          </option>
                        ))}
                        {ln.model && !models.some((m) => m.modelName === ln.model) && (
                          <option value={ln.model}>{ln.model}</option>
                        )}
                      </select>
                    </td>
                    <td><input value={ln.specCode} onChange={(e) => { const n = [...lines]; n[idx].specCode = e.target.value; setLines(n); }} /></td>
                    <td><input value={ln.colorCode} onChange={(e) => { const n = [...lines]; n[idx].colorCode = e.target.value; setLines(n); }} /></td>
                    <td><input type="number" min={1} required value={ln.requestedQuantity} onChange={(e) => { const n = [...lines]; n[idx].requestedQuantity = Number(e.target.value); setLines(n); }} /></td>
                    <td><input type="number" min={1} required value={ln.unitPrice} onChange={(e) => { const n = [...lines]; n[idx].unitPrice = Number(e.target.value); setLines(n); }} /></td>
                    <td className="right tnum"><strong>{fmtMoney(ln.requestedQuantity * ln.unitPrice)}</strong></td>
                    <td>
                      {lines.length > 1 && (
                        <button type="button" className="btn xs danger" onClick={() => setLines(lines.filter((_, i) => i !== idx))}>
                          <Trash2 size={12} />
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="dl">
            <div className="dl-item"><span className="k">Tổng số lượng đặt</span><span className="v tnum">{builderTotalQty} xe ({lines.length} dòng)</span></div>
            <div className="dl-item"><span className="k">Tổng giá trị đơn B2B</span><span className="v tnum" style={{ color: 'var(--brand)', fontSize: 16 }}>{fmtMoney(builderTotalAmt)}</span></div>
            <div className="dl-item"><span className="k">Hạn mức tín dụng ĐL</span><span className="v tnum">{creditLimit > 0 ? fmtMoney(creditLimit) : 'Chưa cấu hình'}</span></div>
            <div className="dl-item"><span className="k">Công nợ hiện tại</span><span className="v tnum">{fmtMoney(currentDebt)}</span></div>
          </div>

          {overCredit && (
            <div className="flash err">
              <span>Cảnh báo CreditHold: Tổng công nợ sau đơn này ({fmtMoney(currentDebt + builderTotalAmt)}) vượt hạn mức tín dụng ({fmtMoney(creditLimit)}) — đơn sẽ cần CFO mở khóa tín dụng!</span>
            </div>
          )}

          <div className="row" style={{ justifyContent: 'flex-end', marginTop: 10 }}>
            <button type="button" className="btn ghost" onClick={() => navigate('/dealer-orders')}>Hủy</button>
            <button type="submit" className="btn" disabled={saving}>{saving ? 'Đang gửi...' : 'Gửi Đơn Đại lý B2B →'}</button>
          </div>
        </form>
      </div>
    );
  }

  if (loading && !detail) return <div className="card muted">Đang tải Đơn Đại lý {orderNo}...</div>;
  if (!detail) {
    return (
      <div className="card">
        <button type="button" className="btn ghost sm" onClick={() => navigate('/dealer-orders')}>
          <ArrowLeft size={14} /> Quay lại danh sách
        </button>
        <p className="muted" style={{ marginTop: 12 }}>Không tìm thấy Đơn Đại lý {orderNo}.</p>
      </div>
    );
  }

  const currIdx = B2B_STEPS.indexOf(detail.status);
  const creditLimit = Number(matchedDealer?.creditLimit || 0);
  const currentDebt = Number(matchedDealer?.currentReceivable || 0);
  const creditPct = creditLimit > 0 ? Math.min(100, Math.round(((currentDebt + (detail.totalAmount || 0)) / creditLimit) * 100)) : 0;

  const toggleVinPick = (vin: string) => {
    setSelectedVins((prev) => (prev.includes(vin) ? prev.filter((x) => x !== vin) : [...prev, vin]));
  };

  const submitAllocateVins = () => {
    const manual = vinAllocInput
      .split(',')
      .map((s) => s.trim())
      .filter(Boolean);
    const merged = Array.from(new Set([...selectedVins, ...manual]));
    if (merged.length === 0) {
      showFlash(false, 'Vui lòng chọn hoặc nhập ít nhất 1 số khung VIN.');
      return;
    }
    void b2bAction('allocate-vins', { vins: merged });
  };

  return (
    <div>
      <div className="card" style={{ marginBottom: 14 }}>
        <div className="fp-head" style={{ marginBottom: 10 }}>
          <div className="fp-head-left">
            <button type="button" className="btn ghost sm" onClick={() => navigate('/dealer-orders')}>
              <ArrowLeft size={14} /> Quay lại
            </button>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/dealer-orders" style={{ color: 'var(--brand)', textDecoration: 'none' }}>Đơn Đặt hàng Đại lý B2B</Link> / <span className="mono">{detail.orderNo}</span>
              </div>
              <div className="row" style={{ gap: 8 }}>
                <h2 className="fp-title">Đơn Đại lý {detail.orderNo} — {detail.dealerName}</h2>
                <StatusBadge status={detail.status} />
              </div>
            </div>
          </div>
          <div className="row">
            {detail.status === 'Pending' && (
              <button type="button" className="btn sm" disabled={saving} onClick={approve1}>Duyệt Cấp 1 (Lưu SL)</button>
            )}
            {detail.status === 'Approved1' && (
              <button type="button" className="btn sm success" disabled={saving} onClick={approve2}>Chốt Duyệt Cấp 2</button>
            )}
            {(detail.status === 'Approved2' || detail.status === 'VinAllocated') && (
              <button type="button" className="btn sm teal" disabled={saving} onClick={() => void b2bAction('dispatch')}>Xuất kho B2B</button>
            )}
            {(detail.status === 'Dispatched' || detail.status === 'VinAllocated') && (
              <button type="button" className="btn sm success" disabled={saving} onClick={() => void b2bAction('complete')}>Hoàn tất B2B</button>
            )}
          </div>
        </div>

        {!['Rejected', 'Cancelled', 'CreditHold'].includes(detail.status) && (
          <div className="stepper" style={{ marginBottom: 0 }}>
            {B2B_STEPS.map((st, idx) => (
              <div key={st} className={`step-node ${idx < currIdx ? 'done' : idx === currIdx ? 'active' : ''}`}>
                <span className="step-dot">{idx < currIdx ? '✓' : idx + 1}</span>
                <span className="step-label">{st}</span>
                {idx < B2B_STEPS.length - 1 && <span className="step-line" />}
              </div>
            ))}
          </div>
        )}
      </div>

      {/* 4 KPI Cards */}
      <div className="kpi-grid">
        <div className="kpi" onClick={() => setTab('lines')}>
          <div className="kpi-top"><span className="kpi-label">Tổng Số lượng đặt</span><span className="kpi-icon"><Layers size={16} /></span></div>
          <div className="kpi-val">{detail.totalQuantity} xe</div>
          <div className="kpi-sub">{detail.items?.length || 0} dòng xe trong đơn</div>
        </div>
        <div className="kpi" onClick={() => setTab('info')}>
          <div className="kpi-top"><span className="kpi-label">Tổng Giá trị B2B</span><span className="kpi-icon"><Building2 size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(detail.totalAmount)}</div>
          <div className="kpi-sub">Chính sách: {detail.salesPolicyCode || 'STANDARD'}</div>
        </div>
        <div className="kpi" onClick={() => setTab('info')}>
          <div className="kpi-top"><span className="kpi-label">Loại đơn / Kỳ đặt</span><span className="kpi-icon"><Truck size={16} /></span></div>
          <div className="kpi-val" style={{ fontSize: 16 }}>{detail.orderType} · {detail.orderMonth}</div>
          <div className="kpi-sub">Ngày lập: {fmtDT(detail.createdAt)}</div>
        </div>
        <div className="kpi" onClick={() => setTab('approval')}>
          <div className="kpi-top"><span className="kpi-label">Trạng thái phê duyệt</span><span className="kpi-icon"><ShieldCheck size={16} /></span></div>
          <div className="kpi-val" style={{ fontSize: 16 }}>{detail.status}</div>
          <div className="kpi-sub">Đại lý: {detail.dealerCode}</div>
        </div>
      </div>

      {/* 3 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'info'} className={`fp-tab ${tab === 'info' ? 'active' : ''}`} onClick={() => setTab('info')}>
          <Building2 size={14} /> 1. Thông tin B2B &amp; Hạn mức CN
        </button>
        <button type="button" role="tab" aria-selected={tab === 'lines'} className={`fp-tab ${tab === 'lines' ? 'active' : ''}`} onClick={() => setTab('lines')}>
          <Layers size={14} /> 2. Danh sách Dòng xe (Plan/Unplan)
        </button>
        <button type="button" role="tab" aria-selected={tab === 'approval'} className={`fp-tab ${tab === 'approval' ? 'active' : ''}`} onClick={() => setTab('approval')}>
          <KeyRound size={14} /> 3. Duyệt cấp 1/2 &amp; Phân bổ VIN
        </button>
      </div>

      {/* TAB 1: INFO & CREDIT LIMIT */}
      {tab === 'info' && (
        <div className="card">
          <div className="dl">
            <div className="dl-item"><span className="k">Đại lý</span><span className="v">{detail.dealerName} (<span className="mono">{detail.dealerCode}</span>)</span></div>
            <div className="dl-item"><span className="k">Loại đơn / Tháng</span><span className="v">{detail.orderType} · {detail.orderMonth}</span></div>
            <div className="dl-item"><span className="k">Chính sách B2B</span><span className="v">{detail.salesPolicyCode || 'STANDARD'}</span></div>
            <div className="dl-item"><span className="k">Ghi chú</span><span className="v">{detail.remark || '—'}</span></div>
          </div>

          <div className="fp-box">
            <div className="section-h" style={{ marginTop: 0 }}>Kiểm soát Hạn mức Tín dụng Đại lý (Credit Control)</div>
            <div className="dl" style={{ marginBottom: 8 }}>
              <div className="dl-item"><span className="k">Hạn mức tín dụng (Credit Limit)</span><span className="v tnum">{creditLimit > 0 ? fmtMoney(creditLimit) : 'Không giới hạn'}</span></div>
              <div className="dl-item"><span className="k">Dư nợ hiện hành</span><span className="v tnum">{fmtMoney(currentDebt)}</span></div>
              <div className="dl-item"><span className="k">Giá trị đơn này</span><span className="v tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(detail.totalAmount)}</span></div>
              <div className="dl-item"><span className="k">Mức sử dụng hạn mức</span><span className="v tnum">{creditLimit > 0 ? `${creditPct}%` : '—'}</span></div>
            </div>
            {creditLimit > 0 && (
              <div className="fp-progress">
                <div className="fp-progress-bar" style={{ width: `${creditPct}%`, background: creditPct >= 95 ? 'var(--err)' : creditPct >= 80 ? 'var(--warn)' : 'var(--brand)' }} />
              </div>
            )}
          </div>

          {detail.rejectReason && (
            <div className="flash err">Lý do từ chối / Ghi chú tín dụng: {detail.rejectReason}</div>
          )}
        </div>
      )}

      {/* TAB 2: VEHICLE LINES */}
      {tab === 'lines' && (
        <div className="card">
          <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
            <div className="section-h" style={{ margin: 0, borderBottom: 0 }}>
              Danh sách Dòng xe đặt hàng ({detail.items?.length || 0} dòng)
            </div>
            {detail.status === 'Pending' && (
              <button type="button" className="btn sm" disabled={saving} onClick={approve1}>
                <CheckCircle2 size={14} /> Lưu SL duyệt &amp; Duyệt Cấp 1
              </button>
            )}
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Dòng xe / Phiên bản / Màu</th>
                  <th className="right">SL Đặt</th>
                  <th className="right">SL Duyệt</th>
                  <th className="right">Đơn giá</th>
                  <th className="right">Thành tiền</th>
                </tr>
              </thead>
              <tbody>
                {(detail.items || []).map((it: any) => {
                  const qtyVal = detail.status === 'Pending' ? Number(app1Qtys[it.id] ?? it.requestedQuantity) : it.approvedQuantity;
                  return (
                    <tr key={it.id}>
                      <td><strong>{it.model}</strong><div className="muted">{it.specCode} · {it.colorCode}</div></td>
                      <td className="right tnum">{it.requestedQuantity}</td>
                      <td className="right tnum">
                        {detail.status === 'Pending' ? (
                          <input
                            type="number"
                            min={0}
                            max={it.requestedQuantity}
                            style={{ width: 72, textAlign: 'right' }}
                            value={app1Qtys[it.id] ?? it.requestedQuantity}
                            onChange={(e) => setApp1Qtys({ ...app1Qtys, [it.id]: Number(e.target.value) })}
                          />
                        ) : (
                          it.approvedQuantity
                        )}
                      </td>
                      <td className="right tnum">{fmtMoney(it.unitPrice)}</td>
                      <td className="right tnum"><strong>{fmtMoney(detail.status === 'Pending' ? qtyVal * it.unitPrice : it.totalAmount)}</strong></td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* TAB 3: APPROVAL TIER 1/2 & VIN ALLOCATION */}
      {tab === 'approval' && (
        <div className="card">
          <div className="section-h" style={{ marginTop: 0 }}>Quy trình Phê duyệt B2B &amp; Xuất kho</div>
          <div className="row" style={{ marginBottom: 14 }}>
            {detail.status === 'Pending' && (
              <button type="button" className="btn sm" disabled={saving} onClick={approve1}>Duyệt Cấp 1 (Lưu SL duyệt)</button>
            )}
            {detail.status === 'CreditHold' && (
              <button type="button" className="btn sm warning" onClick={() => { setReasonMode('override'); setReasonText(''); }}>
                Mở khóa Tín dụng (CFO Override)
              </button>
            )}
            {detail.status === 'Approved1' && (
              <button type="button" className="btn sm success" disabled={saving} onClick={approve2}>Chốt Duyệt Cấp 2</button>
            )}
            {(detail.status === 'Approved2' || detail.status === 'VinAllocated') && (
              <button type="button" className="btn sm teal" disabled={saving} onClick={() => void b2bAction('dispatch')}>Xuất kho B2B (Dispatch)</button>
            )}
            {(detail.status === 'Dispatched' || detail.status === 'VinAllocated') && (
              <button type="button" className="btn sm success" disabled={saving} onClick={() => void b2bAction('complete')}>Hoàn tất B2B (Complete)</button>
            )}
            {['Pending', 'Approved1', 'CreditHold'].includes(detail.status) && (
              <button type="button" className="btn sm danger" onClick={() => { setReasonMode('reject'); setReasonText(''); }}>
                Từ chối Đơn
              </button>
            )}
          </div>

          {reasonMode !== 'none' && (
            <form className={reasonMode === 'override' ? 'fp-box' : 'fp-danger-box'} onSubmit={handleReasonSubmit} style={{ marginBottom: 14 }}>
              <label>{reasonMode === 'override' ? 'Lý do CFO phê duyệt mở khóa vượt hạn mức tín dụng *' : 'Lý do từ chối Đơn Đại lý *'}</label>
              <textarea required rows={3} value={reasonText} onChange={(e) => setReasonText(e.target.value)} placeholder="Nhập nội dung thực tế..." />
              <div className="row" style={{ justifyContent: 'flex-end', marginTop: 10 }}>
                <button type="button" className="btn xs ghost" onClick={() => setReasonMode('none')}>Hủy</button>
                <button type="submit" className={`btn xs ${reasonMode === 'override' ? 'warning' : 'danger'}`} disabled={saving}>
                  {reasonMode === 'override' ? 'Xác nhận Mở khóa' : 'Xác nhận Từ chối'}
                </button>
              </div>
            </form>
          )}

          {detail.status === 'Approved2' && (
            <div className="fp-box">
              <div className="section-h" style={{ marginTop: 0 }}>Phân bổ Số khung VIN xuất kho B2B</div>
              <div style={{ marginBottom: 10 }}>
                <label>Chọn nhanh từ kho VIN sẵn sàng ({availableVins.length} xe khả dụng — đã chọn {selectedVins.length})</label>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, maxHeight: 160, overflowY: 'auto', padding: 8, background: '#fff', border: '1px solid var(--border)', borderRadius: 8 }}>
                  {availableVins.length === 0 ? (
                    <span className="muted">Không có VIN sẵn kho, vui lòng nhập thủ công bên dưới.</span>
                  ) : (
                    availableVins.map((v) => {
                      const picked = selectedVins.includes(v.vin);
                      return (
                        <button
                          key={v.vin}
                          type="button"
                          className={`btn xs ${picked ? '' : 'ghost'}`}
                          onClick={() => toggleVinPick(v.vin)}
                        >
                          <span className="mono">{v.vin}</span> ({v.modelName})
                        </button>
                      );
                    })
                  )}
                </div>
              </div>
              <div style={{ marginBottom: 10 }}>
                <label>Hoặc nhập danh sách Số khung VIN (cách nhau dấu phẩy)</label>
                <input value={vinAllocInput} onChange={(e) => setVinAllocInput(e.target.value)} placeholder="KMHS26VIN00000101, KMHT26VIN00000201" />
              </div>
              <button type="button" className="btn sm" disabled={saving} onClick={submitAllocateVins}>
                Xác nhận Phân bổ VIN ({selectedVins.length + vinAllocInput.split(',').filter((s) => s.trim()).length} xe)
              </button>
            </div>
          )}
        </div>
      )}
    </div>
  );
};
