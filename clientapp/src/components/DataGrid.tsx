import React from 'react';

export interface ColumnDef<T> {
  key: string;
  title: string;
  align?: 'left' | 'right';
  render: (row: T) => React.ReactNode;
}

interface DataGridProps<T> {
  rows: T[];
  columns: ColumnDef<T>[];
  page: number;
  pageSize: number;
  totalCount: number;
  onPageChange: (p: number) => void;
  onPageSizeChange: (s: number) => void;
  onRowClick?: (row: T) => void;
  rowKey: (row: T, idx: number) => string | number;
  emptyText?: string;
}

export function DataGrid<T>({
  rows,
  columns,
  page,
  pageSize,
  totalCount,
  onPageChange,
  onPageSizeChange,
  onRowClick,
  rowKey,
  emptyText = 'Không có dữ liệu phù hợp.',
}: DataGridProps<T>) {
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize));

  return (
    <div>
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              {columns.map((c) => (
                <th key={c.key} className={c.align === 'right' ? 'right' : ''}>
                  {c.title}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 ? (
              <tr>
                <td colSpan={columns.length} className="muted" style={{ textAlign: 'center', padding: 24 }}>
                  {emptyText}
                </td>
              </tr>
            ) : (
              rows.map((r, idx) => (
                <tr
                  key={rowKey(r, idx)}
                  className={onRowClick ? 'clickable' : ''}
                  onClick={() => onRowClick?.(r)}
                >
                  {columns.map((c) => (
                    <td key={c.key} className={c.align === 'right' ? 'right' : ''}>
                      {c.render(r)}
                    </td>
                  ))}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <div className="pagination-bar">
        <div className="row">
          <span>Hiển thị</span>
          <select
            aria-label="Số dòng mỗi trang"
            value={pageSize}
            onChange={(e) => onPageSizeChange(Number(e.target.value))}
          >
            <option value={15}>15 dòng</option>
            <option value={25}>25 dòng</option>
            <option value={50}>50 dòng</option>
          </select>
          <span>
            · Trang <strong>{page}</strong> / {totalPages} · Tổng <strong>{totalCount}</strong> bản ghi
          </span>
        </div>
        <div className="row">
          <button
            type="button"
            className="btn xs ghost"
            disabled={page <= 1}
            onClick={() => onPageChange(1)}
          >
            « Đầu
          </button>
          <button
            type="button"
            className="btn xs ghost"
            disabled={page <= 1}
            onClick={() => onPageChange(page - 1)}
          >
            ‹ Trước
          </button>
          <button
            type="button"
            className="btn xs ghost"
            disabled={page >= totalPages}
            onClick={() => onPageChange(page + 1)}
          >
            Sau ›
          </button>
          <button
            type="button"
            className="btn xs ghost"
            disabled={page >= totalPages}
            onClick={() => onPageChange(totalPages)}
          >
            Cuối »
          </button>
        </div>
      </div>
    </div>
  );
}
