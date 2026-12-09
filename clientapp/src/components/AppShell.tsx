import React, { useEffect, useMemo, useState } from 'react';
import { NavLink, useLocation, useNavigate } from 'react-router-dom';
import {
  Award,
  BarChart3,
  BellRing,
  Building2,
  Car,
  ClipboardCheck,
  CreditCard,
  FileSpreadsheet,
  FileText,
  History,
  KeyRound,
  Landmark,
  Layers,
  LayoutDashboard,
  Menu,
  Palette,
  Printer,
  Receipt,
  RotateCcw,
  Search,
  ShoppingBag,
  Tag,
  Truck,
  UserCheck,
  Users,
  Warehouse,
  X,
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { ModalBackdrop } from './BackdropModal';
import { useVinaPageExportContext } from '../vinacore-ui/index.js';

interface NavItem {
  path: string;
  label: string;
  group: string;
  icon: React.ReactNode;
}

const TIER_1 = '1. Đầu vào & Báo giá (B1–B2)';
const TIER_2 = '2. Duyệt CK, HĐ & VIN (B3–B5)';
const TIER_3 = '3. Giao xe, Tài chính & BI (B6–B7)';
const TIER_4 = '4. Danh mục Master Data (13)';

const NAV_ITEMS: NavItem[] = [
  { path: '/', label: 'Bảng điều hành O2C (7 Bước)', group: TIER_1, icon: <LayoutDashboard size={15} /> },
  { path: '/leads', label: 'B1 · Lead & Hồ sơ Khách hàng', group: TIER_1, icon: <Users size={15} /> },
  { path: '/quotations', label: 'B2 · Báo giá & Dự toán Lăn bánh', group: TIER_1, icon: <FileText size={15} /> },

  { path: '/approvals', label: 'B3 · Duyệt CK & Hạn mức ĐL', group: TIER_2, icon: <Award size={15} /> },
  { path: '/contracts', label: 'B4 · Ký Hợp đồng HĐMB', group: TIER_2, icon: <ClipboardCheck size={15} /> },
  { path: '/orders', label: 'B4 · Đơn bán hàng & Thu Cọc', group: TIER_2, icon: <ShoppingBag size={15} /> },
  { path: '/vin-allocation', label: 'B5 · Phân bổ VIN & Kiểm tra PDI', group: TIER_2, icon: <KeyRound size={15} /> },
  { path: '/refunds', label: 'Phiếu chi Hoàn cọc', group: TIER_2, icon: <RotateCcw size={15} /> },

  { path: '/delivery-orders', label: 'B6 · Lệnh Giao xe (DO)', group: TIER_3, icon: <Truck size={15} /> },
  { path: '/dealer-orders', label: 'B6 · Đơn Đại lý B2B (C1/C2)', group: TIER_3, icon: <Layers size={15} /> },
  { path: '/bank-loans', label: 'B6 · Hồ sơ Vay & Bảo lãnh NH', group: TIER_3, icon: <Landmark size={15} /> },
  { path: '/invoices', label: 'B6 · Hóa đơn GTGT (TT78/NĐ70)', group: TIER_3, icon: <Receipt size={15} /> },
  { path: '/reports/bi', label: 'B7 · Báo cáo Doanh thu P&L & BI', group: TIER_3, icon: <BarChart3 size={15} /> },
  { path: '/sla-alerts', label: 'Trung tâm SLA Tự động', group: TIER_3, icon: <BellRing size={15} /> },
  { path: '/audit', label: 'Nhật ký Kiểm toán', group: TIER_3, icon: <History size={15} /> },

  { path: '/masters/customers', label: 'Khách hàng B2C / B2B', group: TIER_4, icon: <Users size={15} /> },
  { path: '/masters/models', label: 'Dòng xe & Phiên bản', group: TIER_4, icon: <Car size={15} /> },
  { path: '/masters/colors', label: 'Bảng màu Ngoại/Nội thất', group: TIER_4, icon: <Palette size={15} /> },
  { path: '/masters/dealers', label: 'Đại lý & Showroom', group: TIER_4, icon: <Building2 size={15} /> },
  { path: '/masters/sales-reps', label: 'TVBH & Bậc hoa hồng', group: TIER_4, icon: <UserCheck size={15} /> },
  { path: '/masters/price-rules', label: 'Bảng giá & Quy tắc CK', group: TIER_4, icon: <Tag size={15} /> },
  { path: '/masters/promotions', label: 'Khuyến mãi & Ngân sách', group: TIER_4, icon: <Award size={15} /> },
  { path: '/masters/vins', label: 'Kho Số khung (VIN)', group: TIER_4, icon: <KeyRound size={15} /> },
  { path: '/masters/warehouses', label: 'Kho bãi & Điểm tập kết', group: TIER_4, icon: <Warehouse size={15} /> },
  { path: '/masters/transporters', label: 'Đơn vị Vận tải 3PL', group: TIER_4, icon: <Truck size={15} /> },
  { path: '/masters/banks', label: 'Đối tác Ngân hàng', group: TIER_4, icon: <Landmark size={15} /> },
  { path: '/masters/payment-methods', label: 'Phương thức Thanh toán', group: TIER_4, icon: <CreditCard size={15} /> },
  { path: '/masters/invoice-series', label: 'Dải số HĐĐT TT78', group: TIER_4, icon: <Receipt size={15} /> },
];

export const AppShell: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const { session, ssoError, startSsoLogin, logout, flash, clearFlash, showFlash } = useAuth();
  const { exportConfig } = useVinaPageExportContext();
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);
  const [navSearch, setNavSearch] = useState('');
  const [openGroups, setOpenGroups] = useState<string[]>(() => {
    const active = NAV_ITEMS.find((n) => n.path === window.location.pathname) || NAV_ITEMS[0];
    return [active.group];
  });
  const [cmdOpen, setCmdOpen] = useState(false);
  const [cmdQuery, setCmdQuery] = useState('');
  const [sessionModalOpen, setSessionModalOpen] = useState(false);
  const [exportBusy, setExportBusy] = useState<'xlsx' | 'pdf' | ''>('');
  const location = useLocation();
  const navigate = useNavigate();

  const currentItem = NAV_ITEMS.find((n) => n.path === location.pathname) || NAV_ITEMS[0];

  const groupedNav = useMemo(() => {
    const kw = navSearch.trim().toLowerCase();
    const filtered = kw
      ? NAV_ITEMS.filter((i) => i.label.toLowerCase().includes(kw) || i.group.toLowerCase().includes(kw))
      : NAV_ITEMS;
    const groups: { group: string; items: NavItem[] }[] = [];
    for (const item of filtered) {
      let g = groups.find((x) => x.group === item.group);
      if (!g) {
        g = { group: item.group, items: [] };
        groups.push(g);
      }
      g.items.push(item);
    }
    return groups;
  }, [navSearch]);

  const cmdMatches = useMemo(() => {
    const kw = cmdQuery.trim().toLowerCase();
    if (!kw) return NAV_ITEMS;
    return NAV_ITEMS.filter((i) => i.label.toLowerCase().includes(kw) || i.group.toLowerCase().includes(kw));
  }, [cmdQuery]);

  useEffect(() => {
    setMobileOpen(false);
    const g = currentItem.group;
    setOpenGroups((prev) => (prev.includes(g) ? prev : [...prev, g]));
  }, [location.pathname, currentItem.group]);

  useEffect(() => {
    if (session.checked && !session.authenticated && !ssoError) {
      const base = session?.ssoLoginUrl || '/api/auth/sso/login';
      window.location.assign(`${base}?returnTo=${encodeURIComponent(window.location.pathname + window.location.search)}`);
    }
  }, [session.checked, session.authenticated, session?.ssoLoginUrl, ssoError]);

  const toggleGroup = (g: string) =>
    setOpenGroups((prev) => (prev.includes(g) ? prev.filter((x) => x !== g) : [...prev, g]));

  // Export bar only on tabular / report / voucher screens that registered export handlers.
  const exportAllowed = location.pathname !== '/';
  const showExportBar = exportAllowed && !!(exportConfig?.onExportExcel || exportConfig?.onExportPdf);

  useEffect(() => {
    const handler = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setCmdOpen((v) => !v);
        setCmdQuery('');
      } else if (e.key === 'Escape') {
        setCmdOpen(false);
        setSessionModalOpen(false);
        setMobileOpen(false);
      }
    };
    window.addEventListener('keydown', handler);
    return () => window.removeEventListener('keydown', handler);
  }, []);

  const handleScreenExport = async (kind: 'xlsx' | 'pdf') => {
    if (exportBusy) return;
    const fn = kind === 'xlsx' ? exportConfig?.onExportExcel : exportConfig?.onExportPdf;
    if (!fn) {
      showFlash(false, `Màn hình "${currentItem.label}" đang tải dữ liệu để xuất ${kind.toUpperCase()}. Vui lòng thử lại sau giây lát.`);
      return;
    }
    setExportBusy(kind);
    try {
      await fn();
      showFlash(true, `Đã xuất ${kind === 'xlsx' ? 'Excel (.xlsx)' : 'PDF (.pdf)'} cho màn hình: ${exportConfig?.title || currentItem.label}.`);
    } catch (e: any) {
      showFlash(false, e?.message || 'Xuất tệp thất bại.');
    } finally {
      setExportBusy('');
    }
  };

  const ssoPortalUrl = session?.ssoPortalUrl || 'https://minisso.onrender.com/portal';
  const ssoAuthority = session?.ssoAuthority || 'https://minisso.onrender.com';

  if (!session.checked || (!session.authenticated && !ssoError)) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', color: '#e2e8f0', padding: 20, textAlign: 'center' }}>
        <div>Đang đồng bộ phiên đăng nhập tập trung MiniSSO...</div>
      </div>
    );
  }

  if (!session.authenticated) {
    return (
      <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', padding: 20 }}>
        <div className="card auth-gate" style={{ margin: 0 }}>
          <div className="login-hero-mark" style={{ margin: '0 auto 14px' }}>MS</div>
          <h2 style={{ margin: '0 0 8px', fontSize: 19, fontWeight: 800 }}>
            MiniSales — Lead-to-Cash &amp; Phân phối Đại lý Ô tô
          </h2>
          <p className="muted" style={{ margin: '0 0 20px', lineHeight: 1.55 }}>
            Đăng nhập MiniSSO chưa hoàn tất ({ssoError}). Vui lòng thử lại.
          </p>
          <div style={{ display: 'flex', gap: 10, justifyContent: 'center', flexWrap: 'wrap' }}>
            <button type="button" className="btn" onClick={startSsoLogin} style={{ minWidth: 220 }}>
              Đăng nhập tập trung qua MiniSSO
            </button>
            <a
              href={session.ssoRegisterUrl || 'https://minisso.onrender.com/register'}
              className="btn ghost"
              style={{ textDecoration: 'none' }}
            >
              Đăng ký tài khoản mới
            </a>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className={`vc-shell ${sidebarCollapsed ? 'sidebar-collapsed' : ''}`}>
      <header className="vc-topbar">
        <div className="vc-topbar-left">
          <button
            type="button"
            className="vc-mobile-toggle"
            onClick={() => setMobileOpen((v) => !v)}
            aria-label="Mở menu điều hướng"
          >
            {mobileOpen ? <X size={18} /> : <Menu size={18} />}
          </button>
          <button
            type="button"
            className="vc-collapse-btn vc-desktop-toggle"
            onClick={() => setSidebarCollapsed((v) => !v)}
            title="Thu gọn / Mở rộng menu"
            aria-label="Thu gọn / Mở rộng menu"
          >
            {sidebarCollapsed ? '☰' : '⇄'}
          </button>
          <div className="vc-brand" onClick={() => navigate('/')}>
            <div className="vc-brand-mark">MS</div>
            <div>
              <div className="vc-brand-name">MiniSales</div>
              <div className="vc-brand-sub">Lead-to-Cash &amp; B2B Dealer</div>
            </div>
          </div>
        </div>

        <div className="vc-top-context">
          <span className="vc-top-crumb-group">{currentItem.group}</span>
          <span className="vc-top-crumb-sep">/</span>
          <strong className="vc-top-crumb-label">{currentItem.label}</strong>
        </div>

        <div className="vc-top-right">
          <button type="button" className="vc-top-btn" onClick={() => { setCmdOpen(true); setCmdQuery(''); }}>
            <Search size={13} /> <span className="vc-hide-xs">Tìm nhanh</span> <span className="vc-kbd">Ctrl+K</span>
          </button>
          <button
            type="button"
            className="vc-top-btn"
            onClick={() => (session.authenticated ? setSessionModalOpen(true) : startSsoLogin())}
          >
            {session.authenticated
              ? `${session.tenant ? `[${session.tenant}] ` : ''}${session.name || session.email || 'Tài khoản'}`
              : 'Đăng nhập MiniSSO'}
          </button>
          {session.authenticated && (
            <button type="button" className="vc-top-btn" onClick={logout}>
              Đăng xuất
            </button>
          )}
        </div>
      </header>

      <div className="vc-body">
        {mobileOpen && <div className="vc-mobile-backdrop" onClick={() => setMobileOpen(false)} />}
        <aside className={`vc-sidebar ${sidebarCollapsed ? 'collapsed' : ''} ${mobileOpen ? 'mobile-open' : ''}`}>
          <div className="vc-sidebar-head">
            <span className="vc-sidebar-title">Điều hướng Nghiệp vụ</span>
            <button
              type="button"
              className="vc-collapse-btn"
              onClick={() => setSidebarCollapsed((v) => !v)}
              title="Thu gọn / Mở rộng menu"
            >
              {sidebarCollapsed ? '☰' : '⇄'}
            </button>
            <button
              type="button"
              className="btn xs gray vc-mobile-only"
              onClick={() => setMobileOpen(false)}
              aria-label="Đóng menu"
            >
              <X size={14} />
            </button>
          </div>

          <div className="vc-sidebar-search">
            <input
              placeholder="Lọc chức năng / Master..."
              value={navSearch}
              onChange={(e) => setNavSearch(e.target.value)}
            />
          </div>

          <div className="vc-subnav">
            {groupedNav.map((grp) => {
              const isOpen = Boolean(navSearch.trim()) || openGroups.includes(grp.group);
              return (
                <div key={grp.group}>
                  <button
                    type="button"
                    className="vc-nav-group vc-nav-group-btn"
                    aria-expanded={isOpen}
                    onClick={() => toggleGroup(grp.group)}
                  >
                    <span>{grp.group}</span>
                    <span>{isOpen ? '▾' : '▸'}</span>
                  </button>
                  {isOpen && grp.items.map((item) => (
                    <NavLink
                      key={item.path}
                      to={item.path}
                      end={item.path === '/'}
                      className={({ isActive }) => `vc-sublink ${isActive ? 'active' : ''}`}
                      title={item.label}
                      onClick={() => setMobileOpen(false)}
                    >
                      {item.icon}
                      <span>{item.label}</span>
                    </NavLink>
                  ))}
                </div>
              );
            })}
          </div>

          <div className="vc-sidebar-foot">
            <a href={ssoPortalUrl} target="_blank" rel="noreferrer" style={{ color: 'var(--brand)', fontWeight: 600, textDecoration: 'none' }}>
              ← Cổng 39 App
            </a>
            <a href="/swagger" target="_blank" rel="noreferrer" style={{ color: 'var(--brand)', fontWeight: 600, textDecoration: 'none' }}>
              API Docs
            </a>
          </div>
        </aside>

        <main className="vc-main">
          <div className="vc-subbar">
            <div className="breadcrumb">
              <span>{currentItem.group}</span>
              <span>/</span>
              <strong>{currentItem.label}</strong>
            </div>
            {showExportBar && (
              <div className="row">
                {exportConfig?.onExportExcel && (
                  <button
                    type="button"
                    className="btn xs teal"
                    disabled={!!exportBusy}
                    onClick={() => void handleScreenExport('xlsx')}
                    title={`Xuất Excel (.xlsx) · ${exportConfig?.title || currentItem.label}`}
                  >
                    <FileSpreadsheet size={13} /> {exportBusy === 'xlsx' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}
                  </button>
                )}
                {exportConfig?.onExportPdf && (
                  <button
                    type="button"
                    className="btn xs teal"
                    disabled={!!exportBusy}
                    onClick={() => void handleScreenExport('pdf')}
                    title={`In / Tải PDF · ${exportConfig?.title || currentItem.label}`}
                  >
                    <Printer size={13} /> {exportBusy === 'pdf' ? 'Đang tạo...' : 'In / Tải PDF'}
                  </button>
                )}
              </div>
            )}
          </div>

          <div className="content-body">
            {flash && (
              <div className={`flash ${flash.ok ? 'ok' : 'err'}`}>
                <span>{flash.text}</span>
                <button type="button" className="btn xs gray" onClick={clearFlash}>
                  Đóng
                </button>
              </div>
            )}

            {children}
          </div>
        </main>
      </div>

      {cmdOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setCmdOpen(false)}>
          <div className="modal" style={{ width: 'min(520px, 100%)' }} role="dialog" aria-modal="true">
            <input
              autoFocus
              className="cmd-input"
              placeholder="Tìm màn hình, Master Data, Báo cáo BI..."
              value={cmdQuery}
              onChange={(e) => setCmdQuery(e.target.value)}
            />
            <div className="cmd-list">
              {cmdMatches.map((item) => (
                <button
                  key={item.path}
                  type="button"
                  className="cmd-item"
                  onClick={() => {
                    navigate(item.path);
                    setCmdOpen(false);
                  }}
                >
                  <span className="row">{item.icon} {item.label}</span>
                  <span className="muted" style={{ fontSize: 11 }}>{item.group}</span>
                </button>
              ))}
            </div>
          </div>
        </ModalBackdrop>
      )}

      {sessionModalOpen && (
        <ModalBackdrop className="modal-bg" onClose={() => setSessionModalOpen(false)}>
          <div className="modal" style={{ width: 'min(480px, 100%)' }} role="dialog" aria-modal="true">
            <div className="modal-head">
              <h2>Tài khoản &amp; Tổ chức (MiniSSO Tập trung)</h2>
              <button type="button" className="btn xs gray" onClick={() => setSessionModalOpen(false)}>Đóng</button>
            </div>
            <div className="modal-body">
              <div className="dl">
                <div className="dl-item">
                  <span className="k">Tổ chức (Tenant)</span>
                  <span className="v"><b>{session?.tenant || 'VinaCore'}</b></span>
                </div>
                <div className="dl-item">
                  <span className="k">Người dùng</span>
                  <span className="v">{session?.name || '—'}</span>
                </div>
                <div className="dl-item">
                  <span className="k">Email</span>
                  <span className="v">{session?.email || '—'}</span>
                </div>
                <div className="dl-item">
                  <span className="k">Vai trò</span>
                  <span className="v mono">{(session?.roles || []).join(', ') || 'User'}</span>
                </div>
              </div>
            </div>
            <div className="modal-foot" style={{ flexWrap: 'wrap' }}>
              <button
                type="button"
                className="btn danger sm"
                onClick={() => {
                  setSessionModalOpen(false);
                  void logout();
                }}
              >
                Đăng xuất SSO
              </button>
              <a
                href={`${ssoAuthority}/privacy-consent`}
                target="_blank"
                rel="noreferrer"
                className="btn ghost sm"
                style={{ textDecoration: 'none' }}
              >
                Quản trị tài khoản &amp; NĐ 13
              </a>
              <button type="button" className="btn sm" onClick={() => setSessionModalOpen(false)}>
                Đóng
              </button>
            </div>
          </div>
        </ModalBackdrop>
      )}
    </div>
  );
};
