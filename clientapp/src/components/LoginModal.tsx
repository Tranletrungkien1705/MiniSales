import React, { useState } from 'react';
import { Eye, EyeOff } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { VinaConsentCheckbox, submitVinaConsent, validateVinaConsentState } from '../vinacore-ui/components/VinaConsentCheckbox';

export const LoginModal: React.FC = () => {
  const { loginOpen, loginNotice, closeLogin, refreshSession, showFlash } = useAuth();
  const [email, setEmail] = useState('admin@minisso.dev');
  const [password, setPassword] = useState('');
  const [showPwd, setShowPwd] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [errMsg, setErrMsg] = useState('');
  const [consentTier1, setConsentTier1] = useState(false);
  const [consentTier2, setConsentTier2] = useState(true);
  const [consentErr, setConsentErr] = useState(false);

  if (!loginOpen) return null;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setErrMsg('');
    if (!email.trim() || !password) {
      setErrMsg('Vui lòng nhập đầy đủ email và mật khẩu.');
      return;
    }
    const consentCheck = validateVinaConsentState(consentTier1);
    if (!consentCheck.valid) {
      setConsentErr(true);
      setErrMsg(consentCheck.message || 'Vui lòng xác nhận đồng ý Mức 1 (NĐ 13/2023/NĐ-CP).');
      return;
    }
    setSubmitting(true);
    try {
      const res = await fetch('/api/auth/login', {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: email.trim(), password }),
      });
      const data = await res.json().catch(() => ({}));
      if (!res.ok) {
        setErrMsg(data?.error || 'Sai email hoặc mật khẩu.');
        return;
      }
      const sess = await refreshSession();
      await submitVinaConsent('', {
        email: email.trim(),
        fullName: sess.name || email.trim(),
        role: sess.roles?.[0] || 'TVBH',
        systemCode: 'MiniSales',
        consentProfileAndLogin: consentTier1,
        consentPreferencesAndAiHistory: consentTier2,
      }).catch(() => {});
      closeLogin();
      showFlash(true, `Xin chào ${sess.name || email}!`);
    } catch {
      setErrMsg('Không thể kết nối máy chủ xác thực.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="modal-bg" onClick={(e) => { if (e.target === e.currentTarget) closeLogin(); }}>
      <div className="modal login-modal" role="dialog" aria-modal="true">
        <div className="login-hero">
          <div className="login-hero-mark">MS</div>
          <div style={{ flex: 1 }}>
            <h2 style={{ margin: 0, fontSize: 16, fontWeight: 800 }}>Đăng nhập MiniSales</h2>
            <div className="muted" style={{ fontSize: 12 }}>Xác thực tài khoản doanh nghiệp qua MiniSSO</div>
          </div>
          <button type="button" className="btn xs gray" onClick={closeLogin}>Đóng</button>
        </div>
        <form className="modal-body" onSubmit={handleSubmit}>
          <div style={{ marginBottom: 12 }}>
            <label htmlFor="loginEmail">Email tài khoản *</label>
            <input
              id="loginEmail"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="admin@minisso.dev"
              required
            />
          </div>
          <div>
            <label htmlFor="loginPassword">Mật khẩu *</label>
            <div className="pwd-wrap">
              <input
                id="loginPassword"
                type={showPwd ? 'text' : 'password'}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="Admin@123"
                required
              />
              <button
                type="button"
                className="pwd-toggle"
                onClick={() => setShowPwd((v) => !v)}
                aria-label="Hiện hoặc ẩn mật khẩu"
              >
                {showPwd ? <EyeOff size={16} /> : <Eye size={16} />}
              </button>
            </div>
          </div>

          <div className="muted" style={{ marginTop: 8, fontSize: 11.5 }}>
            Tài khoản mẫu: <span className="mono">admin@minisso.dev</span> / <span className="mono">Admin@123</span>
          </div>

          <div style={{ marginTop: 12 }}>
            <VinaConsentCheckbox
              consentProfileAndLogin={consentTier1}
              consentPreferencesAndAiHistory={consentTier2}
              onChangeTier1={(v: boolean) => { setConsentTier1(v); if (v) setConsentErr(false); }}
              onChangeTier2={setConsentTier2}
              showError={consentErr}
              disabled={submitting}
            />
          </div>

          {(errMsg || loginNotice) && (
            <div className="flash err" style={{ marginTop: 10, marginBottom: 0 }}>
              <span>{errMsg || loginNotice}</span>
            </div>
          )}

          <div style={{ marginTop: 16, display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10 }}>
            <span className="muted" style={{ fontSize: 11.5 }}>Hỗ trợ SSO doanh nghiệp</span>
            <button type="submit" className="btn" disabled={submitting || !consentTier1} style={{ minWidth: 130 }}>
              {submitting ? 'Đang xác thực...' : 'Đăng nhập'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
