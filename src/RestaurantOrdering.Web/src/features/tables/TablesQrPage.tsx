import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { apiFetch } from '../../shared/api/client';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import type {
  DiningAreaDto,
  GeneratedQrTokenDto,
  PagedResultDto,
  QrTokenSummaryDto,
  RestaurantTableDto,
} from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';

export function TablesQrPage() {
  const { branchId = '' } = useParams();
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();

  const canManage =
    user?.roles.some((r) => r === 'TenantOwner' || r === 'BranchManager' || r === 'PlatformAdmin') ??
    false;

  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [filterAreaId, setFilterAreaId] = useState('');
  const [page, setPage] = useState(1);

  const [areaName, setAreaName] = useState('');
  const [tableNumber, setTableNumber] = useState('');
  const [capacity, setCapacity] = useState(4);
  const [selectedAreaId, setSelectedAreaId] = useState('');

  const [selectedTable, setSelectedTable] = useState<RestaurantTableDto | null>(null);
  const [latestGeneratedQr, setLatestGeneratedQr] = useState<GeneratedQrTokenDto | null>(null);
  const [qrSvgObjectUrl, setQrSvgObjectUrl] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearch(searchInput);
      setPage(1);
    }, 250);
    return () => clearTimeout(timer);
  }, [searchInput]);

  useEffect(() => {
    if (!latestGeneratedQr?.svgMarkup) {
      setQrSvgObjectUrl(null);
      return;
    }

    const blob = new Blob([latestGeneratedQr.svgMarkup], { type: 'image/svg+xml' });
    const url = URL.createObjectURL(blob);
    setQrSvgObjectUrl(url);

    return () => URL.revokeObjectURL(url);
  }, [latestGeneratedQr]);

  const areasQuery = useQuery({
    queryKey: ['branch', branchId, 'areas'],
    queryFn: () => apiFetch<DiningAreaDto[]>(`/api/v1/tenants/${tenantId}/branches/${branchId}/areas`),
    enabled: Boolean(tenantId && branchId),
  });

  const tablesQuery = useQuery({
    queryKey: ['branch', branchId, 'tables', debouncedSearch, filterAreaId, page],
    queryFn: () => {
      const params = new URLSearchParams({
        page: String(page),
        pageSize: '20',
      });
      if (debouncedSearch.trim()) params.set('search', debouncedSearch.trim());
      if (filterAreaId) params.set('areaId', filterAreaId);
      return apiFetch<PagedResultDto<RestaurantTableDto>>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/tables?${params.toString()}`,
      );
    },
    enabled: Boolean(tenantId && branchId),
  });

  const qrTokensQuery = useQuery({
    queryKey: ['branch', branchId, 'table', selectedTable?.id, 'qr-tokens'],
    queryFn: () =>
      apiFetch<QrTokenSummaryDto[]>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/tables/${selectedTable!.id}/qr-tokens`,
      ),
    enabled: Boolean(tenantId && branchId && selectedTable && canManage),
  });

  const createAreaMutation = useMutation({
    mutationFn: () =>
      apiFetch<DiningAreaDto>(`/api/v1/tenants/${tenantId}/branches/${branchId}/areas`, {
        method: 'POST',
        body: JSON.stringify({ name: areaName, sortOrder: (areasQuery.data?.length ?? 0) + 1 }),
      }),
    onSuccess: () => {
      setAreaName('');
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'areas'] });
    },
    onError: (err) => setActionError(err.message),
  });

  const createTableMutation = useMutation({
    mutationFn: () =>
      apiFetch<RestaurantTableDto>(`/api/v1/tenants/${tenantId}/branches/${branchId}/tables`, {
        method: 'POST',
        body: JSON.stringify({
          tableNumber,
          capacity,
          diningAreaId: selectedAreaId || null,
        }),
      }),
    onSuccess: () => {
      setTableNumber('');
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'tables'] });
    },
    onError: (err) => setActionError(err.message),
  });

  const deactivateTableMutation = useMutation({
    mutationFn: (tableId: string) =>
      apiFetch<void>(`/api/v1/tenants/${tenantId}/branches/${branchId}/tables/${tableId}`, {
        method: 'DELETE',
      }),
    onSuccess: () => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'tables'] });
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'table'] });
    },
    onError: (err) => setActionError(err.message),
  });

  const generateQrMutation = useMutation({
    mutationFn: (tableId: string) =>
      apiFetch<GeneratedQrTokenDto>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/tables/${tableId}/qr-tokens`,
        {
          method: 'POST',
          body: JSON.stringify({ revokeExisting: true }),
        },
      ),
    onSuccess: (generated) => {
      setLatestGeneratedQr(generated);
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'tables'] });
      void queryClient.invalidateQueries({
        queryKey: ['branch', branchId, 'table', generated.token.tableId, 'qr-tokens'],
      });
    },
    onError: (err) => setActionError(err.message),
  });

  const revokeQrMutation = useMutation({
    mutationFn: ({ tableId, tokenId }: { tableId: string; tokenId: string }) =>
      apiFetch<void>(
        `/api/v1/tenants/${tenantId}/branches/${branchId}/tables/${tableId}/qr-tokens/${tokenId}/revoke`,
        { method: 'POST' },
      ),
    onSuccess: () => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['branch', branchId, 'tables'] });
      void queryClient.invalidateQueries({
        queryKey: ['branch', branchId, 'table', selectedTable?.id, 'qr-tokens'],
      });
    },
    onError: (err) => setActionError(err.message),
  });

  return (
    <section aria-labelledby="tables-qr-heading">
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <div>
            <h1 id="tables-qr-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Tables & QR Code Management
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

      {actionError ? (
        <div className="card" role="alert" style={{ borderColor: 'var(--color-error-text)' }}>
          <span className="badge badge-error">Action Error</span>
          <p style={{ margin: '0.5rem 0 0' }}>{actionError}</p>
        </div>
      ) : null}

      {canManage ? (
        <div className="meta-grid" style={{ marginTop: 0, marginBottom: '1rem' }}>
          <form
            className="card"
            onSubmit={(e) => {
              e.preventDefault();
              if (areaName.trim()) createAreaMutation.mutate();
            }}
          >
            <h2 style={{ marginTop: 0, fontSize: '1.05rem' }}>Add Dining Area</h2>
            <div style={{ display: 'flex', gap: 8 }}>
              <input
                aria-label="Dining area name"
                placeholder="e.g. Patio"
                value={areaName}
                onChange={(e) => setAreaName(e.target.value)}
                style={{ flex: 1, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
              />
              <button type="submit" className="btn" disabled={createAreaMutation.isPending}>
                Add
              </button>
            </div>
          </form>

          <form
            className="card"
            onSubmit={(e) => {
              e.preventDefault();
              if (tableNumber.trim()) createTableMutation.mutate();
            }}
          >
            <h2 style={{ marginTop: 0, fontSize: '1.05rem' }}>Add Table</h2>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <input
                aria-label="Table number"
                placeholder="e.g. T-01"
                value={tableNumber}
                onChange={(e) => setTableNumber(e.target.value)}
                style={{ flex: 1, minWidth: 90, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
              />
              <input
                aria-label="Capacity"
                type="number"
                min={1}
                max={50}
                value={capacity}
                onChange={(e) => setCapacity(Number(e.target.value))}
                style={{ width: 70, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
              />
              <select
                aria-label="Dining area"
                value={selectedAreaId}
                onChange={(e) => setSelectedAreaId(e.target.value)}
                style={{ padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
              >
                <option value="">No Area</option>
                {areasQuery.data?.map((area) => (
                  <option key={area.id} value={area.id}>
                    {area.name}
                  </option>
                ))}
              </select>
              <button type="submit" className="btn" disabled={createTableMutation.isPending}>
                Add Table
              </button>
            </div>
          </form>
        </div>
      ) : null}

      <div className="card">
        <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'center', marginBottom: 12 }}>
          <input
            aria-label="Search tables"
            placeholder="Search table number..."
            value={searchInput}
            onChange={(e) => setSearchInput(e.target.value)}
            style={{ flex: 1, minWidth: 180, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          />
          <select
            aria-label="Filter by dining area"
            value={filterAreaId}
            onChange={(e) => {
              setFilterAreaId(e.target.value);
              setPage(1);
            }}
            style={{ padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          >
            <option value="">All Areas</option>
            {areasQuery.data?.map((area) => (
              <option key={area.id} value={area.id}>
                {area.name}
              </option>
            ))}
          </select>
        </div>

        {tablesQuery.isLoading ? (
          <LoadingState title="Loading tables..." />
        ) : tablesQuery.isError ? (
          <ErrorState
            title="Unable to load tables"
            description={tablesQuery.error.message}
            onRetry={() => void tablesQuery.refetch()}
          />
        ) : !tablesQuery.data || tablesQuery.data.items.length === 0 ? (
          <EmptyState title="No tables found" description="Create your first table above to generate QR codes." />
        ) : (
          <div className="meta-grid" style={{ marginTop: 0 }}>
            {tablesQuery.data.items.map((table) => (
              <div className="meta-item" key={table.id}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <span className="meta-label">{table.diningAreaName ?? 'General'}</span>
                  <span className={`badge ${table.isActive ? 'badge-success' : 'badge-error'}`}>
                    {table.isActive ? 'Active' : 'Inactive'}
                  </span>
                </div>
                <div className="meta-value" style={{ fontSize: '1.1rem' }}>
                  {table.tableNumber} ({table.capacity} seats)
                </div>
                <div style={{ fontSize: '0.85rem', color: 'var(--color-text-muted)', marginTop: 4 }}>
                  Active QR tokens: {table.activeQrTokenCount}
                </div>
                {canManage ? (
                  <div style={{ display: 'flex', gap: 8, marginTop: 10, flexWrap: 'wrap' }}>
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.35rem 0.65rem', fontSize: '0.8rem' }}
                      onClick={() => {
                        setSelectedTable(table);
                        setLatestGeneratedQr(null);
                      }}
                    >
                      Manage QR
                    </button>
                    {table.isActive ? (
                      <button
                        type="button"
                        className="btn"
                        style={{
                          padding: '0.35rem 0.65rem',
                          fontSize: '0.8rem',
                          background: '#991b1b',
                        }}
                        onClick={() => {
                          if (window.confirm(`Deactivate table ${table.tableNumber} and revoke its QR codes?`)) {
                            deactivateTableMutation.mutate(table.id);
                          }
                        }}
                      >
                        Deactivate
                      </button>
                    ) : null}
                  </div>
                ) : null}
              </div>
            ))}
          </div>
        )}
      </div>

      {selectedTable && canManage ? (
        <div className="card" aria-labelledby="qr-panel-heading">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
            <h2 id="qr-panel-heading" style={{ margin: 0, fontSize: '1.15rem' }}>
              QR Codes for Table {selectedTable.tableNumber}
            </h2>
            <button
              type="button"
              className="btn"
              disabled={!selectedTable.isActive || generateQrMutation.isPending}
              onClick={() => generateQrMutation.mutate(selectedTable.id)}
            >
              {generateQrMutation.isPending ? 'Generating...' : 'Generate / Rotate QR Code'}
            </button>
          </div>

          {latestGeneratedQr ? (
            <div className="meta-item" style={{ marginTop: 12 }}>
              <span className="badge badge-success">New QR Token Generated</span>
              {qrSvgObjectUrl ? (
                <div style={{ marginTop: 12 }}>
                  <img
                    src={qrSvgObjectUrl}
                    alt={`QR code for table ${selectedTable.tableNumber}`}
                    style={{ width: 200, height: 200, border: '1px solid var(--color-border)', borderRadius: 8 }}
                  />
                </div>
              ) : null}
              <p style={{ wordBreak: 'break-all', fontSize: '0.85rem' }}>
                Scan URL: <a href={latestGeneratedQr.scanUrl}>{latestGeneratedQr.scanUrl}</a>
              </p>
              {qrSvgObjectUrl ? (
                <a
                  href={qrSvgObjectUrl}
                  download={`table-${selectedTable.tableNumber}-qr.svg`}
                  className="btn"
                  style={{ textDecoration: 'none', fontSize: '0.85rem' }}
                >
                  Download Printable SVG
                </a>
              ) : null}
            </div>
          ) : null}

          <div style={{ marginTop: 16 }}>
            <h3 style={{ fontSize: '0.95rem', marginBottom: 8 }}>Token History</h3>
            {qrTokensQuery.isLoading ? (
              <LoadingState title="Loading QR tokens..." />
            ) : !qrTokensQuery.data || qrTokensQuery.data.length === 0 ? (
              <EmptyState title="No QR tokens yet" description="Generate a QR code above for this table." />
            ) : (
              <div className="meta-grid" style={{ marginTop: 0 }}>
                {qrTokensQuery.data.map((token) => (
                  <div className="meta-item" key={token.id}>
                    <div className="meta-label">Hint: {token.tokenHint}</div>
                    <div className="meta-value">
                      <span className={`badge ${token.isActive ? 'badge-success' : 'badge-error'}`}>
                        {token.isActive ? 'Active' : token.revokedReason ?? 'Inactive'}
                      </span>
                    </div>
                    <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)', marginTop: 6 }}>
                      Created: {new Date(token.createdAtUtc).toLocaleString()}
                    </div>
                    {token.isActive ? (
                      <button
                        type="button"
                        className="btn"
                        style={{ marginTop: 8, padding: '0.3rem 0.6rem', fontSize: '0.8rem', background: '#991b1b' }}
                        onClick={() => {
                          if (window.confirm(`Revoke QR token ${token.tokenHint}? Customers will no longer be able to scan it.`)) {
                            revokeQrMutation.mutate({ tableId: selectedTable.id, tokenId: token.id });
                          }
                        }}
                      >
                        Revoke
                      </button>
                    ) : null}
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      ) : null}
    </section>
  );
}
