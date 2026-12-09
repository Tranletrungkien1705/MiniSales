import React, { useEffect, useState } from 'react';
import { apiFetch, exportCurrentTable, fmtDT } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { DataGrid, ColumnDef } from '../components/DataGrid';
import { StatusBadge } from '../components/StatusBadge';
import { useVinaPageExport } from '../vinacore-ui/index.js';

export const AuditLogsPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [rows, setRows] = useState<any[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(25);
  const [entityType, setEntityType] = useState('');
  const [entityCode, setEntityCode] = useState('');

  const load = async (pg = page, sz = pageSize) => {
    try {
      const qs = new URLSearchParams({ page: String(pg), pageSize: String(sz) });
      if (entityType) qs.set('entityType', entityType);
      if (entityCode.trim()) qs.set('entityCode', entityCode.trim());
      const r = await apiFetch<any>(`/api/v1/audit-logs?${qs}`, {}, () => openLogin());
      setRows(r.items || []);
      setTotalCount(r.totalCount || 0);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  useEffect(() => {
    void load(page, pageSize);
  }, [page, pageSize, entityType]);

  useVinaPageExport({
    title: 'Nhật ký Kiểm toán Chuyển trạng thái',
    onExportExcel: () => exportCurrentTable(
      'xlsx',
      'Nhật ký Kiểm toán Hệ thống',
      ['Thời gian', 'Đối tượng', 'Mã chứng từ', 'Hành động', 'Từ trạng thái', 'Sang trạng thái', 'Người thực hiện', 'Chi tiết'],
      rows.map((r) => [fmtDT(r.createdAt), r.entityType, r.entityCode, r.action, r.fromStatus || '', r.toStatus || '', r.actor, r.detail || '']),
      () => openLogin()
    ),
    onExportPdf: () => exportCurrentTable(
      'pdf',
      'NHẬT KÝ KIỂM TOÁN HỆ THỐNG (AUDIT LOGS)',
      ['Thời gian', 'Đối tượng / Mã', 'Hành động', 'Từ -> Sang', 'Người thực hiện', 'Chi tiết'],
      rows.map((r) => [fmtDT(r.createdAt), `${r.entityType} · ${r.entityCode}`, r.action, `${r.fromStatus || '—'} → ${r.toStatus || '—'}`, r.actor, r.detail || '']),
      () => openLogin()
    ),
  }, [rows, openLogin]);

  const cols: ColumnDef<any>[] = [
    { key: 'createdAt', title: 'Thời gian', render: (r) => <span className="muted">{fmtDT(r.createdAt)}</span> },
    { key: 'entityType', title: 'Đối tượng', render: (r) => <span className="badge primary">{r.entityType}</span> },
    { key: 'entityCode', title: 'Mã chứng từ', render: (r) => <span className="mono">{r.entityCode}</span> },
    { key: 'action', title: 'Hành động', render: (r) => <strong>{r.action}</strong> },
    { key: 'fromStatus', title: 'Từ trạng thái', render: (r) => r.fromStatus ? <StatusBadge status={r.fromStatus} /> : '—' },
    { key: 'toStatus', title: 'Sang trạng thái', render: (r) => r.toStatus ? <StatusBadge status={r.toStatus} /> : '—' },
    { key: 'actor', title: 'Người thực hiện', render: (r) => r.actor },
    { key: 'detail', title: 'Chi tiết nghiệp vụ', render: (r) => <span className="muted">{r.detail}</span> },
  ];

  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Nhật ký Kiểm toán Chuyển trạng thái (Audit History)</h2>
          <div className="muted">Ghi nhận mọi thay đổi trạng thái Lead-to-Cash, Phê duyệt CK &gt;10%, VIN, DO &amp; Master Data</div>
        </div>
      </div>

      <div className="filter-bar">
        <div className="f-item">
          <label>Loại chứng từ</label>
          <select value={entityType} onChange={(e) => { setPage(1); setEntityType(e.target.value); }}>
            <option value="">Tất cả</option>
            <option value="SalesLead">SalesLead</option>
            <option value="Quotation">Quotation</option>
            <option value="SalesContract">SalesContract</option>
            <option value="SalesOrder">SalesOrder</option>
            <option value="DeliveryOrder">DeliveryOrder</option>
            <option value="DealerOrder">DealerOrder</option>
            <option value="SalesInvoice">SalesInvoice</option>
          </select>
        </div>
        <div className="f-item">
          <label>Mã chứng từ</label>
          <input value={entityCode} onChange={(e) => setEntityCode(e.target.value)} placeholder="SO..., BG..., DO..." />
        </div>
        <button type="button" className="btn sm" onClick={() => { setPage(1); void load(1, pageSize); }}>Tìm kiếm</button>
      </div>

      <DataGrid
        rows={rows}
        columns={cols}
        page={page}
        pageSize={pageSize}
        totalCount={totalCount}
        onPageChange={setPage}
        onPageSizeChange={(s) => { setPageSize(s); setPage(1); }}
        rowKey={(r) => r.id}
      />
    </div>
  );
};
