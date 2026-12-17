import React, { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  ArrowLeft,
  CheckCircle2,
  CreditCard,
  FileCode2,
  FileText,
  KeyRound,
  Landmark,
  Printer,
  RotateCcw,
  ShieldCheck,
  Truck,
  UserCheck,
  Wallet,
} from 'lucide-react';
import { apiFetch, downloadBinary, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';
import { useVinaPageExport } from '../vinacore-ui/index.js';

type OrderTab = 'overview' | 'vin' | 'payments' | 'loans' | 'delivery';

const ORDER_STEPS = ['Draft', 'Signed', 'Deposited', 'Paid', 'Delivered', 'Closed'];

export const OrderDetailPage: React.FC = () => {
  const { code } = useParams<{ code?: string }>();
  const isNew = !code || code === 'new';
  const navigate = useNavigate();
  const { openLogin, showFlash } = useAuth();

  const [tab, setTab] = useState<OrderTab>('overview');
  const [loading, setLoading] = useState(!isNew);
  const [saving, setSaving] = useState(false);

  // Order detail state
  const [detail, setDetail] = useState<any>(null);
  const [availableVins, setAvailableVins] = useState<any[]>([]);
  const [allVins, setAllVins] = useState<any[]>([]);
  const [models, setModels] = useState<any[]>([]);
  const [loans, setLoans] = useState<any[]>([]);
  const [refunds, setRefunds] = useState<any[]>([]);
  const [deliveryOrders, setDeliveryOrders] = useState<any[]>([]);

  // Create form state (/orders/new)
  const [createForm, setCreateForm] = useState({
    customerName: '',
    phone: '',
    vin: '',
    model: 'Tucson 2.0 Đặc Biệt',
    dealerCode: 'VN001',
    channel: 'Showroom',
    listPrice: 939000000,
    discount: 20000000,
    vatRate: 10,
    promoCode: '',
  });

  // Tab 2: VIN & PDI inline state
  const [vinInput, setVinInput] = useState('');

  // Tab 3: Payment / VietQR / Cancel & Return inline state
  const [payForm, setPayForm] = useState<{
    kind: 'Deposit' | 'Payment';
    amount: number;
    methodCode: string;
    refNo: string;
  }>({ kind: 'Deposit', amount: 50000000, methodCode: 'VietQR', refNo: '' });
  const [cancelForm, setCancelForm] = useState<{
    mode: 'request-cancel' | 'cancel' | 'request-return';
    forfeitFee: number;
    reason: string;
  }>({ mode: 'request-cancel', forfeitFee: 0, reason: '' });

  // Tab 4: Bank Loan inline state
  const [loanForm, setLoanForm] = useState({
    bankCode: 'TCB',
    loanAmount: 500000000,
    tenorMonths: 60,
    interestRate: 7.9,
    note: '',
  });
  const [loanAction, setLoanAction] = useState<{
    loanNo: string;
    status: string;
    guaranteeNo: string;
    rejectReason: string;
  } | null>(null);

  // Tab 5: DO + TT78 Invoice inline state
  const [doForm, setDoForm] = useState({
    recipientName: '',
    recipientPhone: '',
    deliveryAddress: '',
    transporterName: 'Đội xe trung tâm',
    plateNo: '',
    remark: '',
  });
  const [doComplete, setDoComplete] = useState<{
    doNo: string;
    odoKm: number;
    keyCount: number;
    handoverNote: string;
  } | null>(null);
  const [invForm, setInvForm] = useState({ taxCode: '', address: '', vatRate: 10 });
  const [xmlText, setXmlText] = useState('');
  const [xmlVal, setXmlVal] = useState<any>(null);
  const [xmlLoading, setXmlLoading] = useState(false);

  const loadMasters = useCallback(async () => {
    try {
      const [mRes, vRes] = await Promise.all([
        apiFetch<any>('/api/v1/masters/models?page=1&pageSize=60', {}, () => openLogin()),
        apiFetch<any>('/api/v1/masters/vins?page=1&pageSize=100', {}, () => openLogin()),
      ]);
      setModels(mRes.items || []);
      const vItems = vRes.items || [];
      setAllVins(vItems);
      setAvailableVins(vItems.filter((v: any) => v.unitStatus === 'Available'));
    } catch (err: any) {
      console.warn('[OrderDetailPage] Failed to load master models/VINs:', err);
      showFlash(false, err?.message || 'Không tải được danh mục dòng xe / VIN.');
    }
  }, [openLogin, showFlash]);

  const loadXml = useCallback(
    async (invoiceNo: string) => {
      if (!invoiceNo) return;
      setXmlLoading(true);
      try {
        const [txt, val] = await Promise.all([
          fetch(`/api/v1/invoices/${encodeURIComponent(invoiceNo)}/xml`, { credentials: 'same-origin' }).then((r) => r.text()),
          apiFetch<any>(`/api/v1/invoices/${encodeURIComponent(invoiceNo)}/validate-tt78`, { method: 'POST' }, () => openLogin()),
        ]);
        setXmlText(txt);
        setXmlVal(val);
      } catch (e: any) {
        showFlash(false, e.message);
      } finally {
        setXmlLoading(false);
      }
    },
    [openLogin, showFlash]
  );

  const loadDetail = useCallback(async () => {
    if (isNew || !code) return;
    setLoading(true);
    try {
      const [d, loanRes, refRes, doRes] = await Promise.all([
        apiFetch<any>(`/api/orders/${encodeURIComponent(code)}`, {}, () => openLogin()),
        apiFetch<any>(`/api/v1/bank-loans?q=${encodeURIComponent(code)}&page=1&pageSize=20`, {}, () => openLogin()).catch(() => ({ items: [] })),
        apiFetch<any>(`/api/v1/refunds?q=${encodeURIComponent(code)}&page=1&pageSize=20`, {}, () => openLogin()).catch(() => ({ items: [] })),
        apiFetch<any>(`/api/delivery-orders?orderCode=${encodeURIComponent(code)}&page=1&pageSize=20`, {}, () => openLogin()).catch(() => ({ items: [] })),
      ]);
      setDetail(d);
      setVinInput(d.vin || '');
      setPayForm((p) => ({
        ...p,
        amount: d.outstanding > 0 ? Math.min(p.kind === 'Deposit' ? 50000000 : d.outstanding, d.outstanding) : 0,
        refNo: p.refNo || `${p.kind === 'Deposit' ? 'DEP' : 'PAY'}-${d.code}`,
      }));
      setInvForm((f) => ({ ...f, vatRate: d.vatRate || 10 }));
      setDoForm((f) => ({
        ...f,
        recipientName: f.recipientName || d.customerName || '',
        recipientPhone: f.recipientPhone || d.phone || '',
      }));
      setLoanForm((f) => ({
        ...f,
        loanAmount: Math.round((d.netPrice || 700000000) * 0.7),
      }));
      setLoans((loanRes.items || []).filter((x: any) => x.orderCode === d.code));
      setRefunds((refRes.items || []).filter((x: any) => x.orderCode === d.code));
      setDeliveryOrders(doRes.items || []);
      if (d.invoiceNo) {
        void loadXml(d.invoiceNo);
      } else {
        setXmlText('');
        setXmlVal(null);
      }
    } catch (e: any) {
      showFlash(false, e.message);
    } finally {
      setLoading(false);
    }
  }, [code, isNew, loadXml, openLogin, showFlash]);

  useEffect(() => {
    void loadMasters();
    if (!isNew) void loadDetail();
  }, [isNew, loadDetail, loadMasters]);

  useVinaPageExport(
    {
      title: isNew ? 'Tạo Đơn Bán hàng mới' : `Chi tiết Đơn Bán hàng ${detail?.code || code}`,
      onExportExcel: detail
        ? () =>
            exportCurrentTable(
              'xlsx',
              `Chi tiet Don Ban Hang ${detail.code}`,
              ['Hạng mục', 'Thông tin', 'Giá trị'],
              [
                ['Mã Đơn', detail.code, detail.status],
                ['Khách hàng', `${detail.customerName} (${detail.phone})`, detail.dealerCode],
                ['Dòng xe / VIN', detail.model, detail.vin || 'Chưa gán'],
                ['Giá trị ròng', `VAT ${detail.vatRate}%`, detail.netPrice],
                ['Đã thu', `${detail.payments?.length || 0} phiếu thu`, detail.paid],
                ['Còn phải thu', '', detail.outstanding],
                ['HĐĐT TT78', detail.invoiceNo || 'Chưa phát hành', ''],
              ],
              () => openLogin()
            )
        : undefined,
      onExportPdf: detail
        ? () =>
            downloadBinary(
              `/api/v1/export/orders/${encodeURIComponent(detail.code)}/contract.pdf`,
              `hop-dong-${detail.code}.pdf`,
              () => openLogin()
            )
        : undefined,
    },
    [detail, isNew, code, openLogin]
  );

  // Handlers
  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const r = await apiFetch<any>(
        '/api/orders',
        { method: 'POST', body: JSON.stringify(createForm) },
        () => openLogin()
      );
      showFlash(true, `Đã tạo Đơn bán hàng ${r.code}`);
      navigate(`/orders/${encodeURIComponent(r.code)}`);
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const doSign = async () => {
    if (!detail) return;
    try {
      await apiFetch(`/api/v1/orders/${encodeURIComponent(detail.code)}/sign`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã ký xác nhận đơn ${detail.code}`);
      await loadDetail();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const doClose = async () => {
    if (!detail) return;
    try {
      await apiFetch(`/api/v1/orders/${encodeURIComponent(detail.code)}/close`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã đóng hồ sơ hoàn tất ${detail.code}`);
      await loadDetail();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const handleAssignVin = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail || !vinInput.trim()) return;
    setSaving(true);
    try {
      await apiFetch(
        `/api/v1/orders/${encodeURIComponent(detail.code)}/assign-vin`,
        { method: 'POST', body: JSON.stringify({ vin: vinInput.trim() }) },
        () => openLogin()
      );
      showFlash(true, `Đã gán VIN ${vinInput.trim()} cho đơn ${detail.code}`);
      await Promise.all([loadDetail(), loadMasters()]);
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleTogglePdi = async (v: any, nextPdi: 'Passed' | 'Failed') => {
    try {
      await apiFetch(
        `/api/v1/masters/vins/${v.id}`,
        {
          method: 'PUT',
          body: JSON.stringify({
            vin: v.vin,
            engineNo: v.engineNo,
            modelCode: v.modelCode,
            modelName: v.modelName,
            colorName: v.colorName,
            warehouseName: v.warehouseName,
            manufactureYear: v.manufactureYear || 2026,
            unitStatus: v.unitStatus,
            pdiStatus: nextPdi,
            costPrice: v.costPrice || 0,
            isActive: v.isActive ?? true,
          }),
        },
        () => openLogin()
      );
      showFlash(true, `Đã cập nhật PDI cho VIN ${v.vin} → ${nextPdi}`);
      await loadMasters();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const handlePay = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    setSaving(true);
    try {
      const ep = payForm.kind === 'Deposit' ? 'deposit' : 'pay';
      const r = await apiFetch<any>(
        `/api/orders/${encodeURIComponent(detail.code)}/${ep}`,
        {
          method: 'POST',
          body: JSON.stringify({
            amount: Number(payForm.amount),
            refNo: payForm.refNo,
            methodCode: payForm.methodCode,
          }),
        },
        () => openLogin()
      );
      showFlash(true, `Thu tiền ${detail.code} thành công (${r.status})`);
      setPayForm((p) => ({ ...p, refNo: '' }));
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleCancelOrReturn = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    setSaving(true);
    try {
      const ep =
        cancelForm.mode === 'request-cancel'
          ? `/api/v1/orders/${encodeURIComponent(detail.code)}/request-cancel`
          : cancelForm.mode === 'request-return'
          ? `/api/v1/orders/${encodeURIComponent(detail.code)}/request-return`
          : `/api/v1/orders/${encodeURIComponent(detail.code)}/cancel`;
      const body =
        cancelForm.mode === 'request-return'
          ? { reason: cancelForm.reason, restockingFee: Number(cancelForm.forfeitFee) }
          : { reason: cancelForm.reason, forfeitFee: Number(cancelForm.forfeitFee) };
      const r = await apiFetch<any>(ep, { method: 'POST', body: JSON.stringify(body) }, () => openLogin());
      showFlash(true, `Cập nhật ${r.code}: ${r.status}`);
      setCancelForm((c) => ({ ...c, reason: '' }));
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const doCompleteReturn = async () => {
    if (!detail) return;
    try {
      await apiFetch(`/api/v1/orders/${encodeURIComponent(detail.code)}/complete-return`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã nhập hoàn kho VIN & lập chứng từ hoàn trả (${detail.code})`);
      await Promise.all([loadDetail(), loadMasters()]);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleCreateLoan = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    setSaving(true);
    try {
      const r = await apiFetch<any>(
        '/api/v1/bank-loans',
        {
          method: 'POST',
          body: JSON.stringify({
            orderCode: detail.code,
            bankCode: loanForm.bankCode,
            loanAmount: Number(loanForm.loanAmount),
            tenorMonths: Number(loanForm.tenorMonths),
            interestRate: Number(loanForm.interestRate),
            note: loanForm.note,
          }),
        },
        () => openLogin()
      );
      showFlash(true, `Đã lập hồ sơ vay ${r.loanNo}`);
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleLoanTransition = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!loanAction) return;
    try {
      await apiFetch(
        `/api/v1/bank-loans/${encodeURIComponent(loanAction.loanNo)}/transition`,
        {
          method: 'POST',
          body: JSON.stringify({
            status: loanAction.status,
            guaranteeNo: loanAction.guaranteeNo,
            rejectReason: loanAction.rejectReason,
          }),
        },
        () => openLogin()
      );
      showFlash(true, `Đã cập nhật hồ sơ vay ${loanAction.loanNo} → ${loanAction.status}`);
      setLoanAction(null);
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleCreateDo = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    setSaving(true);
    try {
      const r = await apiFetch<any>(
        '/api/delivery-orders',
        { method: 'POST', body: JSON.stringify({ ...doForm, orderCode: detail.code }) },
        () => openLogin()
      );
      showFlash(true, `Đã lập Lệnh giao xe ${r.deliveryOrderNo}`);
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const doAction = async (doNo: string, subPath: string, label: string, body?: any) => {
    try {
      await apiFetch(
        `/api/${subPath}`,
        { method: 'POST', body: body ? JSON.stringify(body) : undefined },
        () => openLogin()
      );
      showFlash(true, `${label} (${doNo}) thành công`);
      setDoComplete(null);
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleIssueInvoice = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    setSaving(true);
    try {
      const r = await apiFetch<any>(
        `/api/orders/${encodeURIComponent(detail.code)}/invoice`,
        {
          method: 'POST',
          body: JSON.stringify({
            taxCode: invForm.taxCode,
            address: invForm.address,
            vatRate: Number(invForm.vatRate),
          }),
        },
        () => openLogin()
      );
      showFlash(true, `Đã phát hành HĐĐT TT78 ${r.invoiceNo}`);
      await loadDetail();
    } catch (err: any) {
      showFlash(false, err.message);
    } finally {
      setSaving(false);
    }
  };

  const handleSendHilo = async () => {
    if (!detail?.invoiceNo) return;
    try {
      const r = await apiFetch<any>(
        `/api/v1/invoices/${encodeURIComponent(detail.invoiceNo)}/send-hilo`,
        { method: 'POST' },
        () => openLogin()
      );
      showFlash(true, `Đã ký số XAdES-BES & đẩy Hilo CQT (${r.cqtCode})`);
      await loadXml(detail.invoiceNo);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  // CREATE MODE (/orders/new)
  if (isNew) {
    const netPreview = Math.max(0, Number(createForm.listPrice || 0) - Number(createForm.discount || 0));
    const vatPreview = Math.round((netPreview * Number(createForm.vatRate || 10)) / (100 + Number(createForm.vatRate || 10)));
    return (
      <div className="card">
        <div className="fp-head">
          <div className="fp-head-left">
            <button type="button" className="btn ghost sm" onClick={() => navigate('/orders')}>
              <ArrowLeft size={14} /> Quay lại
            </button>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/orders" style={{ color: 'var(--brand)', textDecoration: 'none' }}>Đơn Bán hàng</Link> / Tạo mới
              </div>
              <h2 className="fp-title">Tạo Đơn Bán hàng mới (SalesOrder)</h2>
            </div>
          </div>
        </div>

        <form onSubmit={handleCreate}>
          <div className="grid-2">
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="section-h" style={{ marginTop: 0 }}>1. Thông tin Khách hàng &amp; Kênh bán</div>
              <div className="form-grid">
                <div>
                  <label>Khách hàng *</label>
                  <input required value={createForm.customerName} onChange={(e) => setCreateForm({ ...createForm, customerName: e.target.value })} placeholder="Nguyễn Văn A..." />
                </div>
                <div>
                  <label>Số điện thoại *</label>
                  <input required value={createForm.phone} onChange={(e) => setCreateForm({ ...createForm, phone: e.target.value })} placeholder="090..." />
                </div>
                <div>
                  <label>Mã Đại lý</label>
                  <input value={createForm.dealerCode} onChange={(e) => setCreateForm({ ...createForm, dealerCode: e.target.value })} />
                </div>
                <div>
                  <label>Kênh bán hàng</label>
                  <select value={createForm.channel} onChange={(e) => setCreateForm({ ...createForm, channel: e.target.value })}>
                    <option value="Showroom">Showroom</option>
                    <option value="Website">Website</option>
                    <option value="TikTok">TikTok</option>
                    <option value="Shopee">Shopee</option>
                    <option value="B2B_Fleet">B2B_Fleet</option>
                  </select>
                </div>
              </div>
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="section-h" style={{ marginTop: 0 }}>2. Dòng xe, Giá trị &amp; Giữ VIN</div>
              <div className="form-grid">
                <div style={{ gridColumn: '1 / -1' }}>
                  <label>Chọn nhanh từ Danh mục Dòng xe</label>
                  <select
                    value={createForm.model}
                    onChange={(e) => {
                      const m = models.find((x) => x.modelName === e.target.value);
                      setCreateForm((p) => ({ ...p, model: e.target.value, listPrice: m?.baseListPrice || p.listPrice }));
                    }}
                  >
                    {(!createForm.model && models.length === 0) && <option value="">-- Chọn dòng xe --</option>}
                    {createForm.model && !models.some((m) => m.modelName === createForm.model) && (
                      <option value={createForm.model}>{createForm.model}</option>
                    )}
                    {models.map((m) => (
                      <option key={m.id || m.specCode} value={m.modelName}>
                        {m.modelName} ({m.specCode}) — {fmtMoney(m.baseListPrice)}
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label>Dòng xe *</label>
                  <input required value={createForm.model} onChange={(e) => setCreateForm({ ...createForm, model: e.target.value })} />
                </div>
                <div>
                  <label>Số khung VIN (tuỳ chọn)</label>
                  <select value={createForm.vin} onChange={(e) => setCreateForm({ ...createForm, vin: e.target.value })}>
                    <option value="">-- Chưa gán VIN ngay --</option>
                    {availableVins.map((v) => (
                      <option key={v.vin} value={v.vin}>
                        {v.vin} · {v.modelName} ({v.colorName})
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label>Giá niêm yết (đ) *</label>
                  <input type="number" required min={1} value={createForm.listPrice} onChange={(e) => setCreateForm({ ...createForm, listPrice: Number(e.target.value) })} />
                </div>
                <div>
                  <label>Giảm giá (đ)</label>
                  <input type="number" min={0} value={createForm.discount} onChange={(e) => setCreateForm({ ...createForm, discount: Number(e.target.value) })} />
                </div>
                <div>
                  <label>Thuế suất VAT (%)</label>
                  <select value={createForm.vatRate} onChange={(e) => setCreateForm({ ...createForm, vatRate: Number(e.target.value) })}>
                    <option value={10}>10%</option>
                    <option value={8}>8%</option>
                    <option value={5}>5%</option>
                    <option value={0}>0%</option>
                  </select>
                </div>
                <div>
                  <label>Mã Khuyến mãi (CTKM)</label>
                  <input value={createForm.promoCode} onChange={(e) => setCreateForm({ ...createForm, promoCode: e.target.value })} placeholder="VD: KM-TET-26" />
                </div>
              </div>
            </div>
          </div>

          <div className="dl" style={{ marginTop: 14 }}>
            <div className="dl-item"><span className="k">Giá niêm yết</span><span className="v tnum">{fmtMoney(createForm.listPrice)}</span></div>
            <div className="dl-item"><span className="k">Giảm giá</span><span className="v tnum">{fmtMoney(createForm.discount)}</span></div>
            <div className="dl-item"><span className="k">VAT tách ra ({createForm.vatRate}%)</span><span className="v tnum">{fmtMoney(vatPreview)}</span></div>
            <div className="dl-item"><span className="k">Giá trị ròng dự kiến</span><span className="v tnum" style={{ color: 'var(--brand)', fontSize: 16 }}>{fmtMoney(netPreview)}</span></div>
          </div>

          <div className="row" style={{ justifyContent: 'flex-end', marginTop: 12 }}>
            <button type="button" className="btn ghost" onClick={() => navigate('/orders')}>Hủy bỏ</button>
            <button type="submit" className="btn" disabled={saving}>{saving ? 'Đang lưu...' : 'Tạo Đơn Bán hàng →'}</button>
          </div>
        </form>
      </div>
    );
  }

  if (loading && !detail) {
    return <div className="card muted">Đang tải hồ sơ Đơn bán hàng {code}...</div>;
  }

  if (!detail) {
    return (
      <div className="card">
        <button type="button" className="btn ghost sm" onClick={() => navigate('/orders')}>
          <ArrowLeft size={14} /> Quay lại danh sách
        </button>
        <p className="muted" style={{ marginTop: 12 }}>Không tìm thấy Đơn bán hàng {code}.</p>
      </div>
    );
  }

  const currStepIdx = ORDER_STEPS.indexOf(detail.status);
  const assignedVinObj = allVins.find((v) => v.vin === detail.vin);
  const canMutateOrder = !['Delivered', 'Closed', 'Cancelled', 'Returned'].includes(detail.status);

  return (
    <div>
      {/* Header & Breadcrumb */}
      <div className="card" style={{ marginBottom: 14 }}>
        <div className="fp-head" style={{ marginBottom: 10 }}>
          <div className="fp-head-left">
            <button type="button" className="btn ghost sm" onClick={() => navigate('/orders')}>
              <ArrowLeft size={14} /> Quay lại
            </button>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/orders" style={{ color: 'var(--brand)', textDecoration: 'none' }}>Đơn Bán hàng &amp; Thu cọc</Link> / <span className="mono">{detail.code}</span>
              </div>
              <div className="row" style={{ gap: 8 }}>
                <h2 className="fp-title">Đơn bán {detail.code} — {detail.customerName}</h2>
                <StatusBadge status={detail.status} />
              </div>
            </div>
          </div>
          <div className="row">
            <button
              type="button"
              className="btn sm ghost"
              onClick={() => downloadBinary(`/api/v1/export/orders/${encodeURIComponent(detail.code)}/contract.pdf`, `hop-dong-${detail.code}.pdf`, () => openLogin())}
            >
              <Printer size={13} /> In HĐ PDF
            </button>
            <button
              type="button"
              className="btn sm ghost"
              onClick={() => downloadBinary(`/api/v1/export/orders/${encodeURIComponent(detail.code)}/delivery.pdf`, `phieu-giao-xe-${detail.code}.pdf`, () => openLogin())}
            >
              <Printer size={13} /> In Phiếu giao
            </button>
            {detail.status === 'Draft' && (
              <button type="button" className="btn sm" onClick={doSign}>Ký Hợp đồng</button>
            )}
            {detail.status === 'Delivered' && detail.invoiceNo && (
              <button type="button" className="btn sm success" onClick={doClose}>Đóng hồ sơ (Close)</button>
            )}
          </div>
        </div>

        {/* Lifecycle Stepper */}
        {!['Cancelled', 'Returned'].includes(detail.status) && (
          <div className="stepper" style={{ marginBottom: 0 }}>
            {ORDER_STEPS.map((st, idx) => (
              <div key={st} className={`step-node ${idx < currStepIdx ? 'done' : idx === currStepIdx ? 'active' : ''}`}>
                <span className="step-dot">{idx < currStepIdx ? '✓' : idx + 1}</span>
                <span className="step-label">{st}</span>
                {idx < ORDER_STEPS.length - 1 && <span className="step-line" />}
              </div>
            ))}
          </div>
        )}
      </div>

      {/* 4 KPI Cards */}
      <div className="kpi-grid">
        <div className="kpi" onClick={() => setTab('overview')}>
          <div className="kpi-top"><span className="kpi-label">Giá trị ròng (HĐMB)</span><span className="kpi-icon"><FileText size={16} /></span></div>
          <div className="kpi-val">{fmtMoney(detail.netPrice)}</div>
          <div className="kpi-sub">VAT {detail.vatRate}% {detail.appliedPromoCode ? `· CTKM ${detail.appliedPromoCode}` : ''}</div>
        </div>
        <div className="kpi" onClick={() => setTab('payments')}>
          <div className="kpi-top"><span className="kpi-label">Đã thu khách hàng</span><span className="kpi-icon"><Wallet size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--ok)' }}>{fmtMoney(detail.paid)}</div>
          <div className="kpi-sub">{detail.payments?.length || 0} phiếu thu / hoàn cọc</div>
        </div>
        <div className="kpi" onClick={() => setTab('payments')}>
          <div className="kpi-top"><span className="kpi-label">Còn phải thu</span><span className="kpi-icon"><CreditCard size={16} /></span></div>
          <div className="kpi-val" style={{ color: detail.outstanding > 0 ? 'var(--err)' : 'var(--ok)' }}>{fmtMoney(detail.outstanding)}</div>
          <div className="kpi-sub">{detail.outstanding > 0 ? 'Chưa tất toán công nợ' : 'Đã thanh toán đủ 100%'}</div>
        </div>
        <div className="kpi" onClick={() => setTab('vin')}>
          <div className="kpi-top"><span className="kpi-label">Số khung VIN &amp; HĐĐT</span><span className="kpi-icon"><KeyRound size={16} /></span></div>
          <div className="kpi-val mono" style={{ fontSize: 15 }}>{detail.vin || 'Chưa gán VIN'}</div>
          <div className="kpi-sub">HĐĐT: {detail.invoiceNo || 'Chưa phát hành'} · {detail.dealerCode}</div>
        </div>
      </div>

      {/* 5 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'overview'} className={`fp-tab ${tab === 'overview' ? 'active' : ''}`} onClick={() => setTab('overview')}>
          <UserCheck size={14} /> 1. Tổng quan &amp; KYC
        </button>
        <button type="button" role="tab" aria-selected={tab === 'vin'} className={`fp-tab ${tab === 'vin' ? 'active' : ''}`} onClick={() => setTab('vin')}>
          <KeyRound size={14} /> 2. Phân bổ VIN &amp; PDI
        </button>
        <button type="button" role="tab" aria-selected={tab === 'payments'} className={`fp-tab ${tab === 'payments' ? 'active' : ''}`} onClick={() => setTab('payments')}>
          <CreditCard size={14} /> 3. Thanh toán / VietQR / Hoàn tiền
        </button>
        <button type="button" role="tab" aria-selected={tab === 'loans'} className={`fp-tab ${tab === 'loans' ? 'active' : ''}`} onClick={() => setTab('loans')}>
          <Landmark size={14} /> 4. Hồ sơ Vay Ngân hàng ({loans.length})
        </button>
        <button type="button" role="tab" aria-selected={tab === 'delivery'} className={`fp-tab ${tab === 'delivery' ? 'active' : ''}`} onClick={() => setTab('delivery')}>
          <Truck size={14} /> 5. HĐMB / Giao xe / HĐĐT TT78
        </button>
      </div>

      {/* TAB 1: OVERVIEW & KYC */}
      {tab === 'overview' && (
        <div className="card">
          <div className="section-h" style={{ marginTop: 0 }}>Hồ sơ Khách hàng (KYC) &amp; Hợp đồng</div>
          <div className="dl">
            <div className="dl-item"><span className="k">Khách hàng</span><span className="v">{detail.customerName}</span></div>
            <div className="dl-item"><span className="k">Số điện thoại</span><span className="v mono">{detail.phone}</span></div>
            <div className="dl-item"><span className="k">Dòng xe</span><span className="v">{detail.model}</span></div>
            <div className="dl-item"><span className="k">Đại lý / Kênh bán</span><span className="v">{detail.dealerCode} · {detail.channel}</span></div>
            <div className="dl-item"><span className="k">Giá niêm yết</span><span className="v tnum">{fmtMoney(detail.listPrice)}</span></div>
            <div className="dl-item"><span className="k">Chiết khấu + CTKM</span><span className="v tnum">{fmtMoney((detail.discount || 0) + (detail.promoDiscount || 0))}</span></div>
            <div className="dl-item"><span className="k">Ngày lập đơn</span><span className="v">{fmtDT(detail.createdAt)}</span></div>
            <div className="dl-item"><span className="k">Trạng thái</span><span className="v"><StatusBadge status={detail.status} /></span></div>
          </div>

          {(detail.items || []).length > 0 && (
            <>
              <div className="section-h">Chi tiết Dòng Sản phẩm &amp; Phụ kiện ({detail.items.length})</div>
              <div className="table-wrap" style={{ marginBottom: 14 }}>
                <table>
                  <thead>
                    <tr>
                      <th>Loại</th>
                      <th>Dòng xe / SKU</th>
                      <th>VIN</th>
                      <th className="right">SL</th>
                      <th className="right">Thành tiền</th>
                    </tr>
                  </thead>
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

          <div className="section-h">Lịch sử Kiểm toán (Audit History)</div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr><th>Hành động</th><th>Chuyển trạng thái</th><th>Chi tiết</th><th>Thời gian</th></tr>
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
      )}

      {/* TAB 2: VIN ALLOCATION & PDI */}
      {tab === 'vin' && (
        <div className="card">
          <div className="grid-2">
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="section-h" style={{ marginTop: 0 }}>Trạng thái VIN &amp; Kiểm định PDI hiện tại</div>
              <div className="dl">
                <div className="dl-item"><span className="k">Số khung VIN</span><span className="v mono">{detail.vin || 'Chưa phân bổ'}</span></div>
                <div className="dl-item"><span className="k">Số máy</span><span className="v mono">{assignedVinObj?.engineNo || '—'}</span></div>
                <div className="dl-item"><span className="k">Kho bãi / Màu</span><span className="v">{assignedVinObj ? `${assignedVinObj.warehouseName} · ${assignedVinObj.colorName}` : '—'}</span></div>
                <div className="dl-item">
                  <span className="k">Cổng PDI</span>
                  <span className="v">
                    {assignedVinObj ? (
                      <span className={`badge ${assignedVinObj.pdiStatus === 'Passed' ? 'success' : assignedVinObj.pdiStatus === 'Failed' ? 'danger' : 'warning'}`}>
                        {assignedVinObj.pdiStatus}
                      </span>
                    ) : (
                      'Chưa có dữ liệu kho VIN'
                    )}
                  </span>
                </div>
              </div>
              {assignedVinObj && (
                <div className="row" style={{ marginTop: 8 }}>
                  {assignedVinObj.pdiStatus !== 'Passed' && (
                    <button type="button" className="btn sm success" onClick={() => void handleTogglePdi(assignedVinObj, 'Passed')}>
                      <CheckCircle2 size={14} /> Chốt Đạt PDI
                    </button>
                  )}
                  {assignedVinObj.pdiStatus === 'Passed' && (
                    <button type="button" className="btn sm warning" onClick={() => void handleTogglePdi(assignedVinObj, 'Failed')}>
                      Đánh dấu Lỗi PDI
                    </button>
                  )}
                  <Link className="btn sm ghost" to="/vin-allocation">Mở Bảng điều phối VIN tổng →</Link>
                </div>
              )}
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="section-h" style={{ marginTop: 0 }}>Phân bổ / Đổi Số khung VIN từ Kho</div>
              {canMutateOrder ? (
                <form onSubmit={handleAssignVin}>
                  <div style={{ marginBottom: 10 }}>
                    <label>Chọn nhanh VIN sẵn sàng ({availableVins.length} xe trong kho)</label>
                    <select value={vinInput} onChange={(e) => setVinInput(e.target.value)}>
                      <option value="">-- Chọn VIN sẵn kho hoặc nhập tay --</option>
                      {availableVins.map((v) => (
                        <option key={v.vin} value={v.vin}>
                          {v.vin} · {v.modelName} ({v.colorName}) — {v.warehouseName} [PDI: {v.pdiStatus}]
                        </option>
                      ))}
                    </select>
                  </div>
                  <div style={{ marginBottom: 10 }}>
                    <label>Số khung VIN xác nhận *</label>
                    <input required value={vinInput} onChange={(e) => setVinInput(e.target.value)} placeholder="KMH..." />
                  </div>
                  <button type="submit" className="btn sm" disabled={saving}>
                    <ShieldCheck size={14} /> {detail.vin ? 'Cập nhật / Đổi VIN' : 'Xác nhận Gán VIN'}
                  </button>
                </form>
              ) : (
                <p className="muted">Đơn hàng đang ở trạng thái <strong>{detail.status}</strong>, không thể thay đổi phân bổ VIN.</p>
              )}
            </div>
          </div>
        </div>
      )}

      {/* TAB 3: PAYMENTS / VIETQR / CANCEL & REFUND */}
      {tab === 'payments' && (
        <div className="card">
          <div className="grid-2">
            <div>
              <div className="section-h" style={{ marginTop: 0 }}>Lịch sử Phiếu thu / Hoàn cọc ({detail.payments?.length || 0})</div>
              <div className="table-wrap" style={{ marginBottom: 14 }}>
                <table>
                  <thead>
                    <tr><th>Loại</th><th>Phương thức</th><th>Mã chứng từ</th><th className="right">Số tiền</th><th>Thời gian</th></tr>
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
                          <td className="right tnum"><strong>{fmtMoney(p.amount)}</strong></td>
                          <td className="muted">{fmtDT(p.at)}</td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>

              {refunds.length > 0 && (
                <>
                  <div className="section-h">Phiếu chi Hoàn cọc liên quan ({refunds.length})</div>
                  <div className="table-wrap">
                    <table>
                      <thead>
                        <tr><th>Số Phiếu</th><th className="right">Phạt cọc</th><th className="right">Hoàn trả</th><th>Trạng thái</th></tr>
                      </thead>
                      <tbody>
                        {refunds.map((rf: any) => (
                          <tr key={rf.voucherNo}>
                            <td className="mono"><strong>{rf.voucherNo}</strong></td>
                            <td className="right tnum">{fmtMoney(rf.forfeitFee)}</td>
                            <td className="right tnum" style={{ color: 'var(--err)' }}><strong>{fmtMoney(rf.refundAmount)}</strong></td>
                            <td><StatusBadge status={rf.status} /></td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </>
              )}
            </div>

            <div>
              {canMutateOrder && detail.outstanding > 0 && (
                <div className="fp-box">
                  <div className="section-h" style={{ marginTop: 0 }}>Thu Cọc / Thanh toán &amp; Mã VietQR</div>
                  <form onSubmit={handlePay} className="form-grid">
                    <div>
                      <label>Loại giao dịch</label>
                      <select
                        value={payForm.kind}
                        onChange={(e) => {
                          const k = e.target.value as 'Deposit' | 'Payment';
                          setPayForm((p) => ({
                            ...p,
                            kind: k,
                            amount: k === 'Deposit' ? Math.min(50000000, detail.outstanding) : detail.outstanding,
                            refNo: `${k === 'Deposit' ? 'DEP' : 'PAY'}-${detail.code}`,
                          }));
                        }}
                      >
                        <option value="Deposit">Thu tiền Đặt cọc (Deposit)</option>
                        <option value="Payment">Thu Thanh toán / Tất toán (Payment)</option>
                      </select>
                    </div>
                    <div>
                      <label>Số tiền thu (đ) *</label>
                      <input type="number" required min={1} value={payForm.amount} onChange={(e) => setPayForm({ ...payForm, amount: Number(e.target.value) })} />
                    </div>
                    <div>
                      <label>Phương thức</label>
                      <select value={payForm.methodCode} onChange={(e) => setPayForm({ ...payForm, methodCode: e.target.value })}>
                        <option value="VietQR">VietQR</option>
                        <option value="MiniPay">MiniPay</option>
                        <option value="BankTransfer">Chuyển khoản NH</option>
                        <option value="BankLoan">Giải ngân Ngân hàng</option>
                        <option value="Cash">Tiền mặt</option>
                      </select>
                    </div>
                    <div>
                      <label>Mã chứng từ / RefNo *</label>
                      <input required value={payForm.refNo} onChange={(e) => setPayForm({ ...payForm, refNo: e.target.value })} />
                    </div>
                    {(payForm.methodCode === 'VietQR' || payForm.methodCode === 'BankTransfer') && (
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
                          <div>Số tiền: <strong>{fmtMoney(payForm.amount)}</strong> · ND: <strong className="mono">{payForm.refNo || `COC ${detail.code}`}</strong></div>
                        </div>
                      </div>
                    )}
                    <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end' }}>
                      <button type="submit" className="btn sm success" disabled={saving}>Xác nhận Thu tiền</button>
                    </div>
                  </form>
                </div>
              )}

              {(canMutateOrder || detail.status === 'Delivered' || detail.status === 'ReturnRequested') && (
                <div className="fp-danger-box">
                  <div className="section-h" style={{ marginTop: 0, color: 'var(--err)' }}>
                    <RotateCcw size={13} style={{ verticalAlign: 'text-bottom' }} /> Hủy Hợp đồng / Hoàn cọc / Hoàn trả xe
                  </div>
                  {detail.status === 'ReturnRequested' ? (
                    <div>
                      <p className="muted" style={{ marginTop: 0 }}>Đơn đang ở trạng thái <strong>ReturnRequested</strong>. Xác nhận nhập hoàn kho VIN &amp; lập chứng từ hoàn trả:</p>
                      <button type="button" className="btn sm danger" onClick={doCompleteReturn}>Chốt Hoàn kho &amp; Nhả VIN</button>
                    </div>
                  ) : (
                    <form onSubmit={handleCancelOrReturn} className="form-grid">
                      <div>
                        <label>Nghiệp vụ xử lý</label>
                        <select
                          value={detail.status === 'Delivered' ? 'request-return' : cancelForm.mode}
                          onChange={(e) => setCancelForm({ ...cancelForm, mode: e.target.value as any })}
                        >
                          {detail.status !== 'Delivered' && <option value="request-cancel">Đề xuất Hủy &amp; Lập Phiếu hoàn cọc</option>}
                          {detail.status !== 'Delivered' && <option value="cancel">Hủy Hợp đồng trực tiếp &amp; Nhả VIN</option>}
                          {detail.status === 'Delivered' && <option value="request-return">Yêu cầu Hoàn trả xe sau giao (Return)</option>}
                        </select>
                      </div>
                      <div>
                        <label>
                          {detail.status === 'Delivered' ? 'Phí khấu hao hoàn trả (đ)' : 'Phí phạt hủy cọc (đ)'} — Hoàn lại: {fmtMoney(Math.max(0, (detail.paid || 0) - cancelForm.forfeitFee))}
                        </label>
                        <input type="number" min={0} value={cancelForm.forfeitFee} onChange={(e) => setCancelForm({ ...cancelForm, forfeitFee: Number(e.target.value) })} />
                      </div>
                      <div style={{ gridColumn: '1 / -1' }}>
                        <label>Lý do hủy / hoàn trả *</label>
                        <textarea required rows={2} value={cancelForm.reason} onChange={(e) => setCancelForm({ ...cancelForm, reason: e.target.value })} placeholder="Nhập lý do thực tế..." />
                      </div>
                      <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end' }}>
                        <button type="submit" className="btn sm danger" disabled={saving}>
                          {detail.status === 'Delivered'
                            ? 'Gửi Yêu cầu Hoàn trả'
                            : cancelForm.mode === 'request-cancel'
                            ? 'Gửi Đề xuất Hủy'
                            : 'Xác nhận Hủy HĐ'}
                        </button>
                      </div>
                    </form>
                  )}
                </div>
              )}
            </div>
          </div>
        </div>
      )}

      {/* TAB 4: BANK LOANS */}
      {tab === 'loans' && (
        <div className="card">
          <div className="grid-2">
            <div>
              <div className="section-h" style={{ marginTop: 0 }}>Hồ sơ Vay Ngân hàng của đơn {detail.code} ({loans.length})</div>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr><th>Mã HS</th><th>Ngân hàng</th><th className="right">Số tiền vay</th><th>Bảo lãnh</th><th>Trạng thái</th><th>Xử lý</th></tr>
                  </thead>
                  <tbody>
                    {loans.length === 0 ? (
                      <tr><td colSpan={6} className="muted">Chưa có hồ sơ vay ngân hàng cho đơn này.</td></tr>
                    ) : (
                      loans.map((l) => (
                        <tr key={l.loanNo}>
                          <td className="mono"><strong>{l.loanNo}</strong></td>
                          <td><strong>{l.bankName}</strong><div className="muted">LTV {l.ltvPercent}% · {l.tenorMonths}T · {l.interestRate}%</div></td>
                          <td className="right tnum"><strong>{fmtMoney(l.loanAmount)}</strong></td>
                          <td className="mono">{l.guaranteeNo || '—'}</td>
                          <td><StatusBadge status={l.status} /></td>
                          <td>
                            <div className="row" style={{ gap: 4 }}>
                              {l.status === 'Submitted' && (
                                <button type="button" className="btn xs" onClick={() => setLoanAction({ loanNo: l.loanNo, status: 'Appraised', guaranteeNo: '', rejectReason: '' })}>Thẩm định</button>
                              )}
                              {(l.status === 'Submitted' || l.status === 'Appraised') && (
                                <button type="button" className="btn xs teal" onClick={() => setLoanAction({ loanNo: l.loanNo, status: 'GuaranteeIssued', guaranteeNo: `BL-${l.bankCode}-${l.loanNo}`, rejectReason: '' })}>Bảo lãnh</button>
                              )}
                              {(l.status === 'GuaranteeIssued' || l.status === 'Appraised') && (
                                <button type="button" className="btn xs success" onClick={() => setLoanAction({ loanNo: l.loanNo, status: 'Disbursed', guaranteeNo: l.guaranteeNo || `BL-${l.loanNo}`, rejectReason: '' })}>Giải ngân</button>
                              )}
                              {l.status !== 'Disbursed' && l.status !== 'Rejected' && (
                                <button type="button" className="btn xs danger" onClick={() => setLoanAction({ loanNo: l.loanNo, status: 'Rejected', guaranteeNo: '', rejectReason: '' })}>Từ chối</button>
                              )}
                            </div>
                          </td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>

              {loanAction && (
                <form className="fp-box" style={{ marginTop: 12 }} onSubmit={handleLoanTransition}>
                  <div className="section-h" style={{ marginTop: 0 }}>Cập nhật Tín dụng: {loanAction.loanNo} → {loanAction.status}</div>
                  {loanAction.status === 'Rejected' ? (
                    <div style={{ marginBottom: 10 }}>
                      <label>Lý do Ngân hàng từ chối *</label>
                      <textarea required rows={2} value={loanAction.rejectReason} onChange={(e) => setLoanAction({ ...loanAction, rejectReason: e.target.value })} />
                    </div>
                  ) : (
                    <div style={{ marginBottom: 10 }}>
                      <label>Số Thư bảo lãnh / Chứng từ giải ngân</label>
                      <input value={loanAction.guaranteeNo} onChange={(e) => setLoanAction({ ...loanAction, guaranteeNo: e.target.value })} />
                    </div>
                  )}
                  <div className="row" style={{ justifyContent: 'flex-end' }}>
                    <button type="button" className="btn xs ghost" onClick={() => setLoanAction(null)}>Hủy</button>
                    <button type="submit" className="btn xs">Xác nhận cập nhật</button>
                  </div>
                </form>
              )}
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <div className="section-h" style={{ marginTop: 0 }}>Nộp Hồ sơ Vay Ngân hàng mới</div>
              <form onSubmit={handleCreateLoan} className="form-grid">
                <div>
                  <label>Ngân hàng *</label>
                  <select value={loanForm.bankCode} onChange={(e) => setLoanForm({ ...loanForm, bankCode: e.target.value })}>
                    <option value="TCB">Techcombank Auto (TCB)</option>
                    <option value="VCB">Vietcombank (VCB)</option>
                    <option value="VPB">VPBank Auto (VPB)</option>
                    <option value="BIDV">BIDV</option>
                    <option value="VIB">VIB Auto (VIB)</option>
                  </select>
                </div>
                <div>
                  <label>Số tiền đề nghị vay (đ) *</label>
                  <input type="number" required min={10000000} value={loanForm.loanAmount} onChange={(e) => setLoanForm({ ...loanForm, loanAmount: Number(e.target.value) })} />
                </div>
                <div>
                  <label>Kỳ hạn (tháng)</label>
                  <input type="number" min={12} max={96} value={loanForm.tenorMonths} onChange={(e) => setLoanForm({ ...loanForm, tenorMonths: Number(e.target.value) })} />
                </div>
                <div>
                  <label>Lãi suất (%/năm)</label>
                  <input type="number" step="0.1" value={loanForm.interestRate} onChange={(e) => setLoanForm({ ...loanForm, interestRate: Number(e.target.value) })} />
                </div>
                <div style={{ gridColumn: '1 / -1' }}>
                  <label>Ghi chú thẩm định</label>
                  <input value={loanForm.note} onChange={(e) => setLoanForm({ ...loanForm, note: e.target.value })} placeholder="Hồ sơ thu nhập / tài sản đảm bảo..." />
                </div>
                <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end' }}>
                  <button type="submit" className="btn sm" disabled={saving}>Nộp Hồ sơ Vay</button>
                </div>
              </form>
            </div>
          </div>
        </div>
      )}

      {/* TAB 5: CONTRACT / DELIVERY ORDER / TT78 E-INVOICE */}
      {tab === 'delivery' && (
        <div className="card">
          <div className="grid-2">
            {/* Delivery Orders */}
            <div>
              <div className="section-h" style={{ marginTop: 0 }}>Lệnh Xuất kho &amp; Bàn giao Xe (DO) ({deliveryOrders.length})</div>
              <div className="table-wrap" style={{ marginBottom: 12 }}>
                <table>
                  <thead>
                    <tr><th>Số DO</th><th>Người nhận / Địa chỉ</th><th>PDI</th><th>Trạng thái</th><th>Thao tác</th></tr>
                  </thead>
                  <tbody>
                    {deliveryOrders.length === 0 ? (
                      <tr><td colSpan={5} className="muted">Chưa lập Lệnh Giao xe (DO) cho đơn này.</td></tr>
                    ) : (
                      deliveryOrders.map((r) => (
                        <tr key={r.deliveryOrderNo}>
                          <td className="mono"><strong>{r.deliveryOrderNo}</strong></td>
                          <td><strong>{r.recipientName}</strong><div className="muted">{r.deliveryAddress}</div></td>
                          <td><span className={`badge ${r.pdiPassed ? 'success' : 'danger'}`}>{r.pdiPassed ? 'Đạt' : 'Lỗi'}</span></td>
                          <td><StatusBadge status={r.status} /></td>
                          <td>
                            <div className="row" style={{ gap: 4 }}>
                              {r.status === 'Pending' && (
                                <button type="button" className="btn xs" onClick={() => void doAction(r.deliveryOrderNo, `delivery-orders/${encodeURIComponent(r.deliveryOrderNo)}/approve`, 'Duyệt xuất kho')}>Duyệt</button>
                              )}
                              {r.status === 'Approved' && (
                                <button type="button" className="btn xs warning" onClick={() => void doAction(r.deliveryOrderNo, `v1/delivery-orders/${encodeURIComponent(r.deliveryOrderNo)}/dispatch`, 'Xuất bãi')}>Xuất bãi</button>
                              )}
                              {(r.status === 'Approved' || r.status === 'InTransit') && (
                                <button type="button" className="btn xs success" onClick={() => setDoComplete({ doNo: r.deliveryOrderNo, odoKm: 10, keyCount: 2, handoverNote: 'Bàn giao đủ xe, 2 chìa khóa & hồ sơ' })}>Bàn giao</button>
                              )}
                            </div>
                          </td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>

              {doComplete && (
                <form
                  className="fp-box"
                  onSubmit={(e) => {
                    e.preventDefault();
                    void doAction(doComplete.doNo, `delivery-orders/${encodeURIComponent(doComplete.doNo)}/complete`, 'Hoàn tất bàn giao xe', {
                      odoKm: Number(doComplete.odoKm),
                      keyCount: Number(doComplete.keyCount),
                      handoverNote: doComplete.handoverNote,
                    });
                  }}
                >
                  <div className="section-h" style={{ marginTop: 0 }}>Biên bản Bàn giao Xe — {doComplete.doNo}</div>
                  <div className="form-grid">
                    <div><label>ODO (km) *</label><input type="number" min={0} required value={doComplete.odoKm} onChange={(e) => setDoComplete({ ...doComplete, odoKm: Number(e.target.value) })} /></div>
                    <div><label>Số chìa khóa *</label><input type="number" min={1} required value={doComplete.keyCount} onChange={(e) => setDoComplete({ ...doComplete, keyCount: Number(e.target.value) })} /></div>
                    <div style={{ gridColumn: '1 / -1' }}><label>Ghi chú biên bản *</label><input required value={doComplete.handoverNote} onChange={(e) => setDoComplete({ ...doComplete, handoverNote: e.target.value })} /></div>
                  </div>
                  <div className="row" style={{ justifyContent: 'flex-end', marginTop: 10 }}>
                    <button type="button" className="btn xs ghost" onClick={() => setDoComplete(null)}>Hủy</button>
                    <button type="submit" className="btn xs success">Xác nhận Bàn giao</button>
                  </div>
                </form>
              )}

              {canMutateOrder && (
                <div className="fp-box">
                  <div className="section-h" style={{ marginTop: 0 }}>Lập Lệnh Giao xe (DO) mới</div>
                  <form onSubmit={handleCreateDo} className="form-grid">
                    <div><label>Người nhận xe *</label><input required value={doForm.recipientName} onChange={(e) => setDoForm({ ...doForm, recipientName: e.target.value })} /></div>
                    <div><label>SĐT người nhận *</label><input required value={doForm.recipientPhone} onChange={(e) => setDoForm({ ...doForm, recipientPhone: e.target.value })} /></div>
                    <div style={{ gridColumn: '1 / -1' }}><label>Địa điểm giao xe *</label><input required value={doForm.deliveryAddress} onChange={(e) => setDoForm({ ...doForm, deliveryAddress: e.target.value })} placeholder="Showroom hoặc địa chỉ giao tận nhà..." /></div>
                    <div><label>Đơn vị vận tải</label><input value={doForm.transporterName} onChange={(e) => setDoForm({ ...doForm, transporterName: e.target.value })} /></div>
                    <div><label>Biển số xe lồng</label><input value={doForm.plateNo} onChange={(e) => setDoForm({ ...doForm, plateNo: e.target.value })} /></div>
                    <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end' }}>
                      <button type="submit" className="btn sm" disabled={saving}>Lập Lệnh Giao xe (DO)</button>
                    </div>
                  </form>
                </div>
              )}
            </div>

            {/* E-Invoice TT78 */}
            <div>
              <div className="section-h" style={{ marginTop: 0 }}>
                <FileCode2 size={14} style={{ verticalAlign: 'text-bottom' }} /> Hóa đơn Điện tử GTGT (TT78 2.1.0 &amp; Hilo CQT)
              </div>
              {detail.invoiceNo ? (
                <div className="fp-box">
                  <div className="row" style={{ justifyContent: 'space-between', marginBottom: 10 }}>
                    <div>
                      <strong className="mono" style={{ fontSize: 15 }}>{detail.invoiceNo}</strong>
                      <div className="muted">Đã phát hành cho đơn {detail.code}</div>
                    </div>
                    <div className="row">
                      <button
                        type="button"
                        className="btn xs ghost"
                        onClick={() => downloadBinary(`/api/v1/invoices/${encodeURIComponent(detail.invoiceNo)}/xml`, `${detail.invoiceNo}-tt78.xml`, () => openLogin())}
                      >
                        Tải .XML
                      </button>
                      <button type="button" className="btn xs teal" onClick={handleSendHilo}>Ký XAdES-BES &amp; Đẩy Hilo CQT</button>
                    </div>
                  </div>
                  {xmlLoading ? (
                    <div className="muted">Đang kiểm định 12 tiêu chí XML TT78...</div>
                  ) : (
                    <>
                      {xmlVal && (
                        <div style={{ marginBottom: 10 }}>
                          <span className={`badge ${xmlVal.allPassed ? 'success' : 'warning'}`}>
                            Kiểm định TT78: Đạt {xmlVal.passedCount} / {xmlVal.totalCount} tiêu chí
                          </span>
                        </div>
                      )}
                      <pre className="xml-box mono">{xmlText || 'Chưa tải được XML'}</pre>
                    </>
                  )}
                </div>
              ) : ['Paid', 'Delivered', 'Closed'].includes(detail.status) ? (
                <div className="fp-box">
                  <form onSubmit={handleIssueInvoice} className="form-grid">
                    <div>
                      <label>Mã số thuế / CCCD người mua *</label>
                      <input required value={invForm.taxCode} onChange={(e) => setInvForm({ ...invForm, taxCode: e.target.value })} placeholder="Nhập MST / CCCD..." />
                    </div>
                    <div>
                      <label>Thuế suất GTGT</label>
                      <select value={invForm.vatRate} onChange={(e) => setInvForm({ ...invForm, vatRate: Number(e.target.value) })}>
                        <option value={10}>10%</option>
                        <option value={8}>8% (Nghị quyết giảm VAT)</option>
                        <option value={5}>5%</option>
                        <option value={0}>0%</option>
                      </select>
                    </div>
                    <div style={{ gridColumn: '1 / -1' }}>
                      <label>Địa chỉ xuất hóa đơn *</label>
                      <input required value={invForm.address} onChange={(e) => setInvForm({ ...invForm, address: e.target.value })} placeholder="Nhập địa chỉ xuất hóa đơn..." />
                    </div>
                    <div style={{ gridColumn: '1 / -1', display: 'flex', justifyContent: 'flex-end' }}>
                      <button type="submit" className="btn sm teal" disabled={saving}>Phát hành HĐĐT TT78</button>
                    </div>
                  </form>
                </div>
              ) : (
                <div className="fp-box muted">
                  Đơn hàng cần đạt trạng thái <strong>Paid</strong> hoặc <strong>Delivered</strong> trước khi phát hành Hóa đơn Điện tử GTGT TT78.
                </div>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
};
