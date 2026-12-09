import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { CheckCircle2, KeyRound, ShieldCheck, Truck, XCircle } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const VinAllocationPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const navigate = useNavigate();
  const [orders, setOrders] = useState<any[]>([]);
  const [vins, setVins] = useState<any[]>([]);
  const [pdiFilter, setPdiFilter] = useState('');
  const [vinSearch, setVinSearch] = useState('');
  const [selectedOrderCode, setSelectedOrderCode] = useState('');
  const [loading, setLoading] = useState(true);

  const loadData = async () => {
    setLoading(true);
    try {
      const [ordRes, vinRes] = await Promise.all([
        apiFetch<any>('/api/orders?page=1&pageSize=100', {}, () => openLogin()),
        apiFetch<any>('/api/v1/masters/vins?page=1&pageSize=100', {}, () => openLogin()),
      ]);
      const allOrd: any[] = (ordRes.items || []).filter(
        (o: any) => !['Cancelled', 'Closed', 'Returned'].includes(o.status)
      );
      setOrders(allOrd);
      const awaiting = allOrd.find((o) => !o.vin);
      if (!selectedOrderCode && awaiting) setSelectedOrderCode(awaiting.code);
      setVins(vinRes.items || []);
    } catch (e: any) {
      showFlash(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const awaitingVinOrders = orders.filter((o) => !o.vin);
  const readyVins = vins.filter((v) => v.unitStatus === 'Available' && v.pdiStatus === 'Passed');
  const pdiBlockedVins = vins.filter((v) => v.pdiStatus !== 'Passed');

  const filteredVins = vins.filter((v) => {
    if (pdiFilter && v.pdiStatus !== pdiFilter) return false;
    if (vinSearch.trim()) {
      const kw = vinSearch.trim().toLowerCase();
      return `${v.vin} ${v.modelName} ${v.colorName} ${v.warehouseName}`.toLowerCase().includes(kw);
    }
    return true;
  });

  useVinaPageExport({
    title: 'Phân bổ Số khung VIN & Kiểm định PDI',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Kho Số khung VIN và Kiểm định PDI',
      ['Số khung VIN', 'Số máy', 'Dòng xe', 'Màu sắc', 'Kho bãi', 'Năm SX', 'Trạng thái', 'PDI', 'Đơn giữ chỗ', 'Giá vốn'],
      filteredVins.map((v) => [v.vin, v.engineNo || '', v.modelName, v.colorName, v.warehouseName, v.manufactureYear || 2026, v.unitStatus, v.pdiStatus, v.reservedOrderCode || '', v.costPrice || 0]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH PHÂN BỔ SỐ KHUNG (VIN) & KIỂM ĐỊNH PDI',
      ['Số khung VIN', 'Dòng xe', 'Màu', 'Kho bãi', 'Trạng thái', 'PDI', 'Đơn giữ'],
      filteredVins.map((v) => [v.vin, v.modelName, v.colorName, v.warehouseName, v.unitStatus, v.pdiStatus, v.reservedOrderCode || '—']),
      () => openLogin()
    ),
  }, [filteredVins, openLogin]);

  const handleAssignVin = async (vinCode: string) => {
    if (!selectedOrderCode) {
      showFlash(false, 'Vui lòng chọn Đơn bán hàng cần phân bổ VIN ở bảng bên trên.');
      return;
    }
    try {
      await apiFetch(`/api/v1/orders/${encodeURIComponent(selectedOrderCode)}/assign-vin`, {
        method: 'POST',
        body: JSON.stringify({ vin: vinCode }),
      }, () => openLogin());
      showFlash(true, `Đã phân bổ VIN ${vinCode} cho đơn ${selectedOrderCode}`);
      setSelectedOrderCode('');
      await loadData();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  const handleTogglePdi = async (v: any, nextPdi: 'Passed' | 'Failed') => {
    try {
      await apiFetch(`/api/v1/masters/vins/${v.id}`, {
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
      }, () => openLogin());
      showFlash(true, `Đã cập nhật PDI cho VIN ${v.vin} → ${nextPdi}`);
      await loadData();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  return (
    <div>
      <div className="card">
        <div className="card-header">
          <div>
            <h2 className="card-title">B5 · Điều phối Phân bổ VIN &amp; Kiểm tra Chất lượng PDI</h2>
            <div className="muted">Ghép Số khung (VIN) đạt chuẩn PDI (Passed) vào Đơn bán hàng trước khi phát hành Lệnh Giao xe (DO)</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm ghost" onClick={() => void loadData()}>Làm mới</button>
            <button type="button" className="btn sm teal" onClick={() => navigate('/delivery-orders')}>
              <Truck size={14} /> Sang B6 · Lệnh Giao xe DO →
            </button>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Đơn hàng chờ gán VIN</span><span className="kpi-icon"><KeyRound size={16} /></span></div>
            <div className="kpi-val" style={{ color: awaitingVinOrders.length > 0 ? 'var(--warn)' : 'var(--ok)' }}>{awaitingVinOrders.length}</div>
            <div className="kpi-sub">Trên tổng {orders.length} đơn đang mở</div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">VIN Sẵn sàng &amp; Đạt PDI</span><span className="kpi-icon"><ShieldCheck size={16} /></span></div>
            <div className="kpi-val" style={{ color: 'var(--ok)' }}>{readyVins.length}</div>
            <div className="kpi-sub">UnitStatus = Available &amp; PDI = Passed</div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">VIN Chờ / Lỗi PDI</span><span className="kpi-icon"><XCircle size={16} /></span></div>
            <div className="kpi-val" style={{ color: pdiBlockedVins.length > 0 ? 'var(--err)' : 'var(--ok)' }}>{pdiBlockedVins.length}</div>
            <div className="kpi-sub">Bắt buộc Passed trước khi giao xe</div>
          </div>
        </div>
      </div>

      {loading && <div className="card muted">Đang tải dữ liệu phân bổ VIN &amp; PDI...</div>}

      {!loading && (
        <>
          <div className="card">
            <div className="card-header">
              <h3 className="card-title">1. Đơn bán hàng chờ Phân bổ VIN ({awaitingVinOrders.length})</h3>
              <div className="row">
                <span className="muted">Đơn đang chọn để gán:</span>
                <select value={selectedOrderCode} onChange={(e) => setSelectedOrderCode(e.target.value)} style={{ minWidth: 220 }}>
                  <option value="">-- Chọn đơn bán hàng --</option>
                  {orders.map((o) => (
                    <option key={o.code} value={o.code}>
                      {o.code} · {o.customerName} ({o.model}) {o.vin ? `[Đã có ${o.vin}]` : '[Chờ VIN]'}
                    </option>
                  ))}
                </select>
              </div>
            </div>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Mã Đơn</th>
                    <th>Khách hàng</th>
                    <th>Dòng xe / Đại lý</th>
                    <th className="right">Giá trị ròng</th>
                    <th className="right">Đã thu</th>
                    <th>VIN hiện tại</th>
                    <th>Trạng thái</th>
                    <th>Chọn gán</th>
                  </tr>
                </thead>
                <tbody>
                  {awaitingVinOrders.length === 0 && (
                    <tr><td colSpan={8} className="muted" style={{ padding: 14 }}>Tất cả đơn bán hàng đang mở đều đã được phân bổ VIN.</td></tr>
                  )}
                  {awaitingVinOrders.map((o) => (
                    <tr key={o.code} style={selectedOrderCode === o.code ? { background: 'var(--brand-soft)' } : undefined}>
                      <td className="mono"><strong>{o.code}</strong></td>
                      <td><strong>{o.customerName}</strong><div className="muted">{o.phone}</div></td>
                      <td>{o.model}<div className="muted">{o.dealerCode}</div></td>
                      <td className="right tnum">{fmtMoney(o.netPrice)}</td>
                      <td className="right tnum">{fmtMoney(o.paid)}</td>
                      <td className="mono">{o.vin || 'Chưa gán'}</td>
                      <td><StatusBadge status={o.status} /></td>
                      <td>
                        <button
                          type="button"
                          className={`btn xs ${selectedOrderCode === o.code ? 'primary' : 'ghost'}`}
                          onClick={() => setSelectedOrderCode(o.code)}
                        >
                          {selectedOrderCode === o.code ? 'Đang chọn ✓' : 'Chọn gán VIN'}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <h3 className="card-title">2. Kho Số khung (VIN) &amp; Cổng Kiểm định PDI</h3>
              <div className="row">
                <select value={pdiFilter} onChange={(e) => setPdiFilter(e.target.value)} style={{ width: 160 }}>
                  <option value="">Tất cả PDI</option>
                  <option value="Passed">Passed (Đạt PDI)</option>
                  <option value="Pending">Pending (Chờ KCS)</option>
                  <option value="Failed">Failed (Lỗi PDI)</option>
                </select>
                <input
                  value={vinSearch}
                  onChange={(e) => setVinSearch(e.target.value)}
                  placeholder="Tìm VIN, dòng xe, kho..."
                  style={{ width: 200 }}
                />
              </div>
            </div>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Số khung VIN</th>
                    <th>Dòng xe / Màu</th>
                    <th>Kho bãi</th>
                    <th>Trạng thái Kho</th>
                    <th>Kiểm định PDI</th>
                    <th>Ngày nhập kho</th>
                    <th>Thao tác Điều phối</th>
                  </tr>
                </thead>
                <tbody>
                  {filteredVins.map((v) => {
                    const canAssign = v.unitStatus === 'Available' && v.pdiStatus === 'Passed' && Boolean(selectedOrderCode);
                    return (
                      <tr key={v.id}>
                        <td className="mono"><strong>{v.vin}</strong><div className="muted">Máy: {v.engineNo || '—'}</div></td>
                        <td><strong>{v.modelName}</strong><div className="muted">{v.modelCode} · {v.colorName}</div></td>
                        <td>{v.warehouseName}</td>
                        <td><StatusBadge status={v.unitStatus} /></td>
                        <td>
                          <span className={`badge ${v.pdiStatus === 'Passed' ? 'success' : v.pdiStatus === 'Failed' ? 'danger' : 'warning'}`}>
                            {v.pdiStatus}
                          </span>
                        </td>
                        <td className="muted">{fmtDT(v.receivedAt)}</td>
                        <td>
                          <div className="row" style={{ gap: 5 }}>
                            {v.pdiStatus !== 'Passed' && (
                              <button type="button" className="btn xs success" onClick={() => void handleTogglePdi(v, 'Passed')}>
                                <CheckCircle2 size={12} /> Chốt Đạt PDI
                              </button>
                            )}
                            {v.pdiStatus === 'Passed' && v.unitStatus === 'Available' && (
                              <button type="button" className="btn xs warning" onClick={() => void handleTogglePdi(v, 'Failed')}>
                                Báo lỗi PDI
                              </button>
                            )}
                            <button
                              type="button"
                              className="btn xs primary"
                              disabled={!canAssign}
                              title={!selectedOrderCode ? 'Chọn đơn ở bảng 1 trước' : v.pdiStatus !== 'Passed' ? 'VIN phải đạt PDI mới được phân bổ' : ''}
                              onClick={() => void handleAssignVin(v.vin)}
                            >
                              Gán vào {selectedOrderCode || 'Đơn'}
                            </button>
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}
    </div>
  );
};
