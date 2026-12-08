import React, { useEffect, useState } from 'react';
import { Edit2, FileSpreadsheet, Plus, Printer, Trash2 } from 'lucide-react';
import { apiFetch, downloadBinary, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';

export type MasterResource = 'customers' | 'models' | 'dealers' | 'sales-reps' | 'price-rules' | 'vins';

interface FieldSpec {
  name: string;
  label: string;
  type?: 'text' | 'number' | 'select' | 'checkbox';
  options?: string[];
  required?: boolean;
  defaultValue?: any;
}

interface MasterConfig {
  title: string;
  subtitle: string;
  columns: ColumnDef<any>[];
  fields: FieldSpec[];
}

const CONFIGS: Record<MasterResource, MasterConfig> = {
  customers: {
    title: 'Danh mục Khách hàng B2C & Tổ chức B2B',
    subtitle: 'Hồ sơ khách hàng, MST, hạn mức tín dụng & phân hạng VIP/Fleet',
    columns: [
      { key: 'code', title: 'Mã KH', render: (r) => <span className="mono">{r.code}</span> },
      { key: 'fullName', title: 'Khách hàng / Doanh nghiệp', render: (r) => <><strong>{r.fullName}</strong><div className="muted">{r.customerType} · {r.companyName || r.province}</div></> },
      { key: 'phone', title: 'SĐT / Email', render: (r) => <>{r.phone}<div className="muted">{r.email || '—'}</div></> },
      { key: 'taxCode', title: 'MST / CCCD', render: (r) => <span className="mono">{r.taxCode || r.identityNo || '—'}</span> },
      { key: 'tier', title: 'Hạng KH', render: (r) => <span className="badge primary">{r.tier}</span> },
      { key: 'creditLimit', title: 'Hạn mức', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.creditLimit)}</span> },
      { key: 'currentDebt', title: 'Công nợ', align: 'right', render: (r) => <span className="tnum" style={{ color: r.currentDebt > 0 ? 'var(--warn)' : 'var(--ok)' }}>{fmtMoney(r.currentDebt)}</span> },
      { key: 'isActive', title: 'Trạng thái', render: (r) => <span className={`badge ${r.isActive ? 'success' : 'secondary'}`}>{r.isActive ? 'Hoạt động' : 'Khóa'}</span> },
    ],
    fields: [
      { name: 'code', label: 'Mã KH (để trống tự sinh)', defaultValue: '' },
      { name: 'customerType', label: 'Loại KH', type: 'select', options: ['Individual', 'Corporate', 'Fleet'], defaultValue: 'Individual' },
      { name: 'fullName', label: 'Họ tên / Tên công ty', required: true, defaultValue: '' },
      { name: 'phone', label: 'Số điện thoại', required: true, defaultValue: '' },
      { name: 'email', label: 'Email', defaultValue: '' },
      { name: 'taxCode', label: 'Mã số thuế', defaultValue: '' },
      { name: 'identityNo', label: 'CCCD / Hộ chiếu', defaultValue: '' },
      { name: 'province', label: 'Tỉnh / Thành phố', required: true, defaultValue: 'Hà Nội' },
      { name: 'address', label: 'Địa chỉ chi tiết', defaultValue: '' },
      { name: 'tier', label: 'Phân hạng', type: 'select', options: ['Standard', 'Silver', 'Gold', 'VIP', 'Fleet'], defaultValue: 'Standard' },
      { name: 'creditLimit', label: 'Hạn mức tín dụng (đ)', type: 'number', defaultValue: 0 },
      { name: 'currentDebt', label: 'Công nợ hiện tại (đ)', type: 'number', defaultValue: 0 },
      { name: 'isActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true },
    ],
  },
  models: {
    title: 'Danh mục Dòng xe & Phiên bản (MasterModels)',
    subtitle: 'Cấu hình Model, SpecCode, Giá niêm yết, Giá sàn tối thiểu, Giá vốn & VAT 8%/10%',
    columns: [
      { key: 'specCode', title: 'Mã Spec', render: (r) => <><span className="mono">{r.specCode}</span><div className="muted">{r.modelCode}</div></> },
      { key: 'modelName', title: 'Dòng xe & Phiên bản', render: (r) => <><strong>{r.modelName}</strong><div className="muted">{r.variantName}</div></> },
      { key: 'segment', title: 'Phân khúc / Động cơ', render: (r) => <><span className="badge secondary">{r.segment}</span> <span className="badge info">{r.fuelType}</span> <span className="muted">{r.transmission}</span></> },
      { key: 'baseListPrice', title: 'Giá niêm yết', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.baseListPrice)}</strong> },
      { key: 'floorPrice', title: 'Giá sàn', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.floorPrice)}</span> },
      { key: 'costPrice', title: 'Giá vốn', align: 'right', render: (r) => <span className="tnum muted">{fmtMoney(r.costPrice)}</span> },
      { key: 'vat', title: 'VAT / Lệ phí TB', align: 'right', render: (r) => `${r.defaultVatRate}% / ${r.registrationFeeRate}%` },
      { key: 'isActive', title: 'Trạng thái', render: (r) => <span className={`badge ${r.isActive ? 'success' : 'secondary'}`}>{r.isActive ? 'Đang bán' : 'Ngừng'}</span> },
    ],
    fields: [
      { name: 'modelCode', label: 'Mã Model', required: true, defaultValue: 'TUCSON' },
      { name: 'modelName', label: 'Tên dòng xe', required: true, defaultValue: '' },
      { name: 'specCode', label: 'Mã Phiên bản (SpecCode)', required: true, defaultValue: '' },
      { name: 'variantName', label: 'Mô tả phiên bản', required: true, defaultValue: '' },
      { name: 'segment', label: 'Phân khúc', type: 'select', options: ['SUV', 'Sedan', 'MPV', 'EV', 'Hatchback'], defaultValue: 'SUV' },
      { name: 'fuelType', label: 'Nhiên liệu', type: 'select', options: ['Gasoline', 'Hybrid', 'EV', 'Diesel'], defaultValue: 'Gasoline' },
      { name: 'transmission', label: 'Hộp số', defaultValue: '6AT' },
      { name: 'modelYear', label: 'Năm SX', type: 'number', defaultValue: 2026 },
      { name: 'baseListPrice', label: 'Giá niêm yết (đ)', type: 'number', required: true, defaultValue: 900000000 },
      { name: 'floorPrice', label: 'Giá sàn (đ)', type: 'number', required: true, defaultValue: 850000000 },
      { name: 'costPrice', label: 'Giá vốn (đ)', type: 'number', required: true, defaultValue: 740000000 },
      { name: 'defaultVatRate', label: 'Thuế VAT (%)', type: 'number', defaultValue: 10 },
      { name: 'registrationFeeRate', label: 'Lệ phí trước bạ (%)', type: 'number', defaultValue: 10 },
      { name: 'warrantyMonths', label: 'Bảo hành (tháng)', type: 'number', defaultValue: 60 },
      { name: 'isActive', label: 'Đang kinh doanh', type: 'checkbox', defaultValue: true },
    ],
  },
  dealers: {
    title: 'Hệ thống Đại lý, Showroom & Kênh Omnichannel (MasterDealers)',
    subtitle: 'Quản lý mã đại lý 3S/2S/Hub, khu vực, hạn mức công nợ & tỷ lệ cọc tối thiểu',
    columns: [
      { key: 'dealerCode', title: 'Mã ĐL', render: (r) => <span className="mono">{r.dealerCode}</span> },
      { key: 'dealerName', title: 'Tên Đại lý / Kênh', render: (r) => <><strong>{r.dealerName}</strong><div className="muted">{r.address || '—'}</div></> },
      { key: 'channel', title: 'Kênh / Chuẩn', render: (r) => <><span className="badge primary">{r.channelType}</span> <span className="badge secondary">{r.tier}</span></> },
      { key: 'region', title: 'Khu vực', render: (r) => r.region },
      { key: 'manager', title: 'Giám đốc ĐL / Hotline', render: (r) => <>{r.managerName || '—'}<div className="muted">{r.hotline || '—'}</div></> },
      { key: 'creditLimit', title: 'Hạn mức TD', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.creditLimit)}</span> },
      { key: 'receivable', title: 'Công nợ hiện tại', align: 'right', render: (r) => <span className="tnum" style={{ color: r.currentReceivable > r.creditLimit * 0.8 ? 'var(--err)' : 'var(--text)' }}>{fmtMoney(r.currentReceivable)}</span> },
      { key: 'status', title: 'Tín dụng', render: (r) => <span className={`badge ${r.isCreditBlocked ? 'danger' : 'success'}`}>{r.isCreditBlocked ? 'Khóa TD' : 'Bình thường'}</span> },
    ],
    fields: [
      { name: 'dealerCode', label: 'Mã Đại lý', required: true, defaultValue: '' },
      { name: 'dealerName', label: 'Tên Đại lý / Kênh', required: true, defaultValue: '' },
      { name: 'channelType', label: 'Kênh bán', type: 'select', options: ['Showroom', 'Website', 'Marketplace', 'B2B_Fleet'], defaultValue: 'Showroom' },
      { name: 'region', label: 'Khu vực', type: 'select', options: ['North', 'Central', 'South'], defaultValue: 'North' },
      { name: 'tier', label: 'Chuẩn ĐL', type: 'select', options: ['3S', '2S', '1S', 'Hub'], defaultValue: '3S' },
      { name: 'taxCode', label: 'Mã số thuế', defaultValue: '' },
      { name: 'hotline', label: 'Hotline', defaultValue: '' },
      { name: 'managerName', label: 'Quản lý', defaultValue: '' },
      { name: 'address', label: 'Địa chỉ', defaultValue: '' },
      { name: 'creditLimit', label: 'Hạn mức tín dụng (đ)', type: 'number', defaultValue: 15000000000 },
      { name: 'currentReceivable', label: 'Công nợ hiện tại (đ)', type: 'number', defaultValue: 0 },
      { name: 'minDepositPercent', label: '% Cọc tối thiểu', type: 'number', defaultValue: 10 },
      { name: 'isCreditBlocked', label: 'Khóa tín dụng', type: 'checkbox', defaultValue: false },
      { name: 'isActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true },
    ],
  },
  'sales-reps': {
    title: 'Đội ngũ Tư vấn Bán hàng & Bậc Hoa hồng (MasterSalesReps)',
    subtitle: 'Quản lý TVBH, chỉ tiêu doanh số tháng, bậc hoa hồng & hạn mức chiết khấu tối đa',
    columns: [
      { key: 'staffCode', title: 'Mã NV', render: (r) => <span className="mono">{r.staffCode}</span> },
      { key: 'fullName', title: 'Họ tên TVBH', render: (r) => <><strong>{r.fullName}</strong><div className="muted">{r.email} · {r.phone}</div></> },
      { key: 'dealerCode', title: 'Đại lý / Chức danh', render: (r) => <><span className="mono">{r.dealerCode}</span> · {r.title}</> },
      { key: 'tier', title: 'Bậc Hoa hồng', render: (r) => <span className="badge info">{r.commissionTier}</span> },
      { key: 'rates', title: 'HH Cơ bản / Thưởng', align: 'right', render: (r) => `${r.baseCommissionRate}% + ${r.acceleratorBonusRate}%` },
      { key: 'quota', title: 'Chỉ tiêu tháng', align: 'right', render: (r) => <>{r.monthlyUnitQuota} xe<div className="muted">{fmtMoney(r.monthlyRevenueQuota)}</div></> },
      { key: 'maxDisc', title: 'Max CK %', align: 'right', render: (r) => <strong>{r.maxDiscountPercent}%</strong> },
      { key: 'isActive', title: 'Trạng thái', render: (r) => <span className={`badge ${r.isActive ? 'success' : 'secondary'}`}>{r.isActive ? 'Hoạt động' : 'Nghỉ'}</span> },
    ],
    fields: [
      { name: 'staffCode', label: 'Mã Nhân viên', required: true, defaultValue: '' },
      { name: 'fullName', label: 'Họ tên TVBH', required: true, defaultValue: '' },
      { name: 'email', label: 'Email SSO', required: true, defaultValue: '' },
      { name: 'phone', label: 'SĐT', required: true, defaultValue: '' },
      { name: 'dealerCode', label: 'Mã Đại lý', required: true, defaultValue: 'VN001' },
      { name: 'title', label: 'Chức danh', type: 'select', options: ['TVBH', 'TeamLead', 'SalesManager', 'B2B_AM'], defaultValue: 'TVBH' },
      { name: 'commissionTier', label: 'Bậc hoa hồng', type: 'select', options: ['Tier1_Standard', 'Tier2_Senior', 'Tier3_Elite'], defaultValue: 'Tier1_Standard' },
      { name: 'baseCommissionRate', label: 'Tỷ lệ HH cơ bản (%)', type: 'number', defaultValue: 1.2 },
      { name: 'acceleratorBonusRate', label: 'Thưởng vượt KPI (%)', type: 'number', defaultValue: 0.5 },
      { name: 'monthlyUnitQuota', label: 'Chỉ tiêu xe/tháng', type: 'number', defaultValue: 6 },
      { name: 'monthlyRevenueQuota', label: 'Chỉ tiêu doanh thu/tháng', type: 'number', defaultValue: 5000000000 },
      { name: 'maxDiscountPercent', label: 'Trần chiết khấu (%)', type: 'number', defaultValue: 5 },
      { name: 'isActive', label: 'Đang công tác', type: 'checkbox', defaultValue: true },
    ],
  },
  'price-rules': {
    title: 'Bảng giá & Quy tắc Phê duyệt Chiết khấu (MasterPriceRules)',
    subtitle: 'Thiết lập giá bán lẻ, giá bán buôn đại lý & ngưỡng chiết khấu TVBH / Trưởng phòng (>10% lên Giám đốc)',
    columns: [
      { key: 'ruleCode', title: 'Mã Quy tắc', render: (r) => <span className="mono">{r.ruleCode}</span> },
      { key: 'ruleName', title: 'Tên Bảng giá / Quy tắc', render: (r) => <><strong>{r.ruleName}</strong><div className="muted">{r.modelCode} · {r.channelType}</div></> },
      { key: 'policyCode', title: 'Chính sách', render: (r) => <span className="badge primary">{r.policyCode}</span> },
      { key: 'retail', title: 'Giá bán lẻ', align: 'right', render: (r) => <strong className="tnum">{fmtMoney(r.retailListPrice)}</strong> },
      { key: 'wholesale', title: 'Giá bán buôn', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.wholesalePrice)}</span> },
      { key: 'limits', title: 'Max TVBH / TP', align: 'right', render: (r) => `${r.maxRepDiscountPercent}% / ${r.maxManagerDiscountPercent}%` },
      { key: 'deposit', title: 'Cọc tối thiểu', align: 'right', render: (r) => `${r.minDepositPercent}%` },
      { key: 'isActive', title: 'Trạng thái', render: (r) => <span className={`badge ${r.isActive ? 'success' : 'secondary'}`}>{r.isActive ? 'Hiệu lực' : 'Hết'}</span> },
    ],
    fields: [
      { name: 'ruleCode', label: 'Mã Quy tắc', required: true, defaultValue: '' },
      { name: 'ruleName', label: 'Tên Bảng giá', required: true, defaultValue: '' },
      { name: 'policyCode', label: 'Chính sách', type: 'select', options: ['STANDARD', 'CSC', 'FLEET', 'OMNI-B2C'], defaultValue: 'STANDARD' },
      { name: 'modelCode', label: 'Mã Model', required: true, defaultValue: 'TUCSON' },
      { name: 'channelType', label: 'Kênh áp dụng', type: 'select', options: ['Showroom', 'Website', 'Marketplace', 'B2B_Fleet'], defaultValue: 'Showroom' },
      { name: 'retailListPrice', label: 'Giá bán lẻ (đ)', type: 'number', required: true, defaultValue: 939000000 },
      { name: 'wholesalePrice', label: 'Giá bán buôn (đ)', type: 'number', required: true, defaultValue: 855000000 },
      { name: 'maxRepDiscountPercent', label: 'Max CK TVBH (%)', type: 'number', defaultValue: 5 },
      { name: 'maxManagerDiscountPercent', label: 'Max CK Trưởng phòng (%)', type: 'number', defaultValue: 10 },
      { name: 'minDepositPercent', label: '% Cọc tối thiểu', type: 'number', defaultValue: 10 },
      { name: 'isActive', label: 'Đang hiệu lực', type: 'checkbox', defaultValue: true },
    ],
  },
  vins: {
    title: 'Kho Số khung (VIN) & Tình trạng PDI (MasterVinUnits)',
    subtitle: 'Quản lý tồn kho xe thực tế theo số khung VIN, trạng thái giữ chỗ, PDI & kho bãi',
    columns: [
      { key: 'vin', title: 'Số khung VIN', render: (r) => <><span className="mono">{r.vin}</span><div className="muted">Máy: {r.engineNo || '—'}</div></> },
      { key: 'model', title: 'Dòng xe / Màu', render: (r) => <><strong>{r.modelName}</strong><div className="muted">{r.modelCode} · {r.colorName}</div></> },
      { key: 'warehouse', title: 'Kho bãi / Năm SX', render: (r) => <>{r.warehouseName}<div className="muted">SX {r.manufactureYear}</div></> },
      { key: 'unitStatus', title: 'Trạng thái Kho', render: (r) => <StatusBadge status={r.unitStatus} /> },
      { key: 'pdiStatus', title: 'Kiểm định PDI', render: (r) => <StatusBadge status={r.pdiStatus} /> },
      { key: 'reserved', title: 'Đơn đang giữ', render: (r) => <span className="mono">{r.reservedOrderCode || '—'}</span> },
      { key: 'costPrice', title: 'Giá vốn', align: 'right', render: (r) => <span className="tnum">{fmtMoney(r.costPrice)}</span> },
    ],
    fields: [
      { name: 'vin', label: 'Số khung VIN (17 ký tự)', required: true, defaultValue: '' },
      { name: 'engineNo', label: 'Số máy', defaultValue: '' },
      { name: 'modelCode', label: 'Mã Model', required: true, defaultValue: 'SANTAFE' },
      { name: 'modelName', label: 'Tên dòng xe', required: true, defaultValue: 'Santa Fe 2.5 HTRAC' },
      { name: 'colorName', label: 'Màu ngoại thất', required: true, defaultValue: 'Trắng Ngọc Trai' },
      { name: 'warehouseName', label: 'Kho bãi', required: true, defaultValue: 'Kho Trung tâm HN' },
      { name: 'manufactureYear', label: 'Năm sản xuất', type: 'number', defaultValue: 2026 },
      { name: 'unitStatus', label: 'Trạng thái kho', type: 'select', options: ['Available', 'Reserved', 'InDelivery', 'Sold'], defaultValue: 'Available' },
      { name: 'pdiStatus', label: 'Kiểm định PDI', type: 'select', options: ['Passed', 'Pending', 'Failed'], defaultValue: 'Passed' },
      { name: 'costPrice', label: 'Giá vốn (đ)', type: 'number', defaultValue: 1110000000 },
      { name: 'isActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true },
    ],
  },
};

export const MasterDataPage: React.FC<{ resource: MasterResource }> = ({ resource }) => {
  const cfg = CONFIGS[resource];
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [q, setQ] = useState('');

  const [modalOpen, setModalOpen] = useState(false);
  const [editId, setEditId] = useState<number | null>(null);
  const [form, setForm] = useState<Record<string, any>>({});

  const load = async (pg = page, sz = pageSize, query = q) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (query.trim()) qs.set('q', query.trim());
      const r = await apiFetch<any>(`/api/v1/masters/${resource}?${qs}`, {}, () => openLogin());
      setRows(r.items || []);
      setTotalCount(r.totalCount || 0);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  useEffect(() => {
    setPage(1);
    setQ('');
    void load(1, pageSize, '');
  }, [resource]);

  useEffect(() => {
    void load(page, pageSize, q);
  }, [page, pageSize]);

  const openCreate = () => {
    const init: Record<string, any> = {};
    cfg.fields.forEach((f) => { init[f.name] = f.defaultValue; });
    setForm(init);
    setEditId(null);
    setModalOpen(true);
  };

  const openEdit = (row: any) => {
    const init: Record<string, any> = {};
    cfg.fields.forEach((f) => { init[f.name] = row[f.name] ?? f.defaultValue; });
    setForm(init);
    setEditId(row.id);
    setModalOpen(true);
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const payload: Record<string, any> = { ...form };
      cfg.fields.forEach((f) => {
        if (f.type === 'number') payload[f.name] = Number(payload[f.name] || 0);
        if (f.type === 'checkbox') payload[f.name] = Boolean(payload[f.name]);
      });
      if (editId !== null) {
        await apiFetch(`/api/v1/masters/${resource}/${editId}`, { method: 'PUT', body: JSON.stringify(payload) }, () => openLogin());
        showFlash(true, 'Đã cập nhật bản ghi Master thành công');
      } else {
        await apiFetch(`/api/v1/masters/${resource}`, { method: 'POST', body: JSON.stringify(payload) }, () => openLogin());
        showFlash(true, 'Đã thêm mới bản ghi Master thành công');
      }
      setModalOpen(false);
      await load(page, pageSize, q);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const handleDelete = async (row: any) => {
    if (!window.confirm('Xác nhận xóa bản ghi danh mục này?')) return;
    try {
      await apiFetch(`/api/v1/masters/${resource}/${row.id}`, { method: 'DELETE' }, () => openLogin());
      showFlash(true, 'Đã xóa bản ghi Master');
      await load(page, pageSize, q);
    } catch (err: any) {
      showFlash(false, err.message);
    }
  };

  const columns: ColumnDef<any>[] = [
    ...cfg.columns,
    {
      key: '_actions',
      title: 'Thao tác',
      render: (r) => (
        <div className="row" style={{ gap: 5 }}>
          <button type="button" className="btn xs ghost" onClick={() => openEdit(r)} title="Sửa"><Edit2 size={12} /></button>
          <button type="button" className="btn xs danger" onClick={() => handleDelete(r)} title="Xóa"><Trash2 size={12} /></button>
        </div>
      ),
    },
  ];

  const expQs = q.trim() ? `?q=${encodeURIComponent(q.trim())}` : '';

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">{cfg.title}</h2>
          <div className="muted">{cfg.subtitle}</div>
        </div>
        <div className="row">
          <button
            type="button"
            className="btn sm teal"
            onClick={() => downloadBinary(`/api/v1/masters/${resource}/export.xlsx${expQs}`, `minisales-master-${resource}.xlsx`, () => openLogin())}
          >
            <FileSpreadsheet size={14} /> Xuất Excel (.xlsx)
          </button>
          <button
            type="button"
            className="btn sm ghost"
            onClick={() => downloadBinary(`/api/v1/masters/${resource}/export.pdf${expQs}`, `minisales-master-${resource}.pdf`, () => openLogin())}
          >
            <Printer size={14} /> In / Tải PDF
          </button>
          <button type="button" className="btn sm" onClick={openCreate}>
            <Plus size={14} /> Thêm mới
          </button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Tìm kiếm danh mục</label>
          <input value={q} onChange={(e) => setQ(e.target.value)} placeholder="Nhập mã, tên, số điện thoại..." />
        </div>
        <button type="button" className="btn sm" onClick={() => { setPage(1); void load(1, pageSize, q); }}>Tìm kiếm</button>
      </div>

      <DataGrid
        rows={rows}
        columns={columns}
        page={page}
        pageSize={pageSize}
        totalCount={totalCount}
        onPageChange={setPage}
        onPageSizeChange={(s) => { setPageSize(s); setPage(1); }}
        rowKey={(r) => r.id}
      />

      {modalOpen && (
        <div className="modal-bg" onClick={(e) => { if (e.target === e.currentTarget) setModalOpen(false); }}>
          <form className="modal" style={{ width: 'min(760px, 100%)' }} onSubmit={handleSave}>
            <div className="modal-head">
              <h2>{editId !== null ? 'Chỉnh sửa Danh mục' : 'Thêm mới Danh mục'}</h2>
              <button type="button" className="btn xs gray" onClick={() => setModalOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body form-grid">
              {cfg.fields.map((f) => (
                <div key={f.name}>
                  <label>{f.label}{f.required ? ' *' : ''}</label>
                  {f.type === 'select' ? (
                    <select value={form[f.name] ?? ''} onChange={(e) => setForm({ ...form, [f.name]: e.target.value })}>
                      {(f.options || []).map((opt) => (
                        <option key={opt} value={opt}>{opt}</option>
                      ))}
                    </select>
                  ) : f.type === 'checkbox' ? (
                    <label style={{ display: 'flex', alignItems: 'center', gap: 8, marginTop: 6 }}>
                      <input
                        type="checkbox"
                        checked={Boolean(form[f.name])}
                        onChange={(e) => setForm({ ...form, [f.name]: e.target.checked })}
                      />
                      <span>Kích hoạt</span>
                    </label>
                  ) : (
                    <input
                      type={f.type === 'number' ? 'number' : 'text'}
                      step={f.type === 'number' ? 'any' : undefined}
                      required={f.required}
                      value={form[f.name] ?? ''}
                      onChange={(e) => setForm({ ...form, [f.name]: e.target.value })}
                    />
                  )}
                </div>
              ))}
            </div>
            <div className="modal-foot">
              <button type="button" className="btn ghost sm" onClick={() => setModalOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Lưu dữ liệu</button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
};
