import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { apiFetch } from '../../shared/api/client';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import { useBranchOrderHub } from '../../shared/realtime/useOrderHub';
import type { OrderDetailDto, OrderStatus } from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';

function formatElapsed(isoStart: string, nowMs: number): string {
  const diffSec = Math.max(0, Math.floor((nowMs - new Date(isoStart).getTime()) / 1000));
  const mins = Math.floor(diffSec / 60);
  const secs = diffSec % 60;
  return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
}

export function KitchenDisplayPage() {
  const { branchId = '' } = useParams();
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();
  const [nowMs, setNowMs] = useState(() => Date.now());
  const [actionError, setActionError] = useState<string | null>(null);

  useEffect(() => {
    const id = setInterval(() => setNowMs(Date.now()), 1000);
    return () => clearInterval(id);
  }, []);

  const realtimeStatus = useBranchOrderHub({
    tenantId,
    branchId,
    enabled: Boolean(tenantId && branchId),
    onOrderEvent: () => {
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'kitchen-queue'] });
    },
    onReconnect: () => {
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'kitchen-queue'] });
    },
  });

  const queueQuery = useQuery({
    queryKey: ['branch', branchId, 'kitchen-queue'],
    queryFn: () =>
      apiFetch<OrderDetailDto[]>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/orders/kitchen-queue`,
      ),
    enabled: Boolean(tenantId && branchId),
  });

  const transitionMutation = useMutation({
    mutationFn: ({ orderId, targetStatus }: { orderId: string; targetStatus: OrderStatus }) =>
      apiFetch<OrderDetailDto>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/orders/${orderId}/transition`,
        {
          method: 'POST',
          body: JSON.stringify({ targetStatus }),
        },
      ),
    onSuccess: () => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'kitchen-queue'] });
    },
    onError: (err) => setActionError(err.message),
  });

  const incoming = queueQuery.data?.filter((o) => o.status === 'Confirmed') ?? [];
  const preparing = queueQuery.data?.filter((o) => o.status === 'Preparing') ?? [];
  const ready = queueQuery.data?.filter((o) => o.status === 'Ready') ?? [];

  return (
    <section aria-labelledby="kitchen-kds-heading">
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <div>
            <h1 id="kitchen-kds-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Kitchen Display (KDS)
            </h1>
            <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>
              Realtime Feed:{' '}
              <span className={`badge ${realtimeStatus === 'connected' ? 'badge-success' : 'badge-warning'}`}>
                {realtimeStatus}
              </span>
            </p>
          </div>
          <div style={{ display: 'flex', gap: 8 }}>
            <Link to={`/branches/${branchId}/orders`} className="btn" style={{ textDecoration: 'none' }}>
              Orders Console
            </Link>
            <Link to="/dashboard" className="btn" style={{ textDecoration: 'none', background: '#52525b' }}>
              Workspace
            </Link>
          </div>
        </div>
      </div>

      {actionError ? (
        <div className="card" role="alert">
          <span className="badge badge-error">Error</span>
          <p style={{ margin: '0.5rem 0 0' }}>{actionError}</p>
        </div>
      ) : null}

      {queueQuery.isLoading ? (
        <LoadingState title="Loading kitchen queue..." />
      ) : queueQuery.isError ? (
        <ErrorState
          title="Unable to load kitchen queue"
          description={queueQuery.error.message}
          onRetry={() => void queueQuery.refetch()}
        />
      ) : !queueQuery.data || queueQuery.data.length === 0 ? (
        <EmptyState
          title="Kitchen Queue Clear"
          description="Confirmed orders will appear here automatically."
        />
      ) : (
        <div className="meta-grid" style={{ marginTop: 0, alignItems: 'start' }}>
          <KitchenColumn
            title={`Incoming (${incoming.length})`}
            orders={incoming}
            nowMs={nowMs}
            actionLabel="Start Preparing"
            onAction={(orderId) => transitionMutation.mutate({ orderId, targetStatus: 'Preparing' })}
          />
          <KitchenColumn
            title={`Preparing (${preparing.length})`}
            orders={preparing}
            nowMs={nowMs}
            actionLabel="Mark Ready"
            onAction={(orderId) => transitionMutation.mutate({ orderId, targetStatus: 'Ready' })}
          />
          <KitchenColumn title={`Ready (${ready.length})`} orders={ready} nowMs={nowMs} />
        </div>
      )}
    </section>
  );
}

function KitchenColumn({
  title,
  orders,
  nowMs,
  actionLabel,
  onAction,
}: {
  title: string;
  orders: OrderDetailDto[];
  nowMs: number;
  actionLabel?: string;
  onAction?: (orderId: string) => void;
}) {
  return (
    <div className="card" style={{ marginBottom: 0 }}>
      <h2 style={{ marginTop: 0, fontSize: '1.05rem' }}>{title}</h2>
      {orders.length === 0 ? (
        <p style={{ color: 'var(--color-text-muted)', marginBottom: 0 }}>None</p>
      ) : (
        <div style={{ display: 'grid', gap: 10 }}>
          {orders.map((order) => (
            <div className="meta-item" key={order.id}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <strong>
                  {order.orderNumber} (Table {order.tableNumber})
                </strong>
                <span className="badge badge-warning">
                  {formatElapsed(order.confirmedAtUtc ?? order.placedAtUtc, nowMs)}
                </span>
              </div>
              <ul style={{ margin: '8px 0', paddingLeft: 18, fontSize: '0.9rem' }}>
                {order.items.map((item) => (
                  <li key={item.id}>
                    <strong>
                      {item.quantity}x {item.itemName}
                      {item.variantName ? ` (${item.variantName})` : ''}
                    </strong>
                    {item.modifiers.length > 0
                      ? ` — ${item.modifiers.map((m) => m.modifierName).join(', ')}`
                      : ''}
                    {item.specialInstructions ? ` [${item.specialInstructions}]` : ''}
                  </li>
                ))}
              </ul>
              {order.customerNotes ? (
                <div style={{ fontSize: '0.85rem', color: 'var(--color-error-text)', marginBottom: 6 }}>
                  Order Note: {order.customerNotes}
                </div>
              ) : null}
              {actionLabel && onAction ? (
                <button
                  type="button"
                  className="btn"
                  style={{ width: '100%' }}
                  onClick={() => onAction(order.id)}
                >
                  {actionLabel}
                </button>
              ) : null}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
