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
import { apiFetch, configureMobileAuthHandlers } from '../api/client';
import type { AuthResponseDto, CurrentUserDto } from '../types/api';
import { clearStoredSession, loadStoredSession, saveStoredSession } from './tokenStorage';

interface AuthContextValue {
  user: CurrentUserDto | null;
  isAuthenticated: boolean;
  isInitializing: boolean;
  login: (email: string, password: string) => Promise<void>;
  updateUserProfile: (profile: CurrentUserDto) => Promise<void>;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthResponseDto | null>(null);
  const [isInitializing, setIsInitializing] = useState(true);
  const sessionRef = useRef<AuthResponseDto | null>(null);
  const refreshPromiseRef = useRef<Promise<string | null> | null>(null);

  const persistSession = useCallback(async (next: AuthResponseDto | null) => {
    sessionRef.current = next;
    setSession(next);
    if (next) {
      await saveStoredSession(next);
    } else {
      await clearStoredSession();
    }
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
        await persistSession(refreshed);
        return refreshed.accessToken;
      } catch {
        await persistSession(null);
        return null;
      } finally {
        refreshPromiseRef.current = null;
      }
    })();

    refreshPromiseRef.current = promise;
    return promise;
  }, [persistSession]);

  useEffect(() => {
    configureMobileAuthHandlers({
      getAccessToken: () => sessionRef.current?.accessToken ?? null,
      refreshSession,
    });

    return () => configureMobileAuthHandlers(null);
  }, [refreshSession]);

  useEffect(() => {
    let active = true;

    async function bootstrap() {
      const stored = await loadStoredSession();
      if (!active) {
        return;
      }

      if (!stored) {
        setIsInitializing(false);
        return;
      }

      sessionRef.current = stored;
      setSession(stored);

      try {
        const profile = await apiFetch<CurrentUserDto>('/api/v1/auth/me');
        if (active && sessionRef.current) {
          await persistSession({ ...sessionRef.current, user: profile });
        }
      } catch {
        if (active) {
          await persistSession(null);
        }
      } finally {
        if (active) {
          setIsInitializing(false);
        }
      }
    }

    void bootstrap();
    return () => {
      active = false;
    };
  }, [persistSession]);

  const login = useCallback(
    async (email: string, password: string) => {
      const response = await apiFetch<AuthResponseDto>('/api/v1/auth/login', {
        method: 'POST',
        skipAuth: true,
        body: JSON.stringify({ email, password }),
      });
      await persistSession(response);
    },
    [persistSession],
  );

  const logout = useCallback(async () => {
    const refreshToken = sessionRef.current?.refreshToken;
    try {
      if (refreshToken && sessionRef.current?.accessToken) {
        await apiFetch<void>('/api/v1/auth/logout', {
          method: 'POST',
          body: JSON.stringify({ refreshToken, revokeAllSessions: false }),
        });
      }
    } catch {
      // Clear local SecureStore session even if API is offline.
    } finally {
      await persistSession(null);
    }
  }, [persistSession]);

  const updateUserProfile = useCallback(
    async (profile: CurrentUserDto) => {
      if (!sessionRef.current) {
        return;
      }
      await persistSession({ ...sessionRef.current, user: profile });
    },
    [persistSession],
  );

  const value = useMemo<AuthContextValue>(
    () => ({
      user: session?.user ?? null,
      isAuthenticated: session !== null,
      isInitializing,
      login,
      updateUserProfile,
      logout,
    }),
    [session, isInitializing, login, updateUserProfile, logout],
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
