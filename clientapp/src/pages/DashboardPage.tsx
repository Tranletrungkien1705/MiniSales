import React, { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { apiFetch, downloadBinary, fmtDT, fmtM, fmtMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';
import { VinaScene } from '../scene/VinaScene.jsx';
import { VinaWorkflowMap, useVinaPageExport } from '../vinacore-ui/index.js';

const loadScene = () => import('../scene/racetrack.js');

/** Mỗi mảng tự tải: hỏng mảng nào báo ở mảng đó. */
function useFeed(url: string) {
  const { openLogin } = useAuth();
  const [feed, setFeed] = useState<{ data: any; error: string }>({ data: null, error: '' });
  const reload = useCallback(() => {
    setFeed((f) => ({ ...f, error: '' }));
    apiFetch(url, {}, () => openLogin()).then((data) => setFeed({ data, error: '' })).catch((e: Error) => setFeed((f) => ({ ...f, error: e.message })));
  }, [url, openLogin]);
  useEffect(() => { reload(); }, [reload]);
  return { ...feed, reload };
}
const Retry: React.FC<{ feed: { error: string; reload: () => void } }> = ({ feed }) =>
  feed.error ? <p className="dn-err" role="alert">Chưa tải được: {feed.error} <button type="button" onClick={feed.reload}>Thử lại</button></p> : null;
const Num: React.FC<{ v: any }> = ({ v }) => (v == null ? <i className="dn-wait" aria-label="Đang tải" /> : <>{v}</>);

export const DashboardPage: React.FC = () => {
  const { openLogin } = useAuth();
  const navigate = useNavigate();
  const main = useFeed('/api/stats');
  const recent = useFeed('/api/orders?page=1&pageSize=6');
  const stats = main.data;

  useVinaPageExport({
    title: 'Tổng quan bán hàng',
    onExportExcel: () => downloadBinary('/api/v1/export/sales.xlsx', 'minisales-bao-cao-ban-hang.xlsx', () => openLogin()),
    onExportPdf: () => downloadBinary('/api/v1/export/sales.pdf', 'minisales-bao-cao-ban-hang.pdf', () => openLogin()),
  }, [openLogin]);

  const field = useMemo(() => [
    { label: 'Khách đang theo', unit: 'khách', to: '/leads', type: 'hatch', color: '#e7e2d8', count: stats?.leadsActive },
    { label: 'Hợp đồng chờ chốt', unit: 'hợp đồng', to: '/contracts', type: 'sedan', color: '#1d4c96', count: stats?.contractsPending },
    { label: 'Đã đặt cọc', unit: 'đơn', to: '/orders', type: 'suv', color: '#d9a126', count: stats?.deposited },
    { label: 'Đã thu đủ tiền', unit: 'đơn', to: '/orders', type: 'pickup', color: '#3f6b52', count: stats?.paid },
    { label: 'Đang giao xe', unit: 'lệnh', to: '/delivery-orders', type: 'suv', color: '#f4f2ee', count: stats?.doPending },
    { label: 'Đã giao tháng này', unit: 'xe', to: '/delivery-orders', type: 'sedan', color: '#a8372e', count: stats?.deliveredMonth },
  ], [stats]);
  const scene = useMemo(() => ({ cars: stats ? field.map(({ type, color, count, label }) => ({ type, color, count, label })) : [] }), [field, stats]);
  const items = field.map((f) => ({ label: f.label, note: f.count == null ? '' : `${f.count} ${f.unit}` }));

  const byModel: { model: string; count: number; revenue: number }[] = (stats?.byModel || []).slice(0, 6);
  const maxRev = Math.max(1, ...byModel.map((m) => m.revenue));
  const months: { month: string; count: number; revenue: number }[] = stats?.months || [];
  const maxMonth = Math.max(1, ...months.map((m) => m.revenue));
  const todo = (stats ? [
    [stats.pendingQuoteApprovals, 'báo giá chờ duyệt giảm giá', '/approvals'],
    [stats.dealerCreditHold, 'đơn đại lý chờ duyệt hạn mức', '/approvals'],
    [stats.ordersAwaitingVin, 'đơn chưa có xe', '/vin-allocation'],
    [stats.vinsPdiFailed, 'xe chưa đạt kiểm tra trước giao', '/masters/vins'],
    [stats.bankLoansOpen, 'hồ sơ vay chưa giải ngân', '/bank-loans'],
    [stats.openSlaAlerts, 'cảnh báo quá hạn', '/sla-alerts'],
  ] : []).filter(([n]) => (n as number) > 0) as [number, string, string][];

  const approvePending = (stats?.pendingQuoteApprovals || 0) + (stats?.dealerCreditHold || 0);
  const vinPending = (stats?.ordersAwaitingVin || 0) + (stats?.vinsPdiFailed || 0);
  const financeActive = (stats?.doPending || 0) + (stats?.bankLoansOpen || 0);

  const workflowSteps = [
    {
      id: 'B1',
      stepNo: 1,
      phase: 'input',
      title: 'Tiếp nhận Lead & Hồ sơ Khách hàng',
      subtitle: 'Ghi nhận nhu cầu xe, phân công TVBH & quản lý khách hàng',
      role: 'TVBH',
      count: stats?.leadsActive ?? stats?.leads ?? 0,
      countLabel: 'Lead mở',
      status: 'ok',
      route: '/leads',
    },
    {
      id: 'B2',
      stepNo: 2,
      phase: 'input',
      title: 'Lập Báo giá & Dự toán Lăn bánh',
      subtitle: 'Báo giá đa dòng, dự toán LPTB 2026 & so sánh trả góp NH',
      role: 'TVBH',
      count: stats?.quotations ?? 0,
      countLabel: 'Báo giá',
      status: 'ok',
      route: '/quotations',
      passLabel: 'Ký HĐ & Thu Cọc',
      passRoute: '/contracts',
      failLabel: 'Duyệt CK >10%',
      failRoute: '/approvals',
    },
    {
      id: 'B3',
      stepNo: 3,
      phase: 'approve',
      title: 'Duyệt Chiết khấu & Hạn mức Đại lý',
      subtitle: 'Kiểm soát CK >10%, duyệt hạn mức C1/C2 & giải tỏa CreditHold',
      role: 'TPKD',
      pendingCount: approvePending,
      countLabel: 'chờ duyệt',
      status: approvePending > 0 ? 'warn' : 'ok',
      route: '/approvals',
      passLabel: 'HĐMB & Thu Cọc',
      passRoute: '/contracts',
      failLabel: 'Cảnh báo SLA / ĐL',
      failRoute: '/sla-alerts',
    },
    {
      id: 'B4',
      stepNo: 4,
      phase: 'process',
      title: 'Ký Hợp đồng & Thu Cọc',
      subtitle: 'Ký HĐMB, sinh SalesOrder & thu tiền cọc qua VietQR/NH',
      role: 'Kế toán',
      count: (stats?.contractsPending || 0) + (stats?.draft || 0) + (stats?.signed || 0),
      countLabel: 'HĐ/Cọc',
      status: 'ok',
      route: '/contracts',
    },
    {
      id: 'B5',
      stepNo: 5,
      phase: 'process',
      title: 'Phân bổ VIN & Kiểm tra PDI',
      subtitle: 'Ghép số khung sẵn sàng & khóa xuất khi PDI chưa Passed',
      role: 'Điều phối',
      pendingCount: vinPending,
      countLabel: 'chờ VIN/PDI',
      status: (stats?.vinsPdiFailed || 0) > 0 ? 'danger' : vinPending > 0 ? 'warn' : 'ok',
      route: '/vin-allocation',
      passLabel: 'Lệnh Giao xe DO',
      passRoute: '/delivery-orders',
      failLabel: 'Kho VIN / PDI',
      failRoute: '/masters/vins',
    },
    {
      id: 'B6',
      stepNo: 6,
      phase: 'finance',
      title: 'Lệnh Giao xe (DO), Vay NH & HĐĐT',
      subtitle: 'Xuất lệnh DO, giải ngân bảo lãnh NH & phát hành HĐĐT TT78',
      role: 'Kế toán',
      count: financeActive,
      countLabel: 'DO/NH mở',
      status: financeActive > 0 ? 'warn' : 'ok',
      route: '/delivery-orders',
      passLabel: 'Báo cáo P&L',
      passRoute: '/reports/bi',
      failLabel: 'Phiếu Hoàn tiền',
      failRoute: '/refunds',
    },
    {
      id: 'B7',
      stepNo: 7,
      phase: 'done',
      title: 'Bàn giao Xe & Báo cáo Doanh thu P&L',
      subtitle: 'Đóng hồ sơ giao xe, phân tích biên lãi gộp & công nợ AR',
      role: 'Quản lý',
      count: stats?.delivered ?? 0,
      countLabel: 'xe giao',
      status: 'ok',
      route: '/reports/bi',
    },
  ];

  return (
    <div className="dn" data-dash="dai-ngang">
      <section className="dn-top" aria-label="Các chặng bán hàng">
        <VinaScene load={loadScene} data={scene} items={items} onPick={(i) => navigate(field[i].to)} label="Số hồ sơ ở từng chặng bán" />
        <div className="dn-hero">
          <h1>Doanh số tháng</h1>
          <strong className="dn-big"><Num v={stats && fmtM(stats.revenueMonth).replace(' tr', '')} />{stats && <small> triệu đồng</small>}</strong>
          <Retry feed={main} />
          <div className="dn-act">
            <button type="button" className="dn-cta" onClick={() => navigate('/orders/new')}>Lập đơn bán xe</button>
            <button type="button" className="dn-link" onClick={() => navigate('/leads')}>Khách hàng tiềm năng</button>
          </div>
        </div>
      </section>

      <section className="dn-red" aria-label="Tình hình chung">
        <dl>
          <div><dt>Còn phải thu</dt><dd><Num v={stats && fmtM(stats.totalReceivable)} /></dd></div>
          <div><dt>Xe sẵn trong kho</dt><dd><Num v={stats?.vinsAvailable} /></dd></div>
          <div><dt>Báo giá đã lập</dt><dd><Num v={stats?.quotations} /></dd></div>
          <div><dt>Tổng xe đã giao</dt><dd><Num v={stats?.delivered} /></dd></div>
        </dl>
      </section>

      <section className="dn-band" aria-label="Doanh số 12 tháng">
        <h2>Mười hai tháng gần nhất</h2>
        <ol className="dn-months">
          {months.map((m, i) => (
            <li key={m.month} className={i === months.length - 1 ? 'is-now' : ''} style={{ '--h': `${m.revenue ? Math.max(3, (m.revenue / maxMonth) * 100) : 0}%` } as React.CSSProperties}>
              <b>{m.revenue ? fmtM(m.revenue).replace(' tr', '') : ''}</b><i /><span>T{Number(m.month.slice(5))}</span>
            </li>
          ))}
        </ol>
        {months.length > 0 && <p className="dn-unit">Triệu đồng, tính theo ngày giao xe</p>}
      </section>

      <section className="dn-band dn-sand" aria-label="Dòng xe bán chạy">
        <h2>Dòng xe đang dẫn đầu</h2>
        {stats && !byModel.length && <p className="dn-none">Chưa có đơn nào được xác nhận.</p>}
        <ol className="dn-lanes">
          {byModel.map((m) => (
            <li key={m.model} style={{ '--w': `${Math.max(4, (m.revenue / maxRev) * 100)}%` } as React.CSSProperties}>
              <strong>{m.model}</strong><i><b>{m.count} xe</b></i><span>{fmtM(m.revenue)}</span>
            </li>
          ))}
        </ol>
      </section>

      <section className="dn-band" aria-label="Việc cần xử lý">
        <h2>Cần xử lý</h2>
        {stats && !todo.length && <p className="dn-none">Không còn việc tồn.</p>}
        <ul className="dn-todo">{todo.map(([n, text, to]) => <li key={text}><button type="button" onClick={() => navigate(to)}><b>{n}</b><span>{text}</span></button></li>)}</ul>
      </section>

      <section className="dn-band dn-sand" aria-label="Đơn bán gần nhất">
        <header><h2>Đơn bán gần nhất</h2><button type="button" className="dn-link" onClick={() => navigate('/orders')}>Mở tất cả đơn</button></header>
        <Retry feed={recent} />
        {recent.data && !recent.data.items?.length && <p className="dn-none">Chưa có đơn bán nào.</p>}
        <ul className="dn-orders">
          {(recent.data?.items || []).map((o: any) => (
            <li key={o.code}><button type="button" onClick={() => navigate(`/orders/${encodeURIComponent(o.code)}`)}>
              <span><strong>{o.customerName}</strong><small>{o.model}</small></span>
              <span><b>{fmtMoney(o.netPrice)}</b><small>Đã thu {fmtMoney(o.paid)}</small></span>
              <StatusBadge status={o.status} /><time dateTime={o.createdAt}>{fmtDT(o.createdAt)}</time>
            </button></li>
          ))}
        </ul>
      </section>

      <div className="dn-flow">
        <VinaWorkflowMap
          title="Quy trình bán xe, 7 bước"
          subtitle="Từ khách quan tâm đến bàn giao xe."
          steps={workflowSteps}
          activeStepId="B1"
          onSelectStep={(step: any) => step?.route && navigate(step.route)}
        />
      </div>
    </div>
  );
};
