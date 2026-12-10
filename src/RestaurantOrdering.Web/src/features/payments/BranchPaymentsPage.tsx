import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { apiFetch } from '../../shared/api/client';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import { useBranchOrderHub } from '../../shared/realtime/useOrderHub';
import type {
  PagedResultDto,
  PaymentDto,
  PaymentMethod,
  PaymentState,
} from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';

const STATE_OPTIONS: Array<'' | PaymentState> = [
  '',
  'Pending',
  'Captured',
  'PartiallyRefunded',
  'Refunded',
  'Failed',
];

const METHOD_OPTIONS: Array<'' | PaymentMethod> = ['', 'Cash', 'OnlineRazorpay', 'ManualCounter'];

export function BranchPaymentsPage() {
  const { branchId = '' } = useParams();
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();

  const [statusFilter, setStatusFilter] = useState<'' | PaymentState>('');
  const [methodFilter, setMethodFilter] = useState<'' | PaymentMethod>('');
  const [selectedPaymentId, setSelectedPaymentId] = useState<string | null>(null);
  const [refundAmount, setRefundAmount] = useState<string>('');
  const [refundReason, setRefundReason] = useState<string>('');
  const [actionError, setActionError] = useState<string | null>(null);
  const [actionSuccess, setActionSuccess] = useState<string | null>(null);

  const canRefund =
    user?.roles.some((r) => r === 'BranchManager' || r === 'TenantOwner' || r === 'PlatformAdmin') ??
    false;

  const realtimeStatus = useBranchOrderHub({
    tenantId,
    branchId,
    enabled: Boolean(tenantId && branchId),
    onOrderEvent: () => {
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'payments'] });
    },
    onReconnect: () => {
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'payments'] });
    },
  });

  const paymentsQuery = useQuery({
    queryKey: ['branch', branchId, 'payments', statusFilter, methodFilter],
    queryFn: () => {
      const params = new URLSearchParams({ page: '1', pageSize: '50' });
      if (statusFilter) params.set('status', statusFilter);
      if (methodFilter) params.set('method', methodFilter);
      return apiFetch<PagedResultDto<PaymentDto>>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/payments?${params.toString()}`,
      );
    },
    enabled: Boolean(tenantId && branchId),
  });

  const refundMutation = useMutation({
    mutationFn: ({ paymentId, amount, reason }: { paymentId: string; amount: number; reason: string }) =>
      apiFetch<PaymentDto>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/payments/${paymentId}/refund`,
        {
          method: 'POST',
          body: JSON.stringify({
            amount,
            reason,
            idempotencyKey: `refund-${paymentId}-${Date.now()}`,
          }),
        },
      ),
    onSuccess: (updated) => {
      setActionError(null);
      setActionSuccess(`Refund recorded for order ${updated.orderNumber}. Status: ${updated.status}.`);
      setRefundAmount('');
      setRefundReason('');
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'payments'] });
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'orders'] });
    },
    onError: (err) => {
      setActionSuccess(null);
      setActionError(err.message);
    },
  });

  const selectedPayment =
    paymentsQuery.data?.items.find((p) => p.id === selectedPaymentId) ?? null;

  return (
    <section aria-labelledby="branch-payments-heading">
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <div>
            <h1 id="branch-payments-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Branch Payments & Refunds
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
          <span className="badge badge-error">Payment Error</span>
          <p style={{ margin: '0.5rem 0 0' }}>{actionError}</p>
        </div>
      ) : null}

      {actionSuccess ? (
        <div className="card" role="status">
          <span className="badge badge-success">Updated</span>
          <p style={{ margin: '0.5rem 0 0' }}>{actionSuccess}</p>
        </div>
      ) : null}

      <div className="card">
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 12 }}>
          <select
            aria-label="Filter payment status"
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value as '' | PaymentState)}
            style={{ padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          >
            {STATE_OPTIONS.map((s) => (
              <option key={s || 'all-states'} value={s}>
                {s || 'All Payment States'}
              </option>
            ))}
          </select>
          <select
            aria-label="Filter payment method"
            value={methodFilter}
            onChange={(e) => setMethodFilter(e.target.value as '' | PaymentMethod)}
            style={{ padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          >
            {METHOD_OPTIONS.map((m) => (
              <option key={m || 'all-methods'} value={m}>
                {m || 'All Methods'}
              </option>
            ))}
          </select>
        </div>

        {paymentsQuery.isLoading ? (
          <LoadingState title="Loading branch payments..." />
        ) : paymentsQuery.isError ? (
          <ErrorState
            title="Failed to load payments"
            description={paymentsQuery.error.message}
            onRetry={() => void paymentsQuery.refetch()}
          />
        ) : !paymentsQuery.data || paymentsQuery.data.items.length === 0 ? (
          <EmptyState
            title="No payments found"
            description="Cash collections and Razorpay checkout intents will appear here."
          />
        ) : (
          <div className="meta-grid" style={{ marginTop: 0 }}>
            {paymentsQuery.data.items.map((payment) => (
              <div className="meta-item" key={payment.id}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 6 }}>
                  <strong>{payment.orderNumber}</strong>
                  <span
                    className={`badge ${
                      payment.status === 'Captured'
                        ? 'badge-success'
                        : payment.status === 'Failed'
                          ? 'badge-error'
                          : 'badge-warning'
                    }`}
                  >
                    {payment.status}
                  </span>
                </div>
                <div style={{ fontSize: '0.9rem', marginTop: 4 }}>
                  {payment.method} ({payment.provider}) • {payment.currencyCode} {payment.amount.toFixed(2)}
                </div>
                {payment.refundedAmount > 0 ? (
                  <div style={{ fontSize: '0.8rem', color: '#991b1b', marginTop: 2 }}>
                    Refunded: {payment.currencyCode} {payment.refundedAmount.toFixed(2)}
                  </div>
                ) : null}
                <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)', marginTop: 4 }}>
                  {payment.paidAtUtc
                    ? `Paid: ${new Date(payment.paidAtUtc).toLocaleString()}`
                    : `Created: ${new Date(payment.createdAtUtc).toLocaleString()}`}
                </div>
                <button
                  type="button"
                  className="btn"
                  style={{ marginTop: 8, padding: '0.3rem 0.6rem', fontSize: '0.8rem' }}
                  onClick={() => {
                    setSelectedPaymentId(payment.id);
                    const remaining = Math.max(0, payment.amount - payment.refundedAmount);
                    setRefundAmount(remaining > 0 ? remaining.toFixed(2) : '');
                    setRefundReason('');
                  }}
                >
                  Inspect / Refund
                </button>
              </div>
            ))}
          </div>
        )}
      </div>

      {selectedPayment ? (
        <div className="card">
          <h2 style={{ marginTop: 0 }}>
            Payment Detail — {selectedPayment.orderNumber} ({selectedPayment.status})
          </h2>
          <p style={{ margin: '4px 0', fontSize: '0.9rem' }}>
            Method: {selectedPayment.method} • Provider: {selectedPayment.provider} • Amount:{' '}
            {selectedPayment.currencyCode} {selectedPayment.amount.toFixed(2)} • Refunded:{' '}
            {selectedPayment.currencyCode} {selectedPayment.refundedAmount.toFixed(2)}
          </p>
          {selectedPayment.providerOrderId ? (
            <p style={{ margin: '4px 0', fontSize: '0.85rem', color: 'var(--color-text-muted)' }}>
              Provider Order: {selectedPayment.providerOrderId}
              {selectedPayment.providerPaymentId ? ` • Payment ID: ${selectedPayment.providerPaymentId}` : ''}
            </p>
          ) : null}

          <h3 style={{ fontSize: '1rem', marginBottom: 6 }}>Transactions</h3>
          {selectedPayment.transactions.length === 0 ? (
            <p style={{ color: 'var(--color-text-muted)' }}>No transactions recorded yet.</p>
          ) : (
            <ul>
              {selectedPayment.transactions.map((tx) => (
                <li key={tx.id}>
                  <strong>{tx.type}</strong> ({tx.status}) — {tx.currencyCode} {tx.amount.toFixed(2)}
                  {tx.providerReferenceId ? ` [${tx.providerReferenceId}]` : ''} •{' '}
                  {new Date(tx.occurredAtUtc).toLocaleString()}
                </li>
              ))}
            </ul>
          )}

          <h3 style={{ fontSize: '1rem', marginBottom: 6 }}>Refunds</h3>
          {selectedPayment.refunds.length === 0 ? (
            <p style={{ color: 'var(--color-text-muted)' }}>No refunds recorded.</p>
          ) : (
            <ul>
              {selectedPayment.refunds.map((rf) => (
                <li key={rf.id}>
                  <strong>{rf.status}</strong> — {rf.currencyCode} {rf.amount.toFixed(2)} — {rf.reason}
                  {rf.requestedByDisplayName ? ` (by ${rf.requestedByDisplayName})` : ''}
                </li>
              ))}
            </ul>
          )}

          {canRefund &&
          (selectedPayment.status === 'Captured' || selectedPayment.status === 'PartiallyRefunded') ? (
            <form
              onSubmit={(e) => {
                e.preventDefault();
                const parsed = Number(refundAmount);
                if (!Number.isFinite(parsed) || parsed <= 0) {
                  setActionError('Enter a valid positive refund amount.');
                  return;
                }
                if (!refundReason.trim()) {
                  setActionError('Enter a refund reason.');
                  return;
                }
                if (
                  window.confirm(
                    `Issue refund of ${selectedPayment.currencyCode} ${parsed.toFixed(2)} for order ${selectedPayment.orderNumber}?`,
                  )
                ) {
                  refundMutation.mutate({
                    paymentId: selectedPayment.id,
                    amount: parsed,
                    reason: refundReason.trim(),
                  });
                }
              }}
              style={{ marginTop: 12, display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}
            >
              <input
                aria-label="Refund amount"
                type="number"
                step="0.01"
                min="0.01"
                value={refundAmount}
                onChange={(e) => setRefundAmount(e.target.value)}
                placeholder="Amount"
                style={{ width: 120, padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
              />
              <input
                aria-label="Refund reason"
                maxLength={500}
                value={refundReason}
                onChange={(e) => setRefundReason(e.target.value)}
                placeholder="Reason for refund"
                style={{ flex: 1, minWidth: 200, padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
              />
              <button type="submit" className="btn" style={{ background: '#991b1b' }} disabled={refundMutation.isPending}>
                {refundMutation.isPending ? 'Processing Refund...' : 'Issue Refund'}
              </button>
            </form>
          ) : null}
        </div>
      ) : null}
    </section>
  );
}
