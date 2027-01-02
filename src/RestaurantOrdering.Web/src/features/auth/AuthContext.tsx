import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';
import { apiFetch, configureAuthHandlers } from '../../shared/api/client';
import type { AuthResponseDto, CurrentUserDto } from '../../shared/types/api';

const SESSION_STORAGE_KEY = 'ro_web_session';

interface StoredSession {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  user: CurrentUserDto;
}

interface AuthContextValue {
  user: CurrentUserDto | null;
  isAuthenticated: boolean;
  isInitializing: boolean;
  login: (email: string, password: string) => Promise<void>;
  applyAuthSession: (response: AuthResponseDto) => void;
  updateUserProfile: (profile: CurrentUserDto) => void;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

function readStoredSession(): StoredSession | null {
  try {
    const raw = sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!raw) {
      return null;
    }
    return JSON.parse(raw) as StoredSession;
  } catch {
    return null;
  }
}

function writeStoredSession(session: StoredSession | null): void {
  try {
    if (!session) {
      sessionStorage.removeItem(SESSION_STORAGE_KEY);
    } else {
      sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(session));
    }
  } catch {
    // Ignore storage failures in restricted browser modes.
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<StoredSession | null>(() => readStoredSession());
  const [isInitializing, setIsInitializing] = useState<boolean>(() => readStoredSession() !== null);
  const sessionRef = useRef<StoredSession | null>(session);
  const refreshPromiseRef = useRef<Promise<string | null> | null>(null);

  sessionRef.current = session;

  const updateSession = useCallback((next: StoredSession | null) => {
    sessionRef.current = next;
    setSession(next);
    writeStoredSession(next);
  }, []);

  const refreshSession = useCallback(async (): Promise<string | null> => {
    const current = sessionRef.current;
    if (!current?.refreshToken) {
      return null;
    }

    if (refreshPromiseRef.current) {
      return refreshPromiseRef.current;
    }

    const promise = (async () => {
      try {
        const refreshed = await apiFetch<AuthResponseDto>('/api/v1/auth/refresh', {
          method: 'POST',
          skipAuth: true,
          body: JSON.stringify({ refreshToken: current.refreshToken }),
        });
        updateSession(refreshed);
        return refreshed.accessToken;
      } catch {
        updateSession(null);
        return null;
      } finally {
        refreshPromiseRef.current = null;
      }
    })();

    refreshPromiseRef.current = promise;
    return promise;
  }, [updateSession]);

  useEffect(() => {
    configureAuthHandlers({
      getAccessToken: () => sessionRef.current?.accessToken ?? null,
      refreshSession,
    });

    return () => configureAuthHandlers(null);
  }, [refreshSession]);

  useEffect(() => {
    let active = true;
    async function verifyStoredSession() {
      if (!sessionRef.current) {
        setIsInitializing(false);
        return;
      }
      try {
        const profile = await apiFetch<CurrentUserDto>('/api/v1/auth/me');
        if (active && sessionRef.current) {
          updateSession({ ...sessionRef.current, user: profile });
        }
      } catch {
        if (active) {
          updateSession(null);
        }
      } finally {
        if (active) {
          setIsInitializing(false);
        }
      }
    }

    void verifyStoredSession();
    return () => {
      active = false;
    };
  }, [updateSession]);

  const login = useCallback(
    async (email: string, password: string) => {
      const response = await apiFetch<AuthResponseDto>('/api/v1/auth/login', {
        method: 'POST',
        skipAuth: true,
        body: JSON.stringify({ email, password }),
      });
      updateSession(response);
    },
    [updateSession],
  );

  const logout = useCallback(async () => {
    const currentRefreshToken = sessionRef.current?.refreshToken;
    try {
      if (currentRefreshToken && sessionRef.current?.accessToken) {
        await apiFetch<void>('/api/v1/auth/logout', {
          method: 'POST',
          body: JSON.stringify({ refreshToken: currentRefreshToken, revokeAllSessions: false }),
        });
      }
    } catch {
      // Clear local session regardless of server logout errors.
    } finally {
      updateSession(null);
    }
  }, [updateSession]);

  const updateUserProfile = useCallback(
    (profile: CurrentUserDto) => {
      if (!sessionRef.current) {
        return;
      }
      updateSession({ ...sessionRef.current, user: profile });
    },
    [updateSession],
  );

  const value = useMemo<AuthContextValue>(
    () => ({
      user: session?.user ?? null,
      isAuthenticated: session !== null,
      isInitializing,
      login,
      applyAuthSession: updateSession,
      updateUserProfile,
      logout,
    }),
    [session, isInitializing, login, updateSession, updateUserProfile, logout],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used inside AuthProvider.');
  }
  return context;
}
