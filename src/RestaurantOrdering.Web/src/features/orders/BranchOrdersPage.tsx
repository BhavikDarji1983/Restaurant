import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { apiFetch } from '../../shared/api/client';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import { useBranchOrderHub } from '../../shared/realtime/useOrderHub';
import type {
  OrderDetailDto,
  OrderStatus,
  OrderSummaryDto,
  PagedResultDto,
  PaymentDto,
} from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';

const STATUS_OPTIONS: Array<'' | OrderStatus> = [
  '',
  'Pending',
  'Confirmed',
  'Preparing',
  'Ready',
  'Served',
  'Completed',
  'Cancelled',
  'Rejected',
];

export function BranchOrdersPage() {
  const { branchId = '' } = useParams();
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();

  const [statusFilter, setStatusFilter] = useState<'' | OrderStatus>('');
  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [selectedOrderId, setSelectedOrderId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  useEffect(() => {
    const timer = setTimeout(() => setDebouncedSearch(searchInput), 250);
    return () => clearTimeout(timer);
  }, [searchInput]);

  const realtimeStatus = useBranchOrderHub({
    tenantId,
    branchId,
    enabled: Boolean(tenantId && branchId),
    onOrderEvent: (evt) => {
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'orders'] });
      if (selectedOrderId === evt.orderId) {
        void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'order', evt.orderId] });
      }
    },
    onReconnect: () => {
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'orders'] });
      if (selectedOrderId) {
        void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'order', selectedOrderId] });
      }
    },
  });

  const ordersQuery = useQuery({
    queryKey: ['branch', branchId, 'orders', statusFilter, debouncedSearch],
    queryFn: () => {
      const params = new URLSearchParams({ page: '1', pageSize: '50' });
      if (statusFilter) params.set('status', statusFilter);
      if (debouncedSearch.trim()) params.set('search', debouncedSearch.trim());
      return apiFetch<PagedResultDto<OrderSummaryDto>>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/orders?${params.toString()}`,
      );
    },
    enabled: Boolean(tenantId && branchId),
  });

  const detailQuery = useQuery({
    queryKey: ['branch', branchId, 'order', selectedOrderId],
    queryFn: () =>
      apiFetch<OrderDetailDto>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/orders/${selectedOrderId}`,
      ),
    enabled: Boolean(tenantId && branchId && selectedOrderId),
  });

  const transitionMutation = useMutation({
    mutationFn: ({ orderId, targetStatus, reason }: { orderId: string; targetStatus: OrderStatus; reason?: string }) =>
      apiFetch<OrderDetailDto>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/orders/${orderId}/transition`,
        {
          method: 'POST',
          body: JSON.stringify({ targetStatus, reason: reason ?? null }),
        },
      ),
    onSuccess: (updated) => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'orders'] });
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'order', updated.id] });
    },
    onError: (err) => setActionError(err.message),
  });

  const collectCashMutation = useMutation({
    mutationFn: (orderId: string) =>
      apiFetch<PaymentDto>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/orders/${orderId}/payments/cash`,
        {
          method: 'POST',
          headers: { 'Idempotency-Key': `cash-${orderId}-${Date.now()}` },
          body: JSON.stringify({ notes: 'Collected by staff at branch' }),
        },
      ),
    onSuccess: (payment) => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'orders'] });
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'order', payment.orderId] });
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'payments'] });
    },
    onError: (err) => setActionError(err.message),
  });

  const canDoStaffTransitions =
    user?.roles.some((r) => r === 'Staff' || r === 'BranchManager' || r === 'TenantOwner' || r === 'PlatformAdmin') ??
    false;

  const canDoKitchenTransitions =
    user?.roles.some((r) => r === 'KitchenStaff' || r === 'BranchManager' || r === 'TenantOwner' || r === 'PlatformAdmin') ??
    false;

  return (
    <section aria-labelledby="branch-orders-heading">
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <div>
            <h1 id="branch-orders-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Branch Orders Console
            </h1>
            <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>
              Realtime Feed:{' '}
              <span className={`badge ${realtimeStatus === 'connected' ? 'badge-success' : 'badge-warning'}`}>
                {realtimeStatus}
              </span>
            </p>
          </div>
          <div style={{ display: 'flex', gap: 8 }}>
            <Link to={`/branches/${branchId}/kitchen`} className="btn" style={{ textDecoration: 'none' }}>
              Kitchen Display
            </Link>
            <Link to={`/branches/${branchId}/payments`} className="btn" style={{ textDecoration: 'none' }}>
              Payments
            </Link>
            <Link to="/dashboard" className="btn" style={{ textDecoration: 'none', background: '#52525b' }}>
              Workspace
            </Link>
          </div>
        </div>
      </div>

      {actionError ? (
        <div className="card" role="alert">
          <span className="badge badge-error">Transition Error</span>
          <p style={{ margin: '0.5rem 0 0' }}>{actionError}</p>
        </div>
      ) : null}

      <div className="card">
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 12 }}>
          <input
            aria-label="Search orders"
            placeholder="Search order # or table..."
            value={searchInput}
            onChange={(e) => setSearchInput(e.target.value)}
            style={{ flex: 1, minWidth: 180, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          />
          <select
            aria-label="Filter by status"
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value as '' | OrderStatus)}
            style={{ padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          >
            {STATUS_OPTIONS.map((s) => (
              <option key={s || 'all'} value={s}>
                {s || 'All Statuses'}
              </option>
            ))}
          </select>
        </div>

        {ordersQuery.isLoading ? (
          <LoadingState title="Loading branch orders..." />
        ) : ordersQuery.isError ? (
          <ErrorState
            title="Failed to load orders"
            description={ordersQuery.error.message}
            onRetry={() => void ordersQuery.refetch()}
          />
        ) : !ordersQuery.data || ordersQuery.data.items.length === 0 ? (
          <EmptyState title="No orders found" description="Incoming guest orders will appear here live." />
        ) : (
          <div className="meta-grid" style={{ marginTop: 0 }}>
            {ordersQuery.data.items.map((order) => (
              <div className="meta-item" key={order.id}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 6 }}>
                  <strong>{order.orderNumber}</strong>
                  <div style={{ display: 'flex', gap: 4 }}>
                    <span className="badge badge-warning">{order.status}</span>
                    <span
                      className={`badge ${
                        order.paymentStatus === 'Paid'
                          ? 'badge-success'
                          : order.paymentStatus === 'Failed'
                            ? 'badge-error'
                            : 'badge-warning'
                      }`}
                    >
                      {order.paymentStatus}
                    </span>
                  </div>
                </div>
                <div style={{ fontSize: '0.9rem', marginTop: 4 }}>
                  Table {order.tableNumber} • {order.itemCount} item(s) • {order.currencyCode}{' '}
                  {order.totalAmount.toFixed(2)}
                </div>
                <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)', marginTop: 4 }}>
                  Placed: {new Date(order.placedAtUtc).toLocaleTimeString()}
                </div>
                <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 8 }}>
                  <button
                    type="button"
                    className="btn"
                    style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem' }}
                    onClick={() => setSelectedOrderId(order.id)}
                  >
                    Details
                  </button>
                  {canDoStaffTransitions && order.status === 'Pending' ? (
                    <>
                      <button
                        type="button"
                        className="btn"
                        style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem', background: '#065f46' }}
                        onClick={() =>
                          transitionMutation.mutate({ orderId: order.id, targetStatus: 'Confirmed' })
                        }
                      >
                        Confirm
                      </button>
                      <button
                        type="button"
                        className="btn"
                        style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem', background: '#991b1b' }}
                        onClick={() => {
                          if (window.confirm(`Reject order ${order.orderNumber}?`)) {
                            transitionMutation.mutate({
                              orderId: order.id,
                              targetStatus: 'Rejected',
                              reason: 'Rejected by staff',
                            });
                          }
                        }}
                      >
                        Reject
                      </button>
                    </>
                  ) : null}
                  {canDoKitchenTransitions && order.status === 'Confirmed' ? (
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem' }}
                      onClick={() =>
                        transitionMutation.mutate({ orderId: order.id, targetStatus: 'Preparing' })
                      }
                    >
                      Start Prep
                    </button>
                  ) : null}
                  {canDoKitchenTransitions && order.status === 'Preparing' ? (
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem', background: '#065f46' }}
                      onClick={() =>
                        transitionMutation.mutate({ orderId: order.id, targetStatus: 'Ready' })
                      }
                    >
                      Mark Ready
                    </button>
                  ) : null}
                  {canDoStaffTransitions && order.status === 'Ready' ? (
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem' }}
                      onClick={() =>
                        transitionMutation.mutate({ orderId: order.id, targetStatus: 'Served' })
                      }
                    >
                      Mark Served
                    </button>
                  ) : null}
                  {canDoStaffTransitions && order.status === 'Served' ? (
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem', background: '#065f46' }}
                      onClick={() =>
                        transitionMutation.mutate({ orderId: order.id, targetStatus: 'Completed' })
                      }
                    >
                      Complete
                    </button>
                  ) : null}
                  {canDoStaffTransitions &&
                  order.status !== 'Cancelled' &&
                  order.status !== 'Rejected' &&
                  order.paymentStatus !== 'Paid' &&
                  order.paymentStatus !== 'Refunded' &&
                  order.paymentStatus !== 'PartiallyRefunded' ? (
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem', background: '#1d4ed8' }}
                      disabled={collectCashMutation.isPending}
                      onClick={() => {
                        if (window.confirm(`Mark cash payment collected for ${order.orderNumber}?`)) {
                          collectCashMutation.mutate(order.id);
                        }
                      }}
                    >
                      Collect Cash
                    </button>
                  ) : null}
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      {selectedOrderId && detailQuery.data ? (
        <div className="card">
          <h2 style={{ marginTop: 0 }}>
            {detailQuery.data.orderNumber} — Table {detailQuery.data.tableNumber} ({detailQuery.data.status})
          </h2>
          {detailQuery.data.customerNotes ? (
            <p style={{ color: 'var(--color-text-muted)' }}>Notes: {detailQuery.data.customerNotes}</p>
          ) : null}
          <ul>
            {detailQuery.data.items.map((item) => (
              <li key={item.id}>
                <strong>
                  {item.quantity}x {item.itemName}
                  {item.variantName ? ` (${item.variantName})` : ''}
                </strong>{' '}
                — {detailQuery.data.currencyCode} {item.lineTotal.toFixed(2)}
                {item.modifiers.length > 0
                  ? ` [${item.modifiers.map((m) => m.modifierName).join(', ')}]`
                  : ''}
                {item.specialInstructions ? ` — Note: ${item.specialInstructions}` : ''}
              </li>
            ))}
          </ul>
          <p style={{ fontSize: '0.85rem', color: 'var(--color-text-muted)', marginBottom: 0 }}>
            History:{' '}
            {detailQuery.data.statusHistory
              .map((h) => `${h.toStatus} (${h.actorDisplayName ?? h.actorType})`)
              .join(' → ')}
          </p>
        </div>
      ) : null}
    </section>
  );
}
