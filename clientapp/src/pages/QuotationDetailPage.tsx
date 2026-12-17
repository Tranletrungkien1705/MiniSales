import React, { useCallback, useEffect, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import {
  AlertTriangle,
  ArrowLeft,
  Calculator,
  CheckCircle2,
  ClipboardCheck,
  FileText,
  Layers,
  Plus,
  ShieldAlert,
  Trash2,
} from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDate, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';
import { useVinaPageExport } from '../vinacore-ui/index.js';

interface QuoteLine {
  model: string;
  specCode: string;
  colorCode: string;
  quantity: number;
  unitPrice: number;
  discountAmount: number;
  promoAmount: number;
}

type QuoteTab = 'lines' | 'rolling' | 'approval' | 'convert';

export const QuotationDetailPage: React.FC = () => {
  const { quoteNo } = useParams<{ quoteNo?: string }>();
  const isNew = !quoteNo || quoteNo === 'new';
  const navigate = useNavigate();
  const location = useLocation();
  const { openLogin, showFlash } = useAuth();

  const [tab, setTab] = useState<QuoteTab>('lines');
  const [loading, setLoading] = useState(!isNew);
  const [saving, setSaving] = useState(false);

  const [detail, setDetail] = useState<any>(null);
  const [models, setModels] = useState<any[]>([]);
  const [banks, setBanks] = useState<any[]>([]);
  const [availableVins, setAvailableVins] = useState<any[]>([]);

  // Builder state (/quotations/new)
  const navState = (location.state as any) || {};
  const [custName, setCustName] = useState('');
  const [phone, setPhone] = useState('');
  const [dealerCode, setDealerCode] = useState('VN001');
  const [consultant, setConsultant] = useState('Phạm Văn Hải');
  const [note, setNote] = useState<string>(navState.note || '');
  const [lines, setLines] = useState<QuoteLine[]>(
    Array.isArray(navState.lines) && navState.lines.length > 0
      ? navState.lines
      : [{ model: 'Tucson 2.0 Đặc Biệt', specCode: 'TUC-SPE', colorCode: 'Trắng', quantity: 1, unitPrice: 939000000, discountAmount: 20000000, promoAmount: 5000000 }]
  );

  // Tab 2: Rolling-price & installment calculator state
  const [est, setEst] = useState({
    province: 'HN',
    fuelType: 'Gasoline',
    accessories: 10000000,
    downPct: 20,
    ratePct: 7.9,
    termMonths: 60,
  });

  // Tab 3: Reject inline state
  const [rejectReason, setRejectReason] = useState('');
  const [showRejectBox, setShowRejectBox] = useState(false);

  // Tab 4: Convert inline state
  const [convertForm, setConvertForm] = useState({ vin: '', channel: 'Showroom' });
  const [convertedResult, setConvertedResult] = useState<{ contractNo: string; orderCode: string } | null>(null);

  const loadMasters = useCallback(async () => {
    const [mRes, bRes, vRes] = await Promise.all([
      apiFetch<any>('/api/v1/masters/models?page=1&pageSize=60', {}, () => openLogin()).catch(() => ({ items: [] })),
      apiFetch<any>('/api/v1/masters/banks?page=1&pageSize=30', {}, () => openLogin()).catch(() => ({ items: [] })),
      apiFetch<any>('/api/v1/masters/vins?status=Available&page=1&pageSize=50', {}, () => openLogin()).catch(() => ({ items: [] })),
    ]);
    setModels(mRes.items || []);
    setBanks(bRes.items || []);
    setAvailableVins(vRes.items || []);
  }, [openLogin]);

  const loadDetail = useCallback(async () => {
    if (isNew || !quoteNo) return;
    setLoading(true);
    try {
      const d = await apiFetch<any>(`/api/quotations/${encodeURIComponent(quoteNo)}`, {}, () => openLogin());
      setDetail(d);
    } catch (e: any) {
      showFlash(false, e.message);
    } finally {
      setLoading(false);
    }
  }, [isNew, openLogin, quoteNo, showFlash]);

  useEffect(() => {
    void loadMasters();
    if (!isNew) void loadDetail();
  }, [isNew, loadDetail, loadMasters]);

  useVinaPageExport(
    {
      title: isNew ? 'Lập Báo giá Đa dòng mới' : `Chi tiết Báo giá ${detail?.quoteNo || quoteNo}`,
      onExportExcel: detail
        ? () =>
            exportCurrentTable(
              'xlsx',
              `Chi tiet Bao gia ${detail.quoteNo}`,
              ['Dòng xe', 'Phiên bản / Màu', 'SL', 'Đơn giá', 'Giảm giá + KM', 'Thành tiền'],
              (detail.items || []).map((it: any) => [
                it.model,
                `${it.specCode || ''} ${it.colorCode || ''}`.trim(),
                it.quantity,
                it.unitPrice,
                (it.discountAmount || 0) + (it.promoAmount || 0),
                it.lineTotal,
              ]),
              () => openLogin()
            )
        : undefined,
      onExportPdf: detail
        ? () =>
            exportCurrentTable(
              'pdf',
              `CHI TIẾT BÁO GIÁ ${detail.quoteNo} — ${detail.customerName}`,
              ['Dòng xe', 'SL', 'Đơn giá', 'Giảm + KM', 'Thành tiền'],
              (detail.items || []).map((it: any) => [
                it.model,
                it.quantity,
                fmtMoney(it.unitPrice),
                fmtMoney((it.discountAmount || 0) + (it.promoAmount || 0)),
                fmtMoney(it.lineTotal),
              ]),
              () => openLogin()
            )
        : undefined,
    },
    [detail, isNew, quoteNo, openLogin]
  );

  const totalGross = lines.reduce((s, l) => s + l.unitPrice * l.quantity, 0);
  const totalDisc = lines.reduce((s, l) => s + l.discountAmount + l.promoAmount, 0);
  const totalNet = Math.max(0, totalGross - totalDisc);
  const discPct = totalGross > 0 ? (totalDisc / totalGross) * 100 : 0;

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload = {
        customerName: custName,
        phone,
        model: lines[0].model,
        dealerCode,
        salesConsultant: consultant,
        listPrice: totalGross,
        discount: lines.reduce((s, l) => s + l.discountAmount, 0),
        promoAmount: lines.reduce((s, l) => s + l.promoAmount, 0),
        note,
        items: lines,
      };
      const r = await apiFetch<any>('/api/quotations', { method: 'POST', body: JSON.stringify(payload) }, () => openLogin());
      showFlash(true, `Đã lập Báo giá đa dòng ${r.quoteNo} (${r.itemCount} dòng · CK ${r.discountPercent}%)`);
      navigate(`/quotations/${encodeURIComponent(r.quoteNo)}`);
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const act = async (endpoint: string, label: string) => {
    if (!detail) return;
    setSaving(true);
    try {
      await apiFetch(`/api/${endpoint}`, { method: 'POST' }, () => openLogin());
      showFlash(true, `${label} (${detail.quoteNo}) thành công`);
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleReject = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    setSaving(true);
    try {
      await apiFetch(
        `/api/v1/quotations/${encodeURIComponent(detail.quoteNo)}/reject`,
        { method: 'POST', body: JSON.stringify({ reason: rejectReason }) },
        () => openLogin()
      );
      showFlash(true, `Đã từ chối báo giá ${detail.quoteNo}`);
      setShowRejectBox(false);
      setRejectReason('');
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleConvert = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    setSaving(true);
    try {
      const r = await apiFetch<any>(
        `/api/quotations/${encodeURIComponent(detail.quoteNo)}/convert-order`,
        { method: 'POST', body: JSON.stringify({ vin: convertForm.vin || null, channel: convertForm.channel }) },
        () => openLogin()
      );
      showFlash(true, `Đã sinh HĐMB ${r.contractNo} & Đơn bán ${r.orderCode}`);
      setConvertedResult({ contractNo: r.contractNo, orderCode: r.orderCode });
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  // CREATE MODE (/quotations/new)
  if (isNew) {
    return (
      <div className="card">
        <div className="fp-head">
          <div className="fp-head-left">
            <button type="button" className="btn ghost sm" onClick={() => navigate('/quotations')}>
              <ArrowLeft size={14} /> Quay lại
            </button>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/quotations" style={{ color: 'var(--brand)', textDecoration: 'none' }}>Báo giá Bán xe</Link> / Lập báo giá đa dòng mới
              </div>
              <h2 className="fp-title">Lập Báo giá Đa dòng &amp; Kiểm soát Chiết khấu (&gt;10% Guard)</h2>
            </div>
          </div>
        </div>

        <form onSubmit={handleCreate}>
          <div className="fp-box">
            <div className="section-h" style={{ marginTop: 0 }}>1. Thông tin Khách hàng &amp; TVBH</div>
            <div className="form-grid">
              <div><label>Khách hàng *</label><input required value={custName} onChange={(e) => setCustName(e.target.value)} placeholder="Họ tên / Công ty..." /></div>
              <div><label>Số điện thoại</label><input value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="090..." /></div>
              <div><label>Mã Đại lý</label><input value={dealerCode} onChange={(e) => setDealerCode(e.target.value)} /></div>
              <div><label>Tư vấn bán hàng (TVBH)</label><input value={consultant} onChange={(e) => setConsultant(e.target.value)} /></div>
            </div>
          </div>

          <div className="section-h" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <span>2. Danh sách Dòng xe &amp; Gói trang bị ({lines.length} dòng)</span>
            <button
              type="button"
              className="btn xs ghost"
              onClick={() =>
                setLines([
                  ...lines,
                  { model: 'Creta 1.5 Cao Cấp', specCode: 'CRE-PRE', colorCode: 'Đen', quantity: 1, unitPrice: 740000000, discountAmount: 15000000, promoAmount: 0 },
                ])
              }
            >
              <Plus size={12} /> Thêm dòng xe / phụ kiện
            </button>
          </div>

          <div className="table-wrap" style={{ marginBottom: 14 }}>
            <table>
              <thead>
                <tr>
                  <th style={{ minWidth: 210 }}>Dòng xe *</th>
                  <th style={{ minWidth: 110 }}>Mã bản</th>
                  <th style={{ minWidth: 95 }}>Màu sắc</th>
                  <th style={{ width: 72 }}>SL</th>
                  <th style={{ minWidth: 130 }}>Đơn giá (đ)</th>
                  <th style={{ minWidth: 120 }}>Giảm giá (đ)</th>
                  <th style={{ minWidth: 110 }}>KM (đ)</th>
                  <th className="right" style={{ minWidth: 130 }}>Thành tiền</th>
                  <th style={{ width: 46 }}></th>
                </tr>
              </thead>
              <tbody>
                {lines.map((ln, idx) => {
                  const lineTotal = Math.max(0, ln.unitPrice * ln.quantity - ln.discountAmount - ln.promoAmount);
                  return (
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
                              unitPrice: found?.baseListPrice || next[idx].unitPrice,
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
                      <td>
                        <input value={ln.specCode} onChange={(e) => { const next = [...lines]; next[idx].specCode = e.target.value; setLines(next); }} />
                      </td>
                      <td>
                        <input value={ln.colorCode} onChange={(e) => { const next = [...lines]; next[idx].colorCode = e.target.value; setLines(next); }} />
                      </td>
                      <td>
                        <input type="number" min={1} value={ln.quantity} onChange={(e) => { const next = [...lines]; next[idx].quantity = Number(e.target.value); setLines(next); }} />
                      </td>
                      <td>
                        <input type="number" min={1000000} value={ln.unitPrice} onChange={(e) => { const next = [...lines]; next[idx].unitPrice = Number(e.target.value); setLines(next); }} />
                      </td>
                      <td>
                        <input type="number" min={0} value={ln.discountAmount} onChange={(e) => { const next = [...lines]; next[idx].discountAmount = Number(e.target.value); setLines(next); }} />
                      </td>
                      <td>
                        <input type="number" min={0} value={ln.promoAmount} onChange={(e) => { const next = [...lines]; next[idx].promoAmount = Number(e.target.value); setLines(next); }} />
                      </td>
                      <td className="right tnum"><strong>{fmtMoney(lineTotal)}</strong></td>
                      <td>
                        {lines.length > 1 && (
                          <button type="button" className="btn xs danger" onClick={() => setLines(lines.filter((_, i) => i !== idx))}>
                            <Trash2 size={12} />
                          </button>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          <div className="dl">
            <div className="dl-item"><span className="k">Tổng niêm yết</span><span className="v tnum">{fmtMoney(totalGross)}</span></div>
            <div className="dl-item"><span className="k">Tổng Giảm giá + KM</span><span className="v tnum">{fmtMoney(totalDisc)} ({discPct.toFixed(2)}%)</span></div>
            <div className="dl-item"><span className="k">Giá trị chào bán sau giảm</span><span className="v tnum" style={{ color: 'var(--brand)', fontSize: 16 }}>{fmtMoney(totalNet)}</span></div>
          </div>

          {discPct > 10 && (
            <div className="flash err">
              <span><AlertTriangle size={14} style={{ verticalAlign: 'text-bottom' }} /> Cảnh báo Guard &gt;10%: Mức chiết khấu <strong>{discPct.toFixed(2)}%</strong> vượt hạn mức TVBH — bắt buộc Trình duyệt &amp; Phê duyệt trước khi gửi KH!</span>
            </div>
          )}

          <div style={{ marginBottom: 14 }}>
            <label>Ghi chú báo giá</label>
            <input value={note} onChange={(e) => setNote(e.target.value)} placeholder="Điều kiện ưu đãi, thời hạn hiệu lực, phương án tài chính..." />
          </div>

          <div className="row" style={{ justifyContent: 'flex-end' }}>
            <button type="button" className="btn ghost" onClick={() => navigate('/quotations')}>Hủy</button>
            <button type="submit" className="btn" disabled={saving}>{saving ? 'Đang lưu...' : 'Lưu Báo giá Đa dòng →'}</button>
          </div>
        </form>
      </div>
    );
  }

  if (loading && !detail) return <div className="card muted">Đang tải chi tiết Báo giá {quoteNo}...</div>;
  if (!detail) {
    return (
      <div className="card">
        <button type="button" className="btn ghost sm" onClick={() => navigate('/quotations')}>
          <ArrowLeft size={14} /> Quay lại danh sách
        </button>
        <p className="muted" style={{ marginTop: 12 }}>Không tìm thấy Báo giá {quoteNo}.</p>
      </div>
    );
  }

  // Rolling price calculator seeded from quotation
  const baseListPrice = Number(detail.listPrice || detail.totalPrice || 0);
  const finalPrice = Number(detail.totalPrice || 0);
  const lptbRate = est.fuelType === 'EV' ? 0 : est.province === 'HN' || est.province === 'HP' || est.province === 'QN' ? 0.12 : 0.10;
  const lptb = Math.round(baseListPrice * lptbRate);
  const plateFee = est.province === 'HN' || est.province === 'HCM' ? 20000000 : 1000000;
  const fixedFees = 1560000 + 340000 + 480700 + Math.round(finalPrice * 0.015);
  const totalRolling = finalPrice + lptb + plateFee + fixedFees + est.accessories;
  const downPay = Math.round(totalRolling * (est.downPct / 100));
  const loanAmt = Math.max(0, totalRolling - downPay);
  const mRate = est.ratePct / 100 / 12;
  const monthlyPay =
    est.termMonths > 0 && mRate > 0
      ? Math.round((loanAmt * mRate * Math.pow(1 + mRate, est.termMonths)) / (Math.pow(1 + mRate, est.termMonths) - 1))
      : Math.round(loanAmt / Math.max(1, est.termMonths));

  return (
    <div>
      <div className="card" style={{ marginBottom: 14 }}>
        <div className="fp-head" style={{ marginBottom: 0 }}>
          <div className="fp-head-left">
            <button type="button" className="btn ghost sm" onClick={() => navigate('/quotations')}>
              <ArrowLeft size={14} /> Quay lại
            </button>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/quotations" style={{ color: 'var(--brand)', textDecoration: 'none' }}>Báo giá Bán xe</Link> / <span className="mono">{detail.quoteNo}</span>
              </div>
              <div className="row" style={{ gap: 8 }}>
                <h2 className="fp-title">Báo giá {detail.quoteNo} — {detail.customerName}</h2>
                <StatusBadge status={detail.status} />
                {detail.discountPercent > 10 && (
                  <span className="badge danger"><AlertTriangle size={11} /> CK {detail.discountPercent}% (&gt;10% Guard)</span>
                )}
              </div>
            </div>
          </div>
          <div className="row">
            {detail.status === 'Draft' && detail.requiresApproval && (
              <button type="button" className="btn sm warning" disabled={saving} onClick={() => void act(`v1/quotations/${encodeURIComponent(detail.quoteNo)}/submit-approval`, 'Trình duyệt CK')}>
                Trình duyệt CK
              </button>
            )}
            {((detail.status === 'Draft' && !detail.requiresApproval) || detail.status === 'Approved') && (
              <button type="button" className="btn sm" disabled={saving} onClick={() => void act(`quotations/${encodeURIComponent(detail.quoteNo)}/send`, 'Gửi khách hàng')}>
                Gửi Khách hàng
              </button>
            )}
            {detail.status === 'Sent' && (
              <button type="button" className="btn sm success" disabled={saving} onClick={() => void act(`v1/quotations/${encodeURIComponent(detail.quoteNo)}/accept`, 'KH đồng ý')}>
                KH Đồng ý
              </button>
            )}
          </div>
        </div>
      </div>

      {/* 4 KPI Cards */}
      <div className="kpi-grid">
        <div className="kpi" onClick={() => setTab('lines')}>
          <div className="kpi-top"><span className="kpi-label">Giá niêm yết</span><span className="kpi-icon"><FileText size={16} /></span></div>
          <div className="kpi-val">{fmtMoney(detail.listPrice)}</div>
          <div className="kpi-sub">{detail.items?.length || 1} dòng xe · {detail.dealerCode}</div>
        </div>
        <div className="kpi" onClick={() => setTab('approval')}>
          <div className="kpi-top"><span className="kpi-label">Chiết khấu &amp; Guard</span><span className="kpi-icon"><ShieldAlert size={16} /></span></div>
          <div className="kpi-val" style={{ color: detail.discountPercent > 10 ? 'var(--err)' : 'var(--brand)' }}>{detail.discountPercent}%</div>
          <div className="kpi-sub">{detail.requiresApproval ? 'Bắt buộc phê duyệt >10%' : 'Trong hạn mức tự duyệt'}</div>
        </div>
        <div className="kpi" onClick={() => setTab('rolling')}>
          <div className="kpi-top"><span className="kpi-label">Giá chào bán</span><span className="kpi-icon"><Calculator size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(detail.totalPrice)}</div>
          <div className="kpi-sub">Dự toán lăn bánh ({est.province}): {fmtMoney(totalRolling)}</div>
        </div>
        <div className="kpi" onClick={() => setTab('convert')}>
          <div className="kpi-top"><span className="kpi-label">Hiệu lực &amp; Trạng thái</span><span className="kpi-icon"><ClipboardCheck size={16} /></span></div>
          <div className="kpi-val" style={{ fontSize: 16 }}>{fmtDate(detail.validUntil)}</div>
          <div className="kpi-sub">TVBH: {detail.salesConsultant || '—'}</div>
        </div>
      </div>

      {/* 4 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'lines'} className={`fp-tab ${tab === 'lines' ? 'active' : ''}`} onClick={() => setTab('lines')}>
          <Layers size={14} /> 1. Dòng xe &amp; Trang bị
        </button>
        <button type="button" role="tab" aria-selected={tab === 'rolling'} className={`fp-tab ${tab === 'rolling' ? 'active' : ''}`} onClick={() => setTab('rolling')}>
          <Calculator size={14} /> 2. Chi phí Lăn bánh &amp; Trả góp
        </button>
        <button type="button" role="tab" aria-selected={tab === 'approval'} className={`fp-tab ${tab === 'approval' ? 'active' : ''}`} onClick={() => setTab('approval')}>
          <ShieldAlert size={14} /> 3. Phê duyệt Chiết khấu (&gt;10%)
        </button>
        <button type="button" role="tab" aria-selected={tab === 'convert'} className={`fp-tab ${tab === 'convert' ? 'active' : ''}`} onClick={() => setTab('convert')}>
          <ClipboardCheck size={14} /> 4. Chuyển đổi HĐMB
        </button>
      </div>

      {/* TAB 1 */}
      {tab === 'lines' && (
        <div className="card">
          <div className="dl">
            <div className="dl-item"><span className="k">Khách hàng</span><span className="v">{detail.customerName} ({detail.phone || '—'})</span></div>
            <div className="dl-item"><span className="k">Đại lý / TVBH</span><span className="v">{detail.dealerCode} · {detail.salesConsultant || '—'}</span></div>
            <div className="dl-item"><span className="k">Hiệu lực đến</span><span className="v">{fmtDate(detail.validUntil)}</span></div>
            <div className="dl-item"><span className="k">Ghi chú</span><span className="v">{detail.note || '—'}</span></div>
          </div>

          <div className="section-h">Chi tiết các dòng báo giá ({detail.items?.length || 0})</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Dòng xe / Phiên bản</th>
                  <th>Màu sắc</th>
                  <th className="right">SL</th>
                  <th className="right">Đơn giá</th>
                  <th className="right">Giảm giá + KM</th>
                  <th className="right">Thành tiền</th>
                </tr>
              </thead>
              <tbody>
                {(detail.items || []).length === 0 ? (
                  <tr>
                    <td><strong>{detail.model}</strong></td>
                    <td>—</td>
                    <td className="right tnum">1</td>
                    <td className="right tnum">{fmtMoney(detail.listPrice)}</td>
                    <td className="right tnum">{fmtMoney(Math.max(0, (detail.listPrice || 0) - (detail.totalPrice || 0)))}</td>
                    <td className="right tnum"><strong>{fmtMoney(detail.totalPrice)}</strong></td>
                  </tr>
                ) : (
                  detail.items.map((it: any) => (
                    <tr key={it.id}>
                      <td><strong>{it.model}</strong><div className="muted">{it.specCode || 'STD'}</div></td>
                      <td>{it.colorCode || '—'}</td>
                      <td className="right tnum">{it.quantity}</td>
                      <td className="right tnum">{fmtMoney(it.unitPrice)}</td>
                      <td className="right tnum">{fmtMoney((it.discountAmount || 0) + (it.promoAmount || 0))}</td>
                      <td className="right tnum"><strong>{fmtMoney(it.lineTotal)}</strong></td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* TAB 2 */}
      {tab === 'rolling' && (
        <div className="card">
          <div className="grid-2">
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="section-h" style={{ marginTop: 0 }}>Cấu hình Khu vực &amp; Phương án Vay NH</div>
              <div className="form-grid">
                <div>
                  <label>Khu vực đăng ký biển số</label>
                  <select value={est.province} onChange={(e) => setEst({ ...est, province: e.target.value })}>
                    <option value="HN">Hà Nội (LPTB 12% · Biển 20tr)</option>
                    <option value="HCM">TP.HCM (LPTB 10% · Biển 20tr)</option>
                    <option value="HP">Hải Phòng / QN (LPTB 12% · Biển 1tr)</option>
                    <option value="TINH">Tỉnh/Thành khác (LPTB 10% · Biển 1tr)</option>
                  </select>
                </div>
                <div>
                  <label>Loại nhiên liệu</label>
                  <select value={est.fuelType} onChange={(e) => setEst({ ...est, fuelType: e.target.value })}>
                    <option value="Gasoline">Xăng / Dầu / Hybrid</option>
                    <option value="EV">Xe thuần điện BEV (0% LPTB)</option>
                  </select>
                </div>
                <div>
                  <label>Phụ kiện 3S dự kiến (đ)</label>
                  <input type="number" min={0} value={est.accessories} onChange={(e) => setEst({ ...est, accessories: Number(e.target.value) })} />
                </div>
                <div>
                  <label>Ngân hàng tài trợ</label>
                  <select
                    onChange={(e) => {
                      const b = banks.find((x) => x.bankCode === e.target.value);
                      if (b) setEst((p) => ({ ...p, ratePct: b.preferentialRate || 7.9 }));
                    }}
                  >
                    <option value="">Lãi suất ưu đãi ({est.ratePct}%/năm)</option>
                    {banks.map((b) => (
                      <option key={b.bankCode} value={b.bankCode}>{b.bankName} ({b.preferentialRate}% · max LTV {b.maxLtvPercent}%)</option>
                    ))}
                  </select>
                </div>
                <div><label>Trả trước (%)</label><input type="number" min={10} max={90} value={est.downPct} onChange={(e) => setEst({ ...est, downPct: Number(e.target.value) })} /></div>
                <div><label>Kỳ hạn vay (tháng)</label><input type="number" min={12} max={96} step={12} value={est.termMonths} onChange={(e) => setEst({ ...est, termMonths: Number(e.target.value) })} /></div>
                <div><label>Lãi suất (%/năm)</label><input type="number" step={0.1} value={est.ratePct} onChange={(e) => setEst({ ...est, ratePct: Number(e.target.value) })} /></div>
              </div>
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="section-h" style={{ marginTop: 0 }}>Dự toán Chi phí Lăn bánh &amp; Trả góp ({detail.quoteNo})</div>
              <div className="dl">
                <div className="dl-item"><span className="k">Giá xe chào bán</span><span className="v tnum">{fmtMoney(finalPrice)}</span></div>
                <div className="dl-item"><span className="k">LPTB ({Math.round(lptbRate * 100)}%)</span><span className="v tnum">{fmtMoney(lptb)}</span></div>
                <div className="dl-item"><span className="k">Phí biển số ({est.province})</span><span className="v tnum">{fmtMoney(plateFee)}</span></div>
                <div className="dl-item"><span className="k">BH vật chất, TNDS, ĐK &amp; ĐB</span><span className="v tnum">{fmtMoney(fixedFees)}</span></div>
                <div className="dl-item"><span className="k">Phụ kiện 3S</span><span className="v tnum">{fmtMoney(est.accessories)}</span></div>
                <div className="dl-item"><span className="k">Tổng lăn bánh dự kiến</span><span className="v tnum" style={{ color: 'var(--brand)', fontSize: 16 }}>{fmtMoney(totalRolling)}</span></div>
              </div>
              <div className="dl" style={{ marginBottom: 0 }}>
                <div className="dl-item"><span className="k">Trả trước ({est.downPct}%)</span><span className="v tnum">{fmtMoney(downPay)}</span></div>
                <div className="dl-item"><span className="k">Dư nợ vay NH ({100 - est.downPct}%)</span><span className="v tnum">{fmtMoney(loanAmt)}</span></div>
                <div className="dl-item"><span className="k">Trả góp bình quân / tháng</span><span className="v tnum" style={{ color: 'var(--teal)' }}>{fmtMoney(monthlyPay)} / tháng</span></div>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* TAB 3 */}
      {tab === 'approval' && (
        <div className="card">
          <div className={`flash ${detail.requiresApproval && detail.status !== 'Approved' && detail.status !== 'Converted' ? 'err' : 'ok'}`}>
            <span>
              Mức chiết khấu hiện tại: <strong>{detail.discountPercent}%</strong> —{' '}
              {detail.requiresApproval
                ? 'Vượt ngưỡng 10% (yêu cầu phê duyệt của Trưởng phòng KD / Ban Giám đốc trước khi gửi khách & chốt HĐ).'
                : 'Trong hạn mức tự duyệt (≤10%) — có thể gửi khách hàng và chốt hợp đồng ngay.'}
            </span>
          </div>

          <div className="dl">
            <div className="dl-item"><span className="k">Trạng thái hiện tại</span><span className="v"><StatusBadge status={detail.status} /></span></div>
            <div className="dl-item"><span className="k">Cần duyệt &gt;10%</span><span className="v">{detail.requiresApproval ? 'Bắt buộc' : 'Không cần'}</span></div>
            <div className="dl-item"><span className="k">Người phê duyệt</span><span className="v">{detail.approvedBy || '—'}</span></div>
            <div className="dl-item"><span className="k">Lý do từ chối</span><span className="v">{detail.rejectReason || '—'}</span></div>
          </div>

          <div className="row" style={{ marginTop: 10 }}>
            {detail.status === 'Draft' && detail.requiresApproval && (
              <button type="button" className="btn sm warning" disabled={saving} onClick={() => void act(`v1/quotations/${encodeURIComponent(detail.quoteNo)}/submit-approval`, 'Trình duyệt CK')}>
                Trình duyệt Chiết khấu
              </button>
            )}
            {detail.status === 'PendingApproval' && (
              <>
                <button type="button" className="btn sm success" disabled={saving} onClick={() => void act(`v1/quotations/${encodeURIComponent(detail.quoteNo)}/approve`, 'Phê duyệt CK')}>
                  <CheckCircle2 size={14} /> Phê duyệt Chiết khấu
                </button>
                <button type="button" className="btn sm danger" onClick={() => setShowRejectBox((v) => !v)}>
                  Từ chối Chiết khấu
                </button>
              </>
            )}
            {((detail.status === 'Draft' && !detail.requiresApproval) || detail.status === 'Approved') && (
              <button type="button" className="btn sm" disabled={saving} onClick={() => void act(`quotations/${encodeURIComponent(detail.quoteNo)}/send`, 'Gửi khách hàng')}>
                Gửi Báo giá cho Khách hàng
              </button>
            )}
            {detail.status === 'Sent' && (
              <button type="button" className="btn sm success" disabled={saving} onClick={() => void act(`v1/quotations/${encodeURIComponent(detail.quoteNo)}/accept`, 'KH đồng ý')}>
                Xác nhận Khách hàng Đồng ý
              </button>
            )}
          </div>

          {showRejectBox && detail.status === 'PendingApproval' && (
            <form className="fp-danger-box" onSubmit={handleReject}>
              <label>Lý do từ chối chiết khấu *</label>
              <textarea required rows={3} value={rejectReason} onChange={(e) => setRejectReason(e.target.value)} placeholder="Ví dụ: Chiết khấu vượt trần biên lợi nhuận tháng..." />
              <div className="row" style={{ justifyContent: 'flex-end', marginTop: 10 }}>
                <button type="button" className="btn xs ghost" onClick={() => setShowRejectBox(false)}>Đóng</button>
                <button type="submit" className="btn xs danger" disabled={saving}>Xác nhận Từ chối</button>
              </div>
            </form>
          )}
        </div>
      )}

      {/* TAB 4 */}
      {tab === 'convert' && (
        <div className="card">
          {convertedResult && (
            <div className="flash ok">
              <span>
                Đã sinh HĐMB <strong className="mono">{convertedResult.contractNo}</strong> &amp; Đơn bán hàng <strong className="mono">{convertedResult.orderCode}</strong>!
              </span>
              <Link className="btn xs" to={`/orders/${encodeURIComponent(convertedResult.orderCode)}`}>
                Mở Đơn bán {convertedResult.orderCode} →
              </Link>
            </div>
          )}

          {detail.status === 'Converted' ? (
            <div className="fp-box">
              <p style={{ marginTop: 0 }}>Báo giá <strong>{detail.quoteNo}</strong> đã được chuyển đổi thành Hợp đồng &amp; Đơn bán hàng.</p>
              <Link className="btn sm" to="/orders">Xem Danh sách Đơn Bán hàng →</Link>
            </div>
          ) : ['Sent', 'Accepted', 'Approved'].includes(detail.status) ? (
            <div className="fp-box">
              <div className="section-h" style={{ marginTop: 0 }}>Chốt Hợp đồng Mua bán &amp; Khởi tạo Đơn hàng từ {detail.quoteNo}</div>
              <form onSubmit={handleConvert} className="form-grid">
                <div>
                  <label>Chọn VIN giữ chỗ sẵn kho (tuỳ chọn)</label>
                  <select value={convertForm.vin} onChange={(e) => setConvertForm({ ...convertForm, vin: e.target.value })}>
                    <option value="">-- Không giữ VIN ngay --</option>
                    {availableVins.map((v) => (
                      <option key={v.vin} value={v.vin}>{v.vin} · {v.modelName} ({v.colorName})</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label>Hoặc nhập Số khung VIN</label>
                  <input value={convertForm.vin} onChange={(e) => setConvertForm({ ...convertForm, vin: e.target.value })} placeholder="KMH..." />
                </div>
                <div>
                  <label>Kênh bán hàng</label>
                  <select value={convertForm.channel} onChange={(e) => setConvertForm({ ...convertForm, channel: e.target.value })}>
                    <option value="Showroom">Showroom</option>
                    <option value="Website">Website</option>
                    <option value="TikTok">TikTok</option>
                    <option value="Shopee">Shopee</option>
                    <option value="B2B_Fleet">B2B_Fleet</option>
                  </select>
                </div>
                <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end' }}>
                  <button type="submit" className="btn sm teal" disabled={saving}>
                    <ClipboardCheck size={14} /> Sinh HĐMB &amp; Đơn Bán hàng →
                  </button>
                </div>
              </form>
            </div>
          ) : (
            <div className="fp-box muted">
              Báo giá cần đạt trạng thái <strong>Approved</strong>, <strong>Sent</strong> hoặc <strong>Accepted</strong> mới có thể chuyển đổi thành HĐMB &amp; Đơn bán hàng.
              Chuyển sang tab <strong>3. Phê duyệt Chiết khấu</strong> để hoàn tất quy trình duyệt trước.
            </div>
          )}
        </div>
      )}
    </div>
  );
};
