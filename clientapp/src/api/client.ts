export interface ApiError extends Error {
  status?: number;
}

export async function apiFetch<T = any>(
  url: string,
  options: RequestInit = {},
  onUnauthorized?: () => void
): Promise<T> {
  const headers: Record<string, string> = {
    ...(options.headers as Record<string, string> | undefined),
  };
  if (options.body && !headers['Content-Type']) {
    headers['Content-Type'] = 'application/json';
  }
  const res = await fetch(url, {
    ...options,
    credentials: 'same-origin',
    headers,
  });

  if (res.status === 401) {
    onUnauthorized?.();
    const err: ApiError = new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');
    err.status = 401;
    throw err;
  }

  const text = await res.text();
  let data: any = null;
  try {
    data = text ? JSON.parse(text) : null;
  } catch {
    data = text;
  }

  if (!res.ok) {
    const err: ApiError = new Error(data?.error || data?.message || `Lỗi HTTP ${res.status}`);
    err.status = res.status;
    throw err;
  }

  return data as T;
}

export async function downloadBinary(
  url: string,
  fallbackName: string,
  onUnauthorized?: () => void
): Promise<void> {
  const res = await fetch(url, { credentials: 'same-origin' });
  if (res.status === 401) {
    onUnauthorized?.();
    throw new Error('Vui lòng đăng nhập để xuất file.');
  }
  if (!res.ok) {
    const errData = await res.json().catch(() => null);
    throw new Error(errData?.error || `Lỗi xuất file (${res.status})`);
  }
  const blob = await res.blob();
  const disp = res.headers.get('Content-Disposition') || '';
  const m = disp.match(/filename="?([^";]+)"?/i);
  const fileName = m ? m[1] : fallbackName;
  const href = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = href;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(href);
}

export const fmtMoney = (n?: number | null) =>
  Number(n || 0).toLocaleString('vi-VN') + ' đ';

export const fmtM = (n?: number | null) =>
  (Number(n || 0) / 1e6).toLocaleString('vi-VN', { maximumFractionDigits: 1 }) + ' tr';

export const fmtDate = (s?: string | null) =>
  s ? new Date(s).toLocaleDateString('vi-VN') : '—';

export const fmtDT = (s?: string | null) =>
  s ? new Date(s).toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }) : '—';
