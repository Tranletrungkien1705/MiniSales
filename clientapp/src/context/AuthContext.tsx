import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { apiFetch } from '../api/client';

export interface SessionInfo {
  authenticated: boolean;
  name: string | null;
  email: string | null;
  roles: string[];
}

interface AuthContextValue {
  session: SessionInfo;
  loadingSession: boolean;
  loginOpen: boolean;
  loginNotice: string;
  openLogin: (notice?: string) => void;
  closeLogin: () => void;
  refreshSession: () => Promise<SessionInfo>;
  logout: () => Promise<void>;
  flash: { ok: boolean; text: string } | null;
  showFlash: (ok: boolean, text: string) => void;
  clearFlash: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [session, setSession] = useState<SessionInfo>({ authenticated: false, name: null, email: null, roles: [] });
  const [loadingSession, setLoadingSession] = useState(true);
  const [loginOpen, setLoginOpen] = useState(false);
  const [loginNotice, setLoginNotice] = useState('');
  const [flash, setFlash] = useState<{ ok: boolean; text: string } | null>(null);

  const showFlash = useCallback((ok: boolean, text: string) => {
    setFlash({ ok, text });
    window.setTimeout(() => {
      setFlash((curr) => (curr?.text === text ? null : curr));
    }, 5500);
  }, []);

  const clearFlash = useCallback(() => setFlash(null), []);

  const refreshSession = useCallback(async () => {
    try {
      const s = await apiFetch<SessionInfo>('/api/auth/session');
      setSession(s);
      return s;
    } catch {
      const empty: SessionInfo = { authenticated: false, name: null, email: null, roles: [] };
      setSession(empty);
      return empty;
    } finally {
      setLoadingSession(false);
    }
  }, []);

  useEffect(() => {
    void refreshSession();
  }, [refreshSession]);

  const openLogin = useCallback((notice = '') => {
    setLoginNotice(notice);
    setLoginOpen(true);
  }, []);

  const closeLogin = useCallback(() => {
    setLoginOpen(false);
    setLoginNotice('');
  }, []);

  const logout = useCallback(async () => {
    try {
      await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' });
    } catch { /* ignore */ }
    setSession({ authenticated: false, name: null, email: null, roles: [] });
    setLoginOpen(true);
  }, []);

  return (
    <AuthContext.Provider
      value={{
        session,
        loadingSession,
        loginOpen,
        loginNotice,
        openLogin,
        closeLogin,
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
