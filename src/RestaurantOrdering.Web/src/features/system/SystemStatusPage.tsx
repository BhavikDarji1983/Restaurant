import { useQuery } from '@tanstack/react-query';
import { apiFetch, getApiBaseUrl } from '../../shared/api/client';
import { BrandBadge } from '../../shared/components/BrandBadge';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import { useActiveBranding } from '../../shared/hooks/useActiveBranding';
import type { HealthReportDto, SystemInfoDto } from '../../shared/types/api';

export function SystemStatusPage() {
  const branding = useActiveBranding();
  const infoQuery = useQuery({
    queryKey: ['system', 'info'],
    queryFn: () => apiFetch<SystemInfoDto>('/api/v1/system/info'),
    retry: 1,
  });

  const healthQuery = useQuery({
    queryKey: ['system', 'health', 'ready'],
    queryFn: () => apiFetch<HealthReportDto>('/health/ready'),
    retry: 0,
  });

  const isLoading = infoQuery.isLoading || healthQuery.isLoading;

  return (
    <section aria-labelledby="system-status-heading">
      {branding ? (
        <div className="card">
          <BrandBadge
            displayName={branding.displayName}
            logoUrl={branding.logoUrl}
            primaryColorHex={branding.primaryColorHex}
            subtitle={branding.subtitle}
            size={56}
          />
        </div>
      ) : null}

      <div className="card">
        <div
          style={{
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
            gap: '1rem',
            flexWrap: 'wrap',
          }}
        >
          <div>
            <h1 id="system-status-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Platform Foundation Status
            </h1>
            <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>
              API Base URL: <code>{getApiBaseUrl() || 'Same-origin Vite proxy (/api)'}</code>
            </p>
          </div>
          <button
            type="button"
            className="btn"
            disabled={infoQuery.isFetching || healthQuery.isFetching}
            onClick={() => {
              void infoQuery.refetch();
              void healthQuery.refetch();
            }}
          >
            {infoQuery.isFetching || healthQuery.isFetching ? 'Checking...' : 'Refresh Status'}
          </button>
        </div>
      </div>

      {isLoading ? (
        <LoadingState
          title="Checking API and database readiness..."
          description="Connecting to the ASP.NET Core backend."
        />
      ) : null}

      {infoQuery.isError ? (
        <ErrorState
          title="API Endpoint Unreachable"
          description={infoQuery.error.message}
          onRetry={() => {
            void infoQuery.refetch();
            void healthQuery.refetch();
          }}
        />
      ) : infoQuery.data ? (
        <div className="card">
          <span className="badge badge-success">API Connected</span>
          <div className="meta-grid">
            <div className="meta-item">
              <div className="meta-label">Service</div>
              <div className="meta-value">{infoQuery.data.service}</div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Version</div>
              <div className="meta-value">{infoQuery.data.version}</div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Environment</div>
              <div className="meta-value">{infoQuery.data.environment}</div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Server UTC Time</div>
              <div className="meta-value">
                {new Date(infoQuery.data.utcTime).toISOString()}
              </div>
            </div>
          </div>
        </div>
      ) : null}

      {healthQuery.isError ? (
        <ErrorState
          title="Readiness Check Failed"
          description={healthQuery.error.message}
          onRetry={() => void healthQuery.refetch()}
        />
      ) : healthQuery.data ? (
        healthQuery.data.checks.length === 0 ? (
          <EmptyState
            title="No Readiness Checks Registered"
            description="The API returned a readiness payload with zero dependency checks."
          />
        ) : (
          <div className="card">
            <span
              className={`badge ${
                healthQuery.data.status === 'Healthy' ? 'badge-success' : 'badge-error'
              }`}
            >
              Readiness: {healthQuery.data.status}
            </span>
            <div className="meta-grid">
              {healthQuery.data.checks.map((check) => (
                <div className="meta-item" key={check.name}>
                  <div className="meta-label">{check.name}</div>
                  <div className="meta-value">
                    {check.status} ({check.durationMs} ms)
                  </div>
                </div>
              ))}
            </div>
          </div>
        )
      ) : null}
    </section>
  );
}
