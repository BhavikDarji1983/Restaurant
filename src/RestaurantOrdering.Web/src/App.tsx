import { useEffect, useState } from 'react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter, NavLink, Route, Routes } from 'react-router-dom';
import { AuthProvider, useAuth } from './features/auth/AuthContext';
import { LoginPage } from './features/auth/LoginPage';
import { ProtectedRoute } from './features/auth/ProtectedRoute';
import { RegisterPage } from './features/auth/RegisterPage';
import { DashboardPage } from './features/dashboard/DashboardPage';
import { KitchenDisplayPage } from './features/kitchen/KitchenDisplayPage';
import { BranchAvailabilityPage } from './features/menu/BranchAvailabilityPage';
import { MenuManagementPage } from './features/menu/MenuManagementPage';
import { CartProvider } from './features/ordering/CartContext';
import { ScanQrPage } from './features/ordering/ScanQrPage';
import { BranchOrdersPage } from './features/orders/BranchOrdersPage';
import { BranchPaymentsPage } from './features/payments/BranchPaymentsPage';
import { ProfilePage } from './features/profile/ProfilePage';
import { ReportsPage } from './features/reports/ReportsPage';
import { SettingsPage } from './features/settings/SettingsPage';
import { SystemStatusPage } from './features/system/SystemStatusPage';
import { TablesQrPage } from './features/tables/TablesQrPage';
import { BrandBadge } from './shared/components/BrandBadge';
import { RoleBadgeList } from './shared/components/RoleBadge';
import { useActiveBranding } from './shared/hooks/useActiveBranding';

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
  const branding = useActiveBranding();

  return (
    <div className="app-shell">
      {!isOnline ? (
        <div className="offline-banner" role="status">
          You are offline. Live API checks and orders require connectivity.
        </div>
      ) : null}
      <header className="app-header">
        <NavLink to="/" className="app-brand">
          {branding ? (
            <BrandBadge
              displayName={branding.displayName}
              logoUrl={branding.logoUrl}
              primaryColorHex={branding.primaryColorHex}
              size={34}
            />
          ) : (
            'RestaurantOrdering SaaS'
          )}
        </NavLink>
        <nav className="app-nav" aria-label="Primary navigation">
          <NavLink to="/" end>
            System Status
          </NavLink>
          <NavLink to="/scan">Table QR</NavLink>
          {isAuthenticated && user ? (
            <>
              <NavLink to="/dashboard">Workspace</NavLink>
              <NavLink
                to="/profile"
                className="header-user-pill"
                title={`Edit profile — ${user.fullName || user.email} (${user.email}) — Roles: ${user.roles.join(', ') || 'None'}`}
              >
                <span className="header-user-meta">
                  <span className="header-user-name">{user.fullName?.trim() || user.email}</span>
                  {user.fullName?.trim() &&
                  user.fullName.trim().toLowerCase() !== user.email.trim().toLowerCase() ? (
                    <span className="header-user-email">{user.email}</span>
                  ) : null}
                </span>
                <RoleBadgeList roles={user.roles} compact />
              </NavLink>
            </>
          ) : (
            <>
              <NavLink to="/register">Register Restaurant</NavLink>
              <NavLink to="/login">Sign In</NavLink>
            </>
          )}
        </nav>
      </header>
      <main className="app-main">
        <Routes>
          <Route path="/" element={<SystemStatusPage />} />
          <Route path="/scan" element={<ScanQrPage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route
            path="/dashboard"
            element={
              <ProtectedRoute>
                <DashboardPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/branches/:branchId/orders"
            element={
              <ProtectedRoute>
                <BranchOrdersPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/branches/:branchId/kitchen"
            element={
              <ProtectedRoute>
                <KitchenDisplayPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/branches/:branchId/payments"
            element={
              <ProtectedRoute>
                <BranchPaymentsPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/branches/:branchId/tables"
            element={
              <ProtectedRoute>
                <TablesQrPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/branches/:branchId/menu"
            element={
              <ProtectedRoute>
                <BranchAvailabilityPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/restaurants/:restaurantId/menu"
            element={
              <ProtectedRoute>
                <MenuManagementPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/reports"
            element={
              <ProtectedRoute>
                <ReportsPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/settings"
            element={
              <ProtectedRoute>
                <SettingsPage />
              </ProtectedRoute>
            }
          />
          <Route
            path="/profile"
            element={
              <ProtectedRoute>
                <ProfilePage />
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
        <CartProvider>
          <BrowserRouter>
            <AppShell />
          </BrowserRouter>
        </CartProvider>
      </AuthProvider>
    </QueryClientProvider>
  );
}

export default App;
