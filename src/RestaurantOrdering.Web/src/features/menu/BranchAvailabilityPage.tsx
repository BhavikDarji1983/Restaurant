import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useParams } from 'react-router-dom';
import { apiFetch } from '../../shared/api/client';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import type { BranchMenuItemAvailabilityDto } from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';

export function BranchAvailabilityPage() {
  const { branchId = '' } = useParams();
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();

  const canManage =
    user?.roles.some((r) => r === 'TenantOwner' || r === 'BranchManager' || r === 'PlatformAdmin') ??
    false;

  const availabilityQuery = useQuery({
    queryKey: ['branch', branchId, 'menu', 'availability'],
    queryFn: () =>
      apiFetch<BranchMenuItemAvailabilityDto[]>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/menu/availability`,
      ),
    enabled: Boolean(tenantId && branchId),
  });

  const toggleMutation = useMutation({
    mutationFn: (item: BranchMenuItemAvailabilityDto) =>
      apiFetch<BranchMenuItemAvailabilityDto>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/menu/items/${item.menuItemId}/availability`,
        {
          method: 'PUT',
          body: JSON.stringify({
            isAvailable: !item.isAvailable,
            dailyStockLimit: item.dailyStockLimit,
            branchPriceOverride: item.branchPriceOverride,
            unavailableReason: !item.isAvailable ? null : 'Out of stock',
          }),
        },
      ),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'menu', 'availability'] });
    },
  });

  return (
    <section aria-labelledby="branch-avail-heading">
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <div>
            <h1 id="branch-avail-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Branch Menu Availability
            </h1>
            <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>
              Branch ID: <code>{branchId}</code>
            </p>
          </div>
          <Link to="/dashboard" className="btn" style={{ textDecoration: 'none' }}>
            Back to Workspace
          </Link>
        </div>
      </div>

      {availabilityQuery.isLoading ? (
        <LoadingState title="Loading branch menu availability..." />
      ) : availabilityQuery.isError ? (
        <ErrorState
          title="Unable to load availability"
          description={availabilityQuery.error.message}
          onRetry={() => void availabilityQuery.refetch()}
        />
      ) : !availabilityQuery.data || availabilityQuery.data.length === 0 ? (
        <EmptyState
          title="No menu items found"
          description="Add menu items under the restaurant menu catalog first."
        />
      ) : (
        <div className="card">
          <div className="meta-grid" style={{ marginTop: 0 }}>
            {availabilityQuery.data.map((item) => (
              <div className="meta-item" key={item.menuItemId}>
                <div className="meta-label">{item.categoryName}</div>
                <div className="meta-value">{item.itemName}</div>
                <div style={{ margin: '6px 0' }}>
                  <span className={`badge ${item.isAvailable ? 'badge-success' : 'badge-error'}`}>
                    {item.isAvailable ? 'Available' : item.unavailableReason ?? 'Unavailable'}
                  </span>
                </div>
                {canManage ? (
                  <button
                    type="button"
                    className="btn"
                    disabled={toggleMutation.isPending}
                    onClick={() => toggleMutation.mutate(item)}
                  >
                    {item.isAvailable ? 'Mark Sold Out' : 'Mark Available'}
                  </button>
                ) : null}
              </div>
            ))}
          </div>
        </div>
      )}
    </section>
  );
}
