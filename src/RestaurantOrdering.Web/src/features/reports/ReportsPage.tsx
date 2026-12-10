import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { apiFetch, apiFetchBlob } from '../../shared/api/client';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import type { BranchSummaryDto, OrderRevenueReportDto } from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';

function defaultDateInput(daysOffset: number): string {
  const date = new Date();
  date.setDate(date.getDate() + daysOffset);
  return date.toISOString().slice(0, 10);
}

export function ReportsPage() {
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';

  const [selectedBranchId, setSelectedBranchId] = useState<string>('');
  const [fromDate, setFromDate] = useState<string>(() => defaultDateInput(-30));
  const [toDate, setToDate] = useState<string>(() => defaultDateInput(0));
  const [exportError, setExportError] = useState<string | null>(null);
  const [isExporting, setIsExporting] = useState(false);

  const canViewReports =
    user?.roles.some((r) => r === 'BranchManager' || r === 'TenantOwner' || r === 'PlatformAdmin') ??
    false;

  const branchesQuery = useQuery({
    queryKey: ['tenant', tenantId, 'branches'],
    queryFn: () => apiFetch<BranchSummaryDto[]>(`/api/v1/tenants/${tenantId}/branches`),
    enabled: Boolean(tenantId && canViewReports),
  });

  const buildReportQueryParams = () => {
    const params = new URLSearchParams();
    if (selectedBranchId) params.set('branchId', selectedBranchId);
    if (fromDate) params.set('fromUtc', `${fromDate}T00:00:00Z`);
    if (toDate) params.set('toUtc', `${toDate}T23:59:59Z`);
    return params.toString();
  };

  const reportQuery = useQuery({
    queryKey: ['tenant', tenantId, 'reports', 'summary', selectedBranchId, fromDate, toDate],
    queryFn: () =>
      apiFetch<OrderRevenueReportDto>(
        `/api/v1/tenants/${tenantId}/reports/summary?${buildReportQueryParams()}`,
      ),
    enabled: Boolean(tenantId && canViewReports),
  });

  const handleExportCsv = async () => {
    if (!tenantId) return;
    setIsExporting(true);
    setExportError(null);
    try {
      const { blob, fileName } = await apiFetchBlob(
        `/api/v1/tenants/${tenantId}/reports/orders/export?${buildReportQueryParams()}`,
      );
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = fileName ?? `orders-report-${fromDate}-to-${toDate}.csv`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(url);
    } catch (err) {
      setExportError(err instanceof Error ? err.message : 'Failed to export CSV.');
    } finally {
      setIsExporting(false);
    }
  };

  if (!canViewReports) {
    return (
      <ErrorState
        title="Access Restricted"
        description="Revenue reports require BranchManager or TenantOwner permissions."
      />
    );
  }

  return (
    <section aria-labelledby="reports-heading">
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <div>
            <h1 id="reports-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Order & Revenue Reports
            </h1>
            <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>
              Metrics computed server-side from orders, taxes, service charges, payments, and refunds.
            </p>
          </div>
          <div style={{ display: 'flex', gap: 8 }}>
            <button
              type="button"
              className="btn"
              disabled={isExporting || reportQuery.isLoading}
              onClick={() => void handleExportCsv()}
            >
              {isExporting ? 'Exporting CSV...' : 'Export CSV'}
            </button>
            <Link to="/dashboard" className="btn" style={{ textDecoration: 'none', background: '#52525b' }}>
              Workspace
            </Link>
          </div>
        </div>

        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', marginTop: 12, alignItems: 'end' }}>
          <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
            Branch Scope
            <select
              aria-label="Filter report branch"
              value={selectedBranchId}
              onChange={(e) => setSelectedBranchId(e.target.value)}
              style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
            >
              <option value="">All Accessible Branches</option>
              {branchesQuery.data?.map((branch) => (
                <option key={branch.id} value={branch.id}>
                  {branch.name} ({branch.code})
                </option>
              ))}
            </select>
          </label>

          <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
            From (UTC Date)
            <input
              aria-label="From date"
              type="date"
              value={fromDate}
              onChange={(e) => setFromDate(e.target.value)}
              style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
            />
          </label>

          <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
            To (UTC Date)
            <input
              aria-label="To date"
              type="date"
              value={toDate}
              onChange={(e) => setToDate(e.target.value)}
              style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
            />
          </label>
        </div>
      </div>

      {exportError ? (
        <div className="card" role="alert">
          <span className="badge badge-error">CSV Export Failed</span>
          <p style={{ margin: '0.5rem 0 0' }}>{exportError}</p>
        </div>
      ) : null}

      {reportQuery.isLoading ? (
        <LoadingState title="Calculating order and revenue metrics..." />
      ) : reportQuery.isError ? (
        <ErrorState
          title="Failed to load report"
          description={reportQuery.error.message}
          onRetry={() => void reportQuery.refetch()}
        />
      ) : !reportQuery.data ? (
        <EmptyState title="No report data" description="Adjust filters to query order metrics." />
      ) : (
        <>
          <div className="meta-grid">
            <div className="meta-item">
              <div className="meta-label">Total / Active / Cancelled Orders</div>
              <div className="meta-value">
                {reportQuery.data.totalOrders} / {reportQuery.data.activeOrders} /{' '}
                {reportQuery.data.cancelledOrRejectedOrders}
              </div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Gross Order Total</div>
              <div className="meta-value">
                {reportQuery.data.currencyCode} {reportQuery.data.grossOrderTotal.toFixed(2)}
              </div>
              <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)' }}>
                Avg: {reportQuery.data.currencyCode} {reportQuery.data.averageOrderValue.toFixed(2)}
              </div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Tax + Service Charge</div>
              <div className="meta-value">
                {reportQuery.data.currencyCode}{' '}
                {(reportQuery.data.taxTotal + reportQuery.data.serviceChargeTotal).toFixed(2)}
              </div>
              <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)' }}>
                Tax {reportQuery.data.taxTotal.toFixed(2)} • Service{' '}
                {reportQuery.data.serviceChargeTotal.toFixed(2)}
              </div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Net Collected Revenue</div>
              <div className="meta-value">
                {reportQuery.data.currencyCode} {reportQuery.data.netCollectedRevenue.toFixed(2)}
              </div>
              <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)' }}>
                Cash {reportQuery.data.cashCollectedTotal.toFixed(2)} • Online{' '}
                {reportQuery.data.onlineCollectedTotal.toFixed(2)} • Refunded{' '}
                {reportQuery.data.totalRefunded.toFixed(2)}
              </div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Outstanding Unpaid</div>
              <div className="meta-value">
                {reportQuery.data.currencyCode} {reportQuery.data.outstandingUnpaidTotal.toFixed(2)}
              </div>
            </div>
          </div>

          <div className="card" style={{ marginTop: 16 }}>
            <h2 style={{ marginTop: 0, fontSize: '1.1rem' }}>
              Daily Revenue ({reportQuery.data.timeZoneId})
            </h2>
            {reportQuery.data.dailyBreakdown.length === 0 ? (
              <p style={{ color: 'var(--color-text-muted)', marginBottom: 0 }}>
                No recognized orders placed in this date range.
              </p>
            ) : (
              <div style={{ overflowX: 'auto' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left' }}>
                  <thead>
                    <tr>
                      <th style={{ padding: 6 }}>Date</th>
                      <th style={{ padding: 6 }}>Orders</th>
                      <th style={{ padding: 6 }}>Gross</th>
                      <th style={{ padding: 6 }}>Tax</th>
                      <th style={{ padding: 6 }}>Collected</th>
                      <th style={{ padding: 6 }}>Refunded</th>
                      <th style={{ padding: 6 }}>Net</th>
                    </tr>
                  </thead>
                  <tbody>
                    {reportQuery.data.dailyBreakdown.map((day) => (
                      <tr key={day.date} style={{ borderTop: '1px solid var(--color-border)' }}>
                        <td style={{ padding: 6 }}>{day.date}</td>
                        <td style={{ padding: 6 }}>{day.orderCount}</td>
                        <td style={{ padding: 6 }}>{day.grossRevenue.toFixed(2)}</td>
                        <td style={{ padding: 6 }}>{day.taxAmount.toFixed(2)}</td>
                        <td style={{ padding: 6 }}>{day.collectedAmount.toFixed(2)}</td>
                        <td style={{ padding: 6 }}>{day.refundedAmount.toFixed(2)}</td>
                        <td style={{ padding: 6 }}>
                          <strong>{day.netCollectedAmount.toFixed(2)}</strong>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          <div className="card">
            <h2 style={{ marginTop: 0, fontSize: '1.1rem' }}>Top Selling Menu Items</h2>
            {reportQuery.data.topItems.length === 0 ? (
              <p style={{ color: 'var(--color-text-muted)', marginBottom: 0 }}>No items sold in range.</p>
            ) : (
              <ul style={{ marginBottom: 0 }}>
                {reportQuery.data.topItems.map((item) => (
                  <li key={`${item.menuItemId}-${item.itemName}`}>
                    <strong>{item.itemName}</strong> — {item.quantitySold} sold •{' '}
                    {reportQuery.data.currencyCode} {item.itemRevenue.toFixed(2)}
                  </li>
                ))}
              </ul>
            )}
          </div>
        </>
      )}
    </section>
  );
}
