import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { apiFetch } from '../../shared/api/client';
import { BrandBadge } from '../../shared/components/BrandBadge';
import { RoleBadgeList } from '../../shared/components/RoleBadge';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import { useActiveBranding } from '../../shared/hooks/useActiveBranding';
import type { BranchSummaryDto, StaffMemberDto } from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';
import { CreateStaffForm } from './CreateStaffForm';

export function DashboardPage() {
  const { user, logout } = useAuth();
  const queryClient = useQueryClient();
  const branding = useActiveBranding();
  const [selectedBranchId, setSelectedBranchId] = useState<string>('');
  const [showCreateStaff, setShowCreateStaff] = useState(false);
  const [isLoggingOut, setIsLoggingOut] = useState(false);

  const canManageStaff =
    user?.roles.some((r) => r === 'TenantOwner' || r === 'BranchManager' || r === 'PlatformAdmin') ??
    false;
  const canCreateStaff =
    user?.roles.some((r) => r === 'TenantOwner' || r === 'PlatformAdmin') ?? false;

  const branchesQuery = useQuery({
    queryKey: ['tenant', user?.tenantId, 'branches'],
    queryFn: () => apiFetch<BranchSummaryDto[]>(`/api/v1/tenants/${user!.tenantId}/branches`),
    enabled: Boolean(user?.tenantId),
  });

  const activeBranchId = selectedBranchId || branchesQuery.data?.[0]?.id || '';

  const staffQuery = useQuery({
    queryKey: ['tenant', user?.tenantId, 'branch', activeBranchId, 'staff'],
    queryFn: () =>
      apiFetch<StaffMemberDto[]>(
        `/api/v1/tenants/${user!.tenantId}/branches/${activeBranchId}/staff`,
      ),
    enabled: Boolean(user?.tenantId && activeBranchId && canManageStaff),
  });

  if (!user) {
    return null;
  }

  return (
    <section aria-labelledby="dashboard-heading">
      <div className="card">
        <div
          style={{
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
            flexWrap: 'wrap',
            gap: '1rem',
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 14, flexWrap: 'wrap' }}>
            <BrandBadge
              displayName={branding?.displayName || user.tenantName || 'Workspace & Tenant Access'}
              logoUrl={branding?.logoUrl}
              primaryColorHex={branding?.primaryColorHex}
              subtitle={
                user.fullName?.trim() &&
                user.fullName.trim().toLowerCase() !== user.email.trim().toLowerCase()
                  ? `Signed in as ${user.fullName} (${user.email})`
                  : `Signed in as ${user.email}`
              }
              size={52}
            />
            <RoleBadgeList roles={user.roles} />
            <h1 id="dashboard-heading" style={{ position: 'absolute', width: 1, height: 1, overflow: 'hidden', clipPath: 'inset(50%)' }}>
              Workspace & Tenant Access
            </h1>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <Link to="/profile" className="btn" style={{ textDecoration: 'none' }}>
              Edit Profile
            </Link>
            {canManageStaff ? (
              <>
                <Link to="/reports" className="btn" style={{ textDecoration: 'none' }}>
                  Reports & CSV
                </Link>
                <Link to="/settings" className="btn" style={{ textDecoration: 'none' }}>
                  Settings & Branding
                </Link>
              </>
            ) : null}
            <button
              type="button"
              className="btn"
              disabled={isLoggingOut}
              onClick={() => {
                setIsLoggingOut(true);
                void logout().finally(() => setIsLoggingOut(false));
              }}
            >
              {isLoggingOut ? 'Signing out...' : 'Sign Out'}
            </button>
          </div>
        </div>

        <div className="meta-grid">
          <div className="meta-item">
            <div className="meta-label">Tenant</div>
            <div className="meta-value">{user.tenantName ?? 'Platform Scope'}</div>
          </div>
          <div className="meta-item">
            <div className="meta-label">Roles</div>
            <div className="meta-value">
              <RoleBadgeList roles={user.roles} />
            </div>
          </div>
          <div className="meta-item">
            <div className="meta-label">Assigned Branches</div>
            <div className="meta-value">{user.assignedBranches.length}</div>
          </div>
        </div>
      </div>

      {user.tenantId ? (
        <>
          <h2 style={{ fontSize: '1.1rem', marginTop: '1.5rem' }}>Accessible Branches</h2>
          {branchesQuery.isLoading ? (
            <LoadingState title="Loading branches..." />
          ) : branchesQuery.isError ? (
            <ErrorState
              title="Failed to load branches"
              description={branchesQuery.error.message}
              onRetry={() => void branchesQuery.refetch()}
            />
          ) : !branchesQuery.data || branchesQuery.data.length === 0 ? (
            <EmptyState
              title="No Accessible Branches"
              description="Ask your tenant owner to assign you to a restaurant branch."
            />
          ) : (
            <div className="card">
              <div className="meta-grid" style={{ marginTop: 0 }}>
                {branchesQuery.data.map((branch) => (
                  <div className="meta-item" key={branch.id}>
                    <div className="meta-label">{branch.code}</div>
                    <div className="meta-value">{branch.name}</div>
                    <div style={{ marginTop: 8, display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                      <Link
                        to={`/branches/${branch.id}/orders`}
                        className="btn"
                        style={{ padding: '0.35rem 0.75rem', fontSize: '0.85rem', textDecoration: 'none' }}
                      >
                        Orders Console
                      </Link>
                      <Link
                        to={`/branches/${branch.id}/kitchen`}
                        className="btn"
                        style={{ padding: '0.35rem 0.75rem', fontSize: '0.85rem', textDecoration: 'none' }}
                      >
                        Kitchen Display
                      </Link>
                      <Link
                        to={`/branches/${branch.id}/payments`}
                        className="btn"
                        style={{ padding: '0.35rem 0.75rem', fontSize: '0.85rem', textDecoration: 'none' }}
                      >
                        Payments
                      </Link>
                      <Link
                        to={`/branches/${branch.id}/tables`}
                        className="btn"
                        style={{ padding: '0.35rem 0.75rem', fontSize: '0.85rem', textDecoration: 'none' }}
                      >
                        Tables & QR
                      </Link>
                      <Link
                        to={`/restaurants/${branch.restaurantId}/menu`}
                        className="btn"
                        style={{ padding: '0.35rem 0.75rem', fontSize: '0.85rem', textDecoration: 'none' }}
                      >
                        Menu Catalog
                      </Link>
                      <Link
                        to={`/branches/${branch.id}/menu`}
                        className="btn"
                        style={{ padding: '0.35rem 0.75rem', fontSize: '0.85rem', textDecoration: 'none' }}
                      >
                        Availability
                      </Link>
                      {canManageStaff ? (
                        <button
                          type="button"
                          className="btn"
                          style={{ padding: '0.35rem 0.75rem', fontSize: '0.85rem' }}
                          onClick={() => setSelectedBranchId(branch.id)}
                        >
                          {activeBranchId === branch.id ? 'Viewing Staff' : 'View Staff'}
                        </button>
                      ) : null}
                    </div>
                  </div>
                ))}
              </div>
            </div>
          )}

          {canManageStaff && activeBranchId ? (
            <>
              <div
                style={{
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  gap: '0.75rem',
                  flexWrap: 'wrap',
                  marginTop: '1.5rem',
                  marginBottom: '0.5rem',
                }}
              >
                <h2 style={{ fontSize: '1.1rem', margin: 0 }}>Branch Staff</h2>
                {canCreateStaff ? (
                  <button
                    type="button"
                    className="btn"
                    style={{ padding: '0.4rem 0.85rem', fontSize: '0.85rem' }}
                    onClick={() => setShowCreateStaff((prev) => !prev)}
                  >
                    {showCreateStaff ? 'Hide Form' : '+ Add Staff Member'}
                  </button>
                ) : null}
              </div>

              {canCreateStaff && showCreateStaff && branchesQuery.data ? (
                <CreateStaffForm
                  tenantId={user.tenantId}
                  branches={branchesQuery.data}
                  defaultBranchId={activeBranchId}
                  onCancel={() => setShowCreateStaff(false)}
                  onCreated={() => {
                    void queryClient.invalidateQueries({
                      queryKey: ['tenant', user.tenantId, 'branch'],
                    });
                  }}
                />
              ) : null}

              {staffQuery.isLoading ? (
                <LoadingState title="Loading branch staff..." />
              ) : staffQuery.isError ? (
                <ErrorState
                  title="Failed to load branch staff"
                  description={staffQuery.error.message}
                  onRetry={() => void staffQuery.refetch()}
                />
              ) : !staffQuery.data || staffQuery.data.length === 0 ? (
                <EmptyState
                  title="No Staff Assigned"
                  description={
                    canCreateStaff
                      ? 'Use "+ Add Staff Member" above to create a Branch Manager, Staff, or Kitchen Staff login.'
                      : 'No staff members are currently assigned to this branch.'
                  }
                />
              ) : (
                <div className="card">
                  <div className="meta-grid" style={{ marginTop: 0 }}>
                    {staffQuery.data.map((member) => (
                      <div className="meta-item" key={member.userId}>
                        <RoleBadgeList roles={member.roles} compact />
                        <div className="meta-value" style={{ marginTop: 6 }}>
                          {member.fullName}
                        </div>
                        <div style={{ color: 'var(--color-text-muted)', fontSize: '0.875rem' }}>
                          {member.email}
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </>
          ) : null}
        </>
      ) : null}
    </section>
  );
}
