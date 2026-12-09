import React, { useEffect, useState } from 'react';
import { AlertTriangle, Calculator, Plus, Trash2 } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDate, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { ModalBackdrop } from '../components/BackdropModal';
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

export const QuotationsPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');
  const [q, setQ] = useState('');

  const [detail, setDetail] = useState<any>(null);
  const [createOpen, setCreateOpen] = useState(false);
  const [custName, setCustName] = useState('');
  const [phone, setPhone] = useState('');
  const [dealerCode, setDealerCode] = useState('VN001');
  const [consultant, setConsultant] = useState('Phạm Văn Hải');
  const [note, setNote] = useState('');
  const [lines, setLines] = useState<QuoteLine[]>([
    { model: 'Tucson 2.0 Đặc Biệt', specCode: 'TUC-SPE', colorCode: 'Trắng', quantity: 1, unitPrice: 939000000, discountAmount: 20000000, promoAmount: 5000000 },
  ]);

  const [rejectModal, setRejectModal] = useState<{ quoteNo: string; reason: string } | null>(null);
  const [convertModal, setConvertModal] = useState<{ quoteNo: string; vin: string; channel: string } | null>(null);

  // B2 Rolling-Price & Installment Estimator sub-view
  const [subView, setSubView] = useState<'list' | 'estimator'>('list');
  const [models, setModels] = useState<any[]>([]);
  const [banks, setBanks] = useState<any[]>([]);
  const [est, setEst] = useState({
    modelName: 'Tucson 2.0 Đặc Biệt',
    specCode: 'TUC-SPE',
    fuelType: 'Gasoline',
    listPrice: 939000000,
    discount: 20000000,
    accessories: 10000000,
    province: 'HN',
    downPct: 20,
    ratePct: 7.9,
    termMonths: 60,
  });

  useEffect(() => {
    Promise.all([
      apiFetch<any>('/api/v1/masters/models?page=1&pageSize=50', {}, () => openLogin()).catch(() => ({ items: [] })),
      apiFetch<any>('/api/v1/masters/banks?page=1&pageSize=30', {}, () => openLogin()).catch(() => ({ items: [] })),
    ]).then(([mRes, bRes]) => {
      setModels(mRes.items || []);
      setBanks(bRes.items || []);
    });
  }, []);

  const estFinalPrice = Math.max(0, est.listPrice - est.discount);
  const estLptbRate = est.fuelType === 'EV' ? 0 : est.province === 'HN' || est.province === 'HP' || est.province === 'QN' ? 0.12 : 0.10;
  const estLptb = Math.round(est.listPrice * estLptbRate);
  const estPlateFee = est.province === 'HN' || est.province === 'HCM' ? 20000000 : 1000000;
  const estFixedFees = 1560000 + 340000 + 480700 + Math.round(estFinalPrice * 0.015);
  const estTotalRolling = estFinalPrice + estLptb + estPlateFee + estFixedFees + est.accessories;
  const estDownPay = Math.round(estTotalRolling * (est.downPct / 100));
  const estLoanAmt = Math.max(0, estTotalRolling - estDownPay);
  const estMonthlyRate = est.ratePct / 100 / 12;
  const estMonthlyPay = est.termMonths > 0 && estMonthlyRate > 0
    ? Math.round((estLoanAmt * estMonthlyRate * Math.pow(1 + estMonthlyRate, est.termMonths)) / (Math.pow(1 + estMonthlyRate, est.termMonths) - 1))
    : Math.round(estLoanAmt / Math.max(1, est.termMonths));

  const pushEstimatorToQuote = () => {
    setLines([{
      model: est.modelName,
      specCode: est.specCode || 'STD',
      colorCode: 'Trắng',
      quantity: 1,
      unitPrice: est.listPrice,
      discountAmount: est.discount,
      promoAmount: 0,
    }]);
    setNote(`Dự toán lăn bánh ${est.province}: ${fmtMoney(estTotalRolling)} (LPTB ${Math.round(estLptbRate * 100)}%, vay ${100 - est.downPct}% / ${est.termMonths}th)`);
    setCreateOpen(true);
  };

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      if (q.trim()) qs.set('q', q.trim());
      const r = await apiFetch<any>(`/api/quotations?${qs}`, {}, () => openLogin());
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
    title: subView === 'estimator' ? 'Dự toán Lăn bánh & Trả góp Xe' : 'Báo giá Bán xe Đa dòng',
    onExportExcel: () => {
      if (subView === 'estimator') {
        return exportCurrentTable(
          'xlsx',
          'Dự toán Lăn bánh và Trả góp Xe',
          ['Hạng mục', 'Thông số', 'Số tiền (VNĐ)'],
          [
            ['Dòng xe', `${est.modelName} (${est.specCode})`, est.listPrice],
            ['Giảm giá / Ưu đãi', est.province, -est.discount],
            ['Lệ phí trước bạ', `${Math.round(estLptbRate * 100)}%`, estLptb],
            ['Phí biển số', est.province, estPlateFee],
            ['Phí cố định & Bảo hiểm', 'Đăng kiểm + Đường bộ + BH', estFixedFees],
            ['Phụ kiện lắp thêm', '', est.accessories],
            ['Tổng chi phí lăn bánh', `${est.downPct}% trả trước`, estTotalRolling],
            ['Số tiền vay ngân hàng', `${est.termMonths} tháng · ${est.ratePct}%/năm`, estLoanAmt],
            ['Trả góp hàng tháng ước tính', '', estMonthlyPay],
          ],
          () => openLogin()
        );
      }
      return exportCurrentTable(
        'xlsx',
        'Danh sách Báo giá Bán xe',
        ['Số Báo giá', 'Khách hàng', 'SĐT', 'Dòng xe', 'Đại lý', 'Giá niêm yết', 'Chiết khấu %', 'Giá chào bán', 'Trạng thái', 'Hiệu lực đến'],
        rows.map((r) => [r.quoteNo, r.customerName, r.phone, r.model, r.dealerCode, r.listPrice, r.discountPercent, r.totalPrice, r.status, fmtDate(r.validUntil)]),
        () => openLogin()
      );
    },
    onExportPdf: () => {
      if (subView === 'estimator') {
        return exportCurrentTable(
          'pdf',
          'DỰ TOÁN CHI PHÍ LĂN BÁNH & TRẢ GÓP XE',
          ['Hạng mục', 'Chi tiết', 'Số tiền'],
          [
            ['Dòng xe', `${est.modelName} (${est.specCode})`, fmtMoney(est.listPrice)],
            ['Giảm giá ưu đãi', est.province, fmtMoney(-est.discount)],
            ['Lệ phí trước bạ', `${Math.round(estLptbRate * 100)}%`, fmtMoney(estLptb)],
            ['Phí cấp biển số', est.province, fmtMoney(estPlateFee)],
            ['Đăng kiểm, đường bộ, BH', '', fmtMoney(estFixedFees)],
            ['Tổng lăn bánh', `Trả trước ${est.downPct}%`, fmtMoney(estTotalRolling)],
            ['Khoản vay & Góp/tháng', `${est.termMonths}th · ${est.ratePct}%`, `${fmtMoney(estLoanAmt)} (${fmtMoney(estMonthlyPay)}/th)`],
          ],
          () => openLogin()
        );
      }
      return exportCurrentTable(
        'pdf',
        'DANH SÁCH BÁO GIÁ BÁN XE Ô TÔ',
        ['Số BG', 'Khách hàng', 'Dòng xe', 'Niêm yết', 'CK %', 'Giá chào bán', 'Trạng thái'],
        rows.map((r) => [r.quoteNo, `${r.customerName} (${r.phone})`, r.model, fmtMoney(r.listPrice), `${r.discountPercent}%`, fmtMoney(r.totalPrice), r.status]),
        () => openLogin()
      );
    },
  }, [rows, subView, est, estLptb, estPlateFee, estFixedFees, estTotalRolling, estLoanAmt, estMonthlyPay, openLogin]);

  const totalGross = lines.reduce((s, l) => s + l.unitPrice * l.quantity, 0);
  const totalDisc = lines.reduce((s, l) => s + l.discountAmount + l.promoAmount, 0);
  const totalNet = Math.max(0, totalGross - totalDisc);
  const discPct = totalGross > 0 ? (totalDisc / totalGross) * 100 : 0;

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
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
      setCreateOpen(false);
      await load(1, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const act = async (quoteNo: string, endpoint: string, label: string) => {
    try {
      await apiFetch(`/api/${endpoint}`, { method: 'POST' }, () => openLogin());
      showFlash(true, `${label} (${quoteNo}) thành công`);
      await load(page, pageSize);
      if (detail?.quoteNo === quoteNo) {
        const d = await apiFetch(`/api/quotations/${encodeURIComponent(quoteNo)}`, {}, () => openLogin());
        setDetail(d);
      }
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleReject = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!rejectModal) return;
    try {
      await apiFetch(`/api/v1/quotations/${encodeURIComponent(rejectModal.quoteNo)}/reject`, {
        method: 'POST',
        body: JSON.stringify({ reason: rejectModal.reason }),
      }, () => openLogin());
      showFlash(true, `Đã từ chối báo giá ${rejectModal.quoteNo}`);
      setRejectModal(null);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleConvert = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!convertModal) return;
    try {
      const r = await apiFetch<any>(`/api/quotations/${encodeURIComponent(convertModal.quoteNo)}/convert-order`, {
        method: 'POST',
        body: JSON.stringify({ vin: convertModal.vin || null, channel: convertModal.channel }),
      }, () => openLogin());
      showFlash(true, `Đã sinh HĐMB ${r.contractNo} & Đơn bán ${r.orderCode}`);
      setConvertModal(null);
      await load(page, pageSize);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const openDetail = async (quoteNo: string) => {
    try {
      const d = await apiFetch(`/api/quotations/${encodeURIComponent(quoteNo)}`, {}, () => openLogin());
      setDetail(d);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'quoteNo', title: 'Số Báo giá', render: (r) => <span className="mono">{r.quoteNo}</span> },
    { key: 'customer', title: 'Khách hàng', render: (r) => <><strong>{r.customerName}</strong><div className="muted">{r.phone}</div></> },
    { key: 'model', title: 'Dòng xe / Số dòng', render: (r) => <><strong>{r.model}</strong><div className="muted">{r.itemCount || 1} dòng · {r.dealerCode}</div></> },
    { key: 'listPrice', title: 'Niêm yết', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.listPrice)}</span> },
    {
      key: 'discount',
      title: 'Chiết khấu',
      align: 'right',
      render: (r) => (
        <span className={`badge ${r.discountPercent > 10 ? 'danger' : 'secondary'}`}>
          {r.discountPercent > 10 && <AlertTriangle size={11} />} {r.discountPercent}%
        </span>
      ),
    },
    { key: 'totalPrice', title: 'Giá chào bán', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.totalPrice)}</strong> },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'validUntil', title: 'Hiệu lực', render: (r) => <span className="muted">{fmtDate(r.validUntil)}</span> },
    {
      key: 'actions',
      title: 'Thao tác',
      render: (r) => (
        <div className="row" style={{ gap: 5 }} onClick={(e) => e.stopPropagation()}>
          {r.status === 'Draft' && r.requiresApproval && (
            <button type="button" className="btn xs warning" onClick={() => act(r.quoteNo, `v1/quotations/${encodeURIComponent(r.quoteNo)}/submit-approval`, 'Trình duyệt CK')}>Trình duyệt</button>
          )}
          {r.status === 'PendingApproval' && (
            <>
              <button type="button" className="btn xs success" onClick={() => act(r.quoteNo, `v1/quotations/${encodeURIComponent(r.quoteNo)}/approve`, 'Phê duyệt CK')}>Duyệt</button>
              <button type="button" className="btn xs danger" onClick={() => setRejectModal({ quoteNo: r.quoteNo, reason: '' })}>Từ chối</button>
            </>
          )}
          {(r.status === 'Draft' && !r.requiresApproval) || r.status === 'Approved' ? (
            <button type="button" className="btn xs primary" onClick={() => act(r.quoteNo, `quotations/${encodeURIComponent(r.quoteNo)}/send`, 'Gửi khách hàng')}>Gửi KH</button>
          ) : null}
          {r.status === 'Sent' && (
            <button type="button" className="btn xs primary" onClick={() => act(r.quoteNo, `v1/quotations/${encodeURIComponent(r.quoteNo)}/accept`, 'KH đồng ý')}>KH Đồng ý</button>
          )}
          {(r.status === 'Sent' || r.status === 'Accepted' || r.status === 'Approved') && (
            <button type="button" className="btn xs teal" onClick={() => setConvertModal({ quoteNo: r.quoteNo, vin: '', channel: 'Showroom' })}>Chốt HĐ</button>
          )}
        </div>
      ),
    },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">B2 · Báo giá Bán xe Đa dòng &amp; Dự toán Lăn bánh VN 2026</h2>
          <div className="muted">Tính lăn bánh theo Tỉnh/Thành (LPTB 12%/10%/BEV 0%), trả góp NH &amp; kiểm soát Chiết khấu (&gt;10% Guard)</div>
        </div>
        <div className="row">
          <button type="button" className={`btn sm ${subView === 'list' ? '' : 'ghost'}`} onClick={() => setSubView('list')}>
            Danh sách Báo giá ({totalCount})
          </button>
          <button type="button" className={`btn sm ${subView === 'estimator' ? '' : 'ghost'}`} onClick={() => setSubView('estimator')}>
            <Calculator size={14} /> Dự toán Lăn bánh &amp; Trả góp
          </button>
          <button type="button" className="btn sm" onClick={() => setCreateOpen(true)}>
            <Plus size={14} /> Tạo Báo giá đa dòng
          </button>
        </div>
      </div>

      {subView === 'estimator' ? (
        <div style={{ marginTop: 8 }}>
          <div className="grid-2" style={{ gap: 16 }}>
            <div className="card" style={{ marginBottom: 0, background: 'var(--surface-subtle)' }}>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Thông số Xe &amp; Phương án Tài chính</h3>
              <div className="form-grid">
                <div style={{ gridColumn: '1 / -1' }}>
                  <label>Chọn Dòng xe từ Danh mục Master</label>
                  <select
                    value={est.modelName}
                    onChange={(e) => {
                      const m = models.find((x) => x.modelName === e.target.value);
                      setEst((p) => ({
                        ...p,
                        modelName: e.target.value,
                        specCode: m?.specCode || p.specCode,
                        fuelType: m?.fuelType || 'Gasoline',
                        listPrice: m?.baseListPrice || p.listPrice,
                      }));
                    }}
                  >
                    {models.length === 0 && <option value="Tucson 2.0 Đặc Biệt">Tucson 2.0 Đặc Biệt</option>}
                    {models.map((m) => (
                      <option key={m.id || m.specCode} value={m.modelName}>
                        {m.modelName} ({m.specCode}) — {fmtMoney(m.baseListPrice)}
                      </option>
                    ))}
                  </select>
                </div>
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
                <div><label>Giá niêm yết (đ)</label><input type="number" value={est.listPrice} onChange={(e) => setEst({ ...est, listPrice: Number(e.target.value) })} /></div>
                <div><label>Giảm giá / Ưu đãi (đ)</label><input type="number" value={est.discount} onChange={(e) => setEst({ ...est, discount: Number(e.target.value) })} /></div>
                <div><label>Phụ kiện kèm theo (đ)</label><input type="number" value={est.accessories} onChange={(e) => setEst({ ...est, accessories: Number(e.target.value) })} /></div>
                <div>
                  <label>Ngân hàng tài trợ</label>
                  <select onChange={(e) => {
                    const b = banks.find((x) => x.bankCode === e.target.value);
                    if (b) setEst((p) => ({ ...p, ratePct: b.preferentialRate || 7.9 }));
                  }}>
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

            <div className="card" style={{ marginBottom: 0 }}>
              <h3 className="card-title" style={{ marginBottom: 12 }}>Bảng Dự toán Chi phí Lăn bánh &amp; Trả góp NH</h3>
              <div className="dl">
                <div className="dl-item"><span className="k">Giá xe sau ưu đãi</span><span className="v">{fmtMoney(estFinalPrice)}</span></div>
                <div className="dl-item"><span className="k">Lệ phí trước bạ ({Math.round(estLptbRate * 100)}%)</span><span className="v">{fmtMoney(estLptb)}</span></div>
                <div className="dl-item"><span className="k">Phí cấp biển số ({est.province})</span><span className="v">{fmtMoney(estPlateFee)}</span></div>
                <div className="dl-item"><span className="k">Bảo hiểm Vật chất, TNDS, ĐK &amp; ĐB</span><span className="v">{fmtMoney(estFixedFees)}</span></div>
                <div className="dl-item"><span className="k">Phụ kiện 3S</span><span className="v">{fmtMoney(est.accessories)}</span></div>
                <div className="dl-item"><span className="k"><strong>Tổng lăn bánh dự kiến</strong></span><span className="v" style={{ color: 'var(--brand)', fontSize: 16 }}><strong>{fmtMoney(estTotalRolling)}</strong></span></div>
              </div>
              <div className="dl" style={{ marginTop: 12 }}>
                <div className="dl-item"><span className="k">Trả trước ({est.downPct}%)</span><span className="v">{fmtMoney(estDownPay)}</span></div>
                <div className="dl-item"><span className="k">Dư nợ vay NH ({100 - est.downPct}%)</span><span className="v">{fmtMoney(estLoanAmt)}</span></div>
                <div className="dl-item"><span className="k">Trả góp bình quân / tháng</span><span className="v" style={{ color: 'var(--teal)' }}><strong>{fmtMoney(estMonthlyPay)} / tháng</strong></span></div>
              </div>
              <div style={{ marginTop: 14, display: 'flex', gap: 8, justifyContent: 'flex-end', flexWrap: 'wrap' }}>
                <button type="button" className="btn sm primary" onClick={pushEstimatorToQuote}>
                  <Plus size={14} /> Chuyển số liệu sang Form Lập Báo giá →
                </button>
              </div>
            </div>
          </div>
        </div>
      ) : (
        <>
          <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Draft">Draft (Nháp)</option>
            <option value="PendingApproval">PendingApproval (Chờ duyệt CK &gt;10%)</option>
            <option value="Approved">Approved (Đã duyệt)</option>
            <option value="Sent">Sent (Đã gửi KH)</option>
            <option value="Accepted">Accepted (Khách đồng ý)</option>
            <option value="Converted">Converted (Đã chốt HĐ)</option>
            <option value="Rejected">Rejected (Từ chối)</option>
            <option value="Expired">Expired (Hết hạn)</option>
          </select>
        </div>
        <div className="f-item">
          <label>Tìm kiếm</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Số BG, Khách hàng, Dòng xe..." />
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
        onRowClick={(r) => openDetail(r.quoteNo)}
        rowKey={(r) => r.quoteNo}
      />
        </>
      )}

      {createOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setCreateOpen(false)}>
          <form className="modal" style={{ width: 'min(820px, 100%)' }} onSubmit={handleCreate}>
            <div className="modal-head">
              <h2>Lập Báo giá Đa dòng (Multi-line Quotation)</h2>
              <button type="button" className="btn xs gray" onClick={() => setCreateOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body">
              <div className="form-grid" style={{ marginBottom: 12 }}>
                <div><label>Khách hàng *</label><input required value={custName} onChange={(e) => setCustName(e.target.value)} /></div>
                <div><label>Số điện thoại</label><input value={phone} onChange={(e) => setPhone(e.target.value)} /></div>
                <div><label>Đại lý</label><input value={dealerCode} onChange={(e) => setDealerCode(e.target.value)} /></div>
                <div><label>TVBH</label><input value={consultant} onChange={(e) => setConsultant(e.target.value)} /></div>
              </div>

              <div className="section-h" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <span>Danh sách dòng xe / gói trang bị ({lines.length})</span>
                <button
                  type="button"
                  className="btn xs ghost"
                  onClick={() => setLines([...lines, { model: 'Creta 1.5 Cao Cấp', specCode: 'CRE-PRE', colorCode: 'Đen', quantity: 1, unitPrice: 740000000, discountAmount: 15000000, promoAmount: 0 }])}
                >
                  + Thêm dòng xe
                </button>
              </div>

              {lines.map((ln, idx) => (
                <div key={idx} className="filter-bar" style={{ padding: 10, marginBottom: 8 }}>
                  <div className="f-item" style={{ minWidth: 160 }}>
                    <label>Dòng xe *</label>
                    <input required value={ln.model} onChange={(e) => { const next = [...lines]; next[idx].model = e.target.value; setLines(next); }} />
                  </div>
                  <div className="f-item" style={{ maxWidth: 80 }}>
                    <label>SL</label>
                    <input type="number" min={1} value={ln.quantity} onChange={(e) => { const next = [...lines]; next[idx].quantity = Number(e.target.value); setLines(next); }} />
                  </div>
                  <div className="f-item">
                    <label>Đơn giá (đ)</label>
                    <input type="number" min={1000000} value={ln.unitPrice} onChange={(e) => { const next = [...lines]; next[idx].unitPrice = Number(e.target.value); setLines(next); }} />
                  </div>
                  <div className="f-item">
                    <label>Giảm giá (đ)</label>
                    <input type="number" min={0} value={ln.discountAmount} onChange={(e) => { const next = [...lines]; next[idx].discountAmount = Number(e.target.value); setLines(next); }} />
                  </div>
                  <div className="f-item">
                    <label>KM (đ)</label>
                    <input type="number" min={0} value={ln.promoAmount} onChange={(e) => { const next = [...lines]; next[idx].promoAmount = Number(e.target.value); setLines(next); }} />
                  </div>
                  {lines.length > 1 && (
                    <button type="button" className="btn xs danger" onClick={() => setLines(lines.filter((_, i) => i !== idx))}>
                      <Trash2 size={12} />
                    </button>
                  )}
                </div>
              ))}

              <div className="dl" style={{ marginTop: 10 }}>
                <div className="dl-item"><span className="k">Tổng niêm yết</span><span className="v">{fmtMoney(totalGross)}</span></div>
                <div className="dl-item"><span className="k">Tổng giảm + KM</span><span className="v">{fmtMoney(totalDisc)} ({discPct.toFixed(2)}%)</span></div>
                <div className="dl-item"><span className="k">Giá trị sau giảm</span><span className="v" style={{ color: 'var(--brand)' }}>{fmtMoney(totalNet)}</span></div>
              </div>

              {discPct > 10 && (
                <div className="flash err" style={{ marginBottom: 8 }}>
                  Cảnh báo Guard &gt;10%: Mức chiết khấu {discPct.toFixed(2)}% vượt hạn mức TVBH — bắt buộc Trình duyệt &amp; Phê duyệt!
                </div>
              )}

              <div><label>Ghi chú báo giá</label><input value={note} onChange={(e) => setNote(e.target.value)} /></div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Lưu Báo giá</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {detail && (
        <ModalBackdrop className="drawer-bg" onClose={() => setDetail(null)}>
          <div className="drawer">
            <div className="drawer-head">
              <h2>Chi tiết Báo giá — {detail.quoteNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setDetail(null)}>Đóng</button>
            </div>
            <div className="drawer-body">
              <div className="dl">
                <div className="dl-item"><span className="k">Khách hàng</span><span className="v">{detail.customerName}</span></div>
                <div className="dl-item"><span className="k">Trạng thái</span><span className="v"><StatusBadge status={detail.status} /></span></div>
                <div className="dl-item"><span className="k">Tỷ lệ CK</span><span className="v">{detail.discountPercent}% {detail.requiresApproval ? '(Cần duyệt >10%)' : ''}</span></div>
                <div className="dl-item"><span className="k">Tổng chào bán</span><span className="v">{fmtMoney(detail.totalPrice)}</span></div>
              </div>
              <div className="section-h">Chi tiết các dòng báo giá ({detail.items?.length || 0})</div>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Dòng xe</th>
                      <th className="right">SL</th>
                      <th className="right">Đơn giá</th>
                      <th className="right">Giảm + KM</th>
                      <th className="right">Thành tiền</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(detail.items || []).map((it: any) => (
                      <tr key={it.id}>
                        <td><strong>{it.model}</strong><div className="muted">{it.specCode} {it.colorCode}</div></td>
                        <td className="right tnum">{it.quantity}</td>
                        <td className="right tnum">{fmtMoney(it.unitPrice)}</td>
                        <td className="right tnum">{fmtMoney(it.discountAmount + it.promoAmount)}</td>
                        <td className="right tnum"><strong>{fmtMoney(it.lineTotal)}</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </ModalBackdrop>
      )}

      {rejectModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setRejectModal(null)}>
          <form className="modal" style={{ width: 'min(440px, 100%)' }} onSubmit={handleReject}>
            <div className="modal-head">
              <h2>Từ chối Chiết khấu — {rejectModal.quoteNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setRejectModal(null)}>Đóng</button>
            </div>
            <div className="modal-body">
              <label>Lý do từ chối *</label>
              <textarea required rows={3} value={rejectModal.reason} onChange={(e) => setRejectModal({ ...rejectModal, reason: e.target.value })} placeholder="Ví dụ: Giảm dưới giá sàn..." />
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setRejectModal(null)}>Hủy</button>
              <button type="submit" className="btn danger sm">Xác nhận Từ chối</button>
            </div>
          </form>
        </ModalBackdrop>
      )}

      {convertModal && (
        <ModalBackdrop className="modal-bg" onClose={() => setConvertModal(null)}>
          <form className="modal" style={{ width: 'min(460px, 100%)' }} onSubmit={handleConvert}>
            <div className="modal-head">
              <h2>Chốt Hợp đồng từ Báo giá — {convertModal.quoteNo}</h2>
              <button type="button" className="btn xs gray" onClick={() => setConvertModal(null)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              <div>
                <label>Số khung VIN giữ chỗ (tuỳ chọn)</label>
                <input value={convertModal.vin} onChange={(e) => setConvertModal({ ...convertModal, vin: e.target.value })} placeholder="KMH..." />
              </div>
              <div>
                <label>Kênh bán hàng</label>
                <select value={convertModal.channel} onChange={(e) => setConvertModal({ ...convertModal, channel: e.target.value })}>
                  <option value="Showroom">Showroom</option>
                  <option value="Website">Website</option>
                  <option value="TikTok">TikTok</option>
                  <option value="Shopee">Shopee</option>
                  <option value="B2B_Fleet">B2B_Fleet</option>
                </select>
              </div>
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setConvertModal(null)}>Hủy</button>
              <button type="submit" className="btn teal sm">Sinh HĐMB &amp; Đơn bán</button>
            </div>
          </form>
        </ModalBackdrop>
      )}
    </div>
  );
};
