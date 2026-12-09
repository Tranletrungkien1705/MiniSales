import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { apiFetch } from '../api/client';

export interface SessionInfo {
  authenticated: boolean;
  name: string | null;
  email: string | null;
  tenant?: string | null;
  roles: string[];
  ssoAuthority?: string;
  ssoLoginUrl?: string;
  ssoRegisterUrl?: string;
  ssoPortalUrl?: string;
  checked?: boolean;
}

const DEFAULT_SESSION: SessionInfo = {
  checked: false,
  authenticated: false,
  name: null,
  email: null,
  tenant: null,
  roles: [],
  ssoAuthority: 'https://minisso.onrender.com',
  ssoLoginUrl: '/api/auth/sso/login',
  ssoRegisterUrl: 'https://minisso.onrender.com/register',
  ssoPortalUrl: 'https://minisso.onrender.com/portal',
};

interface AuthContextValue {
  session: SessionInfo;
  ssoError: string;
  loadingSession: boolean;
  startSsoLogin: () => void;
  openLogin: (notice?: string) => void;
  refreshSession: () => Promise<SessionInfo>;
  logout: () => Promise<void>;
  flash: { ok: boolean; text: string } | null;
  showFlash: (ok: boolean, text: string) => void;
  clearFlash: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [session, setSession] = useState<SessionInfo>(DEFAULT_SESSION);
  const [loadingSession, setLoadingSession] = useState(true);
  const [ssoError, setSsoError] = useState<string>(() => {
    try {
      return new URLSearchParams(window.location.search).get('sso_error') || '';
    } catch {
      return '';
    }
  });
  const [flash, setFlash] = useState<{ ok: boolean; text: string } | null>(null);

  const showFlash = useCallback((ok: boolean, text: string) => {
    setFlash({ ok, text });
    window.setTimeout(() => {
      setFlash((curr) => (curr?.text === text ? null : curr));
    }, 5500);
  }, []);

  const clearFlash = useCallback(() => setFlash(null), []);

  const startSsoLogin = useCallback(() => {
    const returnTo = `${window.location.pathname}${window.location.search}`;
    const base = session?.ssoLoginUrl || '/api/auth/sso/login';
    window.location.assign(`${base}?returnTo=${encodeURIComponent(returnTo)}`);
  }, [session?.ssoLoginUrl]);

  const refreshSession = useCallback(async () => {
    try {
      const s = await apiFetch<SessionInfo>('/api/auth/session');
      const merged = { ...DEFAULT_SESSION, ...s, checked: true };
      setSession(merged);
      return merged;
    } catch {
      const fallback = { ...DEFAULT_SESSION, checked: true };
      setSession(fallback);
      return fallback;
    } finally {
      setLoadingSession(false);
    }
  }, []);

  useEffect(() => {
    const params = new URLSearchParams(window.location.search);
    const ssoErr = params.get('sso_error');
    if (ssoErr) {
      setSsoError(ssoErr);
      showFlash(false, `Đăng nhập tập trung MiniSSO chưa hoàn tất (${ssoErr}). Vui lòng bấm Đăng nhập MiniSSO để thử lại.`);
      params.delete('sso_error');
      const clean = `${window.location.pathname}${params.toString() ? `?${params}` : ''}`;
      window.history.replaceState({}, '', clean);
    }
    void refreshSession();
  }, [refreshSession, showFlash]);

  const openLogin = useCallback((notice?: string) => {
    setSession((prev) => ({ ...prev, authenticated: false }));
    showFlash(false, notice || 'Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại qua MiniSSO.');
  }, [showFlash]);

  const logout = useCallback(async () => {
    let ssoLogoutUrl: string | null = null;
    try {
      const res = await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' });
      const data = await res.json().catch(() => ({}));
      ssoLogoutUrl = data?.ssoLogoutUrl || null;
    } catch { /* ignore */ }
    setSession({ ...DEFAULT_SESSION, checked: true });
    if (ssoLogoutUrl) {
      window.location.assign(ssoLogoutUrl);
    }
  }, []);

  return (
    <AuthContext.Provider
      value={{
        session,
        ssoError,
        loadingSession,
        startSsoLogin,
        openLogin,
        refreshSession,
        logout,
        flash,
        showFlash,
        clearFlash,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
