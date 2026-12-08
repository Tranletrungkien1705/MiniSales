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
  DollarSign,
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
import { downloadBinary } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { LoginModal } from './LoginModal';
import { VinaConsentCheckbox, submitVinaConsent } from '../vinacore-ui/components/VinaConsentCheckbox';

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

const TOP_GROUPS = [
  { label: '1. Đầu vào (B1–B2)', path: '/' },
  { label: '2. Duyệt & VIN (B3–B5)', path: '/approvals' },
  { label: '3. Tài chính & P&L (B6–B7)', path: '/delivery-orders' },
  { label: '4. Master Data (13)', path: '/masters/models' },
];

export const AppShell: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const { session, loadingSession, openLogin, logout, flash, clearFlash, showFlash } = useAuth();
  const [collapsed, setCollapsed] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);
  const [navSearch, setNavSearch] = useState('');
  const [masterExpanded, setMasterExpanded] = useState(false);
  const [cmdOpen, setCmdOpen] = useState(false);
  const [cmdQuery, setCmdQuery] = useState('');
  const [consentOpen, setConsentOpen] = useState(false);
  const [cTier1, setCTier1] = useState(true);
  const [cTier2, setCTier2] = useState(true);
  const [cBusy, setCBusy] = useState(false);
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
  }, [location.pathname]);

  useEffect(() => {
    const handler = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setCmdOpen((v) => !v);
        setCmdQuery('');
      } else if (e.key === 'Escape') {
        setCmdOpen(false);
        setMobileOpen(false);
      }
    };
    window.addEventListener('keydown', handler);
    return () => window.removeEventListener('keydown', handler);
  }, []);

  const handleExport = async (type: 'xlsx' | 'pdf') => {
    try {
      const url = type === 'xlsx' ? '/api/v1/export/sales.xlsx' : '/api/v1/export/sales.pdf';
      const fallback = type === 'xlsx' ? 'minisales-bao-cao-ban-hang.xlsx' : 'minisales-bao-cao-ban-hang.pdf';
      await downloadBinary(url, fallback, () => openLogin('Vui lòng đăng nhập để xuất báo cáo.'));
      showFlash(true, `Đã tải xuống ${fallback}`);
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  return (
    <div className="vc-shell">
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
          <div className="vc-brand" onClick={() => navigate('/')}>
            <div className="vc-brand-mark">MS</div>
            <div>
              <div className="vc-brand-name">MiniSales</div>
              <div className="vc-brand-sub">Lead-to-Cash &amp; B2B Dealer</div>
            </div>
          </div>
        </div>

        <nav className="vc-top-tabs">
          {TOP_GROUPS.map((g) => (
            <NavLink
              key={g.path}
              to={g.path}
              className={() =>
                `vc-top-tab ${
                  (g.path === '/' && ['/', '/leads', '/quotations'].includes(location.pathname)) ||
                  (g.path === '/approvals' && ['/approvals', '/contracts', '/orders', '/vin-allocation', '/refunds'].includes(location.pathname)) ||
                  (g.path === '/delivery-orders' && ['/delivery-orders', '/dealer-orders', '/bank-loans', '/invoices', '/reports/bi', '/sla-alerts', '/audit'].includes(location.pathname)) ||
                  (g.path === '/masters/models' && location.pathname.startsWith('/masters'))
                    ? 'active'
                    : ''
                }`
              }
            >
              {g.label}
            </NavLink>
          ))}
        </nav>

        <div className="vc-top-right">
          <button type="button" className="vc-top-btn accent" onClick={() => handleExport('xlsx')}>
            <FileSpreadsheet size={14} /> Xuất Excel (.xlsx)
          </button>
          <button type="button" className="vc-top-btn accent" onClick={() => handleExport('pdf')}>
            <Printer size={14} /> In / Tải PDF
          </button>
          <button type="button" className="vc-top-btn" onClick={() => { setCmdOpen(true); setCmdQuery(''); }}>
            <Search size={13} /> <span className="vc-hide-xs">Tìm nhanh</span> <span className="vc-kbd">Ctrl+K</span>
          </button>
          <a className="vc-top-btn vc-hide-sm" href="https://minisso.onrender.com/portal" target="_blank" rel="noreferrer">
            Portal ↗
          </a>
          <button type="button" className="vc-top-btn vc-hide-sm" onClick={() => setConsentOpen(true)}>
            NĐ 13/2023
          </button>
          {session.authenticated ? (
            <>
              <span className="vc-top-btn vc-hide-sm" title={session.email || ''}>
                {session.name || session.email || 'Admin'}
              </span>
              <button type="button" className="vc-top-btn" onClick={logout}>
                Đăng xuất
              </button>
            </>
          ) : (
            <button type="button" className="vc-top-btn" onClick={() => openLogin()}>
              Đăng nhập
            </button>
          )}
        </div>
      </header>

      <div className="vc-body">
        {mobileOpen && <div className="vc-mobile-backdrop" onClick={() => setMobileOpen(false)} />}
        <aside className={`vc-sidebar ${collapsed ? 'collapsed' : ''} ${mobileOpen ? 'mobile-open' : ''}`}>
          <div className="vc-sidebar-head">
            <span className="vc-sidebar-title">Điều hướng Nghiệp vụ</span>
            <button
              type="button"
              className="vc-collapse-btn"
              onClick={() => setCollapsed((v) => !v)}
              title="Thu gọn / Mở rộng menu"
            >
              ⇄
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
              const isTier4 = grp.group === TIER_4;
              const isExpanded = !isTier4 || masterExpanded || Boolean(navSearch.trim()) || location.pathname.startsWith('/masters');
              return (
                <div key={grp.group}>
                  {isTier4 ? (
                    <button
                      type="button"
                      className="vc-nav-group"
                      style={{ width: '100%', textAlign: 'left', background: 'none', border: 'none', cursor: 'pointer', display: 'flex', justifyContent: 'space-between', alignItems: 'center', paddingRight: 8 }}
                      onClick={() => setMasterExpanded((v) => !v)}
                    >
                      <span>{grp.group}</span>
                      <span>{isExpanded ? '▾' : '▸'}</span>
                    </button>
                  ) : (
                    <div className="vc-nav-group">{grp.group}</div>
                  )}
                  {isExpanded && grp.items.map((item) => (
                    <NavLink
                      key={item.path}
                      to={item.path}
                      end={item.path === '/'}
                      className={({ isActive }) => `vc-sublink ${isActive ? 'active' : ''}`}
                      title={item.label}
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
            <span>Showroom VN001</span>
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
            <div className="row">
              <button type="button" className="btn xs ghost" onClick={() => navigate('/reports/bi')}>
                <DollarSign size={13} /> Báo cáo BI &amp; Doanh thu
              </button>
              <button type="button" className="btn xs ghost" onClick={() => navigate('/invoices')}>
                <Receipt size={13} /> XML TT78 / Hilo
              </button>
            </div>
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

            {loadingSession ? (
              <div className="card muted">Đang kiểm tra phiên đăng nhập...</div>
            ) : !session.authenticated ? (
              <div className="card auth-gate">
                <div className="login-hero-mark" style={{ margin: '0 auto 14px' }}>MS</div>
                <h2 style={{ margin: '0 0 8px' }}>MiniSales Enterprise Workspace</h2>
                <p className="muted" style={{ margin: '0 0 18px' }}>
                  Vui lòng đăng nhập tài khoản doanh nghiệp qua MiniSSO để truy cập Lead-to-Cash, Danh mục Master Data, Kho VIN và Báo cáo BI.
                </p>
                <button type="button" className="btn" onClick={() => openLogin()}>
                  Đăng nhập MiniSSO (admin@minisso.dev)
                </button>
              </div>
            ) : (
              children
            )}
          </div>
        </main>
      </div>

      <LoginModal />

      {consentOpen && (
        <div className="vc-modal-backdrop" role="dialog" aria-modal="true" onClick={() => setConsentOpen(false)}>
          <div className="vc-modal" onClick={(e) => e.stopPropagation()}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 12 }}>
              <h3 style={{ margin: 0, fontSize: 16 }}>Quyền riêng tư &amp; Đồng thuận NĐ 13/2023/NĐ-CP</h3>
              <button type="button" className="vc-btn" onClick={() => setConsentOpen(false)}>Đóng</button>
            </div>
            <VinaConsentCheckbox
              consentProfileAndLogin={cTier1}
              consentPreferencesAndAiHistory={cTier2}
              onChangeTier1={setCTier1}
              onChangeTier2={setCTier2}
              disabled={cBusy}
            />
            <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8, marginTop: 14, flexWrap: 'wrap' }}>
              <a
                className="vc-btn"
                href={`/api/v1/consent/export?download=1&email=${encodeURIComponent(session.email || 'admin@minisso.dev')}`}
                target="_blank"
                rel="noreferrer"
              >
                Tải bản sao JSON
              </a>
              <button
                type="button"
                className="vc-btn vc-btn-primary"
                disabled={cBusy || !cTier1}
                onClick={async () => {
                  setCBusy(true);
                  try {
                    await submitVinaConsent('', {
                      email: session.email || 'admin@minisso.dev',
                      fullName: session.name || 'Người dùng MiniSales',
                      role: session.roles?.[0] || 'TVBH',
                      systemCode: 'MiniSales',
                      consentProfileAndLogin: cTier1,
                      consentPreferencesAndAiHistory: cTier2,
                    });
                    showFlash(true, 'Đã lưu đồng thuận NĐ 13/2023.');
                    setConsentOpen(false);
                  } catch (ex: any) {
                    showFlash(false, ex.message || 'Lỗi lưu đồng thuận.');
                  } finally {
                    setCBusy(false);
                  }
                }}
              >
                {cBusy ? 'Đang lưu...' : 'Lưu đồng thuận'}
              </button>
            </div>
          </div>
        </div>
      )}

      {cmdOpen && (
        <div className="modal-bg" onClick={(e) => { if (e.target === e.currentTarget) setCmdOpen(false); }}>
          <div className="modal" style={{ width: 'min(520px, 100%)' }}>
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
        </div>
      )}
    </div>
  );
};
