import React, { useEffect, useState } from 'react';
import { BellRing, CheckCircle2, Play } from 'lucide-react';
import { apiFetch, exportCurrentTable, fmtDT } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const SlaAlertsPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [openCount, setOpenCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [status, setStatus] = useState('');

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (status) qs.set('status', status);
      const r = await apiFetch<any>(`/api/v1/sla-alerts?${qs}`, {}, () => openLogin());
      setRows(r.items || []);
      setTotalCount(r.totalCount || 0);
      setOpenCount(r.openCount || 0);
    } catch (e: any) { showFlash(false, e.message); }
  };

  useEffect(() => { void load(page, pageSize); }, [page, pageSize, status]);

  useVinaPageExport({
    title: 'Trung tâm Cảnh báo SLA Tự động',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Trung tâm Cảnh báo SLA Tự động',
      ['Mã cảnh báo', 'Quy tắc', 'Mức độ', 'Loại chứng từ', 'Mã chứng từ', 'Tiêu đề', 'Nội dung', 'Phụ trách', 'Trạng thái', 'Thời điểm'],
      rows.map((r) => [r.alertCode, r.ruleId, r.severity, r.entityType, r.entityCode, r.title, r.message, r.assignedTo || '', r.status, fmtDT(r.createdAt)]),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'DANH SÁCH CẢNH BÁO SLA TỰ ĐỘNG',
      ['Mã SLA', 'Mức độ', 'Chứng từ', 'Nội dung cảnh báo', 'Phụ trách', 'Trạng thái'],
      rows.map((r) => [r.alertCode, r.severity, `${r.entityType} · ${r.entityCode}`, r.title, r.assignedTo || '—', r.status]),
      () => openLogin()
    ),
  }, [rows, openLogin]);

  const runSweep = async () => {
    try {
      const r = await apiFetch<any>('/api/v1/sla-alerts/sweep', { method: 'POST' }, () => openLogin());
      showFlash(true, `Quét SLA xong: +${r.createdAlerts} cảnh báo mới, ${r.expiredQuotes} báo giá hết hạn, ${r.releasedVins} VIN nhả kho.`);
      await load(1, pageSize);
    } catch (e: any) { showFlash(false, e.message); }
  };

  const resolve = async (alertCode: string) => {
    try {
      await apiFetch(`/api/v1/sla-alerts/${encodeURIComponent(alertCode)}/resolve`, { method: 'POST' }, () => openLogin());
      showFlash(true, `Đã xử lý cảnh báo ${alertCode}`);
      await load(page, pageSize);
    } catch (e: any) { showFlash(false, e.message); }
  };

  const cols: ColumnDef<any>[] = [
    { key: 'alertCode', title: 'Mã Cảnh báo', render: (r) => <><span className="mono">{r.alertCode}</span><div className="muted">{r.ruleId}</div></> },
    { key: 'severity', title: 'Mức độ', render: (r) => <span className={`badge ${r.severity === 'High' ? 'danger' : 'warning'}`}>{r.severity}</span> },
    { key: 'entity', title: 'Chứng từ', render: (r) => <><span className="badge secondary">{r.entityType}</span> <span className="mono">{r.entityCode}</span></> },
    { key: 'title', title: 'Nội dung cảnh báo SLA', render: (r) => <><strong>{r.title}</strong><div className="muted">{r.message}</div></> },
    { key: 'assignedTo', title: 'Phụ trách', render: (r) => r.assignedTo || '—' },
    { key: 'status', title: 'Trạng thái', render: (r) => <StatusBadge status={r.status} /> },
    { key: 'createdAt', title: 'Thời điểm', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
    {
      key: 'actions', title: 'Thao tác', render: (r) => (
        r.status !== 'Resolved'
          ? <button type="button" className="btn xs success" onClick={() => resolve(r.alertCode)}><CheckCircle2 size={12} /> Xong</button>
          : <span className="muted">Đã đóng</span>
      ),
    },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title"><BellRing size={16} style={{ verticalAlign: 'text-bottom' }} /> Trung tâm Tự động hóa SLA Engine ({openCount} cảnh báo mở)</h2>
          <div className="muted">AUTO-01 (Hết hạn báo giá), AUTO-02 (Nhả VIN quá 72h chưa cọc), AUTO-03 (Lead 15p), AUTO-08 (Đã giao chưa xuất HĐĐT)</div>
        </div>
        <div className="row">
          <button type="button" className="btn sm warning" onClick={runSweep}><Play size={14} /> Quét SLA Tự động</button>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Trạng thái SLA</label>
          <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="Open">Open (Đang mở)</option>
            <option value="Acknowledged">Acknowledged (Đã tiếp nhận)</option>
            <option value="Resolved">Resolved (Đã xử lý)</option>
          </select>
        </div>
      </div>

      <DataGrid rows={rows} columns={cols} page={page} pageSize={pageSize} totalCount={totalCount} onPageChange={setPage} onPageSizeChange={(s) => { setPageSize(s); setPage(1); }} rowKey={(r) => r.alertCode} />
    </div>
  );
};
