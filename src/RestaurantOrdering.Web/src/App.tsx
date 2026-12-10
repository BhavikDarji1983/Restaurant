import { useEffect, useState } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter, NavLink, Route, Routes } from 'react-router-dom';
import { AuthProvider, useAuth } from './features/auth/AuthContext';
import { LoginPage } from './features/auth/LoginPage';
import { ProtectedRoute } from './features/auth/ProtectedRoute';
import { DashboardPage } from './features/dashboard/DashboardPage';
import { SystemStatusPage } from './features/system/SystemStatusPage';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 15_000,
      refetchOnWindowFocus: false,
    },
  },
});

function useOnlineStatus(): boolean {
  const [isOnline, setIsOnline] = useState<boolean>(() =>
    typeof navigator !== 'undefined' ? navigator.onLine : true,
  );

  useEffect(() => {
    const handleOnline = () => setIsOnline(true);
    const handleOffline = () => setIsOnline(false);

    window.addEventListener('online', handleOnline);
    window.addEventListener('offline', handleOffline);

    return () => {
      window.removeEventListener('online', handleOnline);
      window.removeEventListener('offline', handleOffline);
    };
  }, []);

  return isOnline;
}

function AppShell() {
  const isOnline = useOnlineStatus();
  const { isAuthenticated, user } = useAuth();

  return (
    <div className="app-shell">
      {!isOnline ? (
        <div className="offline-banner" role="status">
          You are offline. Live API checks and orders require connectivity.
        </div>
      ) : null}
      <header className="app-header">
        <NavLink to="/" className="app-brand">
          RestaurantOrdering SaaS
        </NavLink>
        <nav className="app-nav" aria-label="Primary navigation">
          <NavLink to="/" end>
            System Status
          </NavLink>
          {isAuthenticated ? (
            <NavLink to="/dashboard">
              Workspace ({user?.fullName ?? 'Account'})
            </NavLink>
          ) : (
            <NavLink to="/login">Sign In</NavLink>
          )}
        </nav>
      </header>
      <main className="app-main">
        <Routes>
          <Route path="/" element={<SystemStatusPage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route
            path="/dashboard"
            element={
              <ProtectedRoute>
                <DashboardPage />
              </ProtectedRoute>
            }
          />
        </Routes>
      </main>
    </div>
  );
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <BrowserRouter>
          <AppShell />
        </BrowserRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}

export default App;
