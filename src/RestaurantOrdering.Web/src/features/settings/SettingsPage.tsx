import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { apiFetch, getApiBaseUrl } from '../../shared/api/client';
import { ErrorState, LoadingState } from '../../shared/components/StateViews';
import type {
  BranchOperatingHoursDto,
  BranchSummaryDto,
  RestaurantDto,
  RestaurantSettingsDto,
  TenantBrandingDto,
} from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';

const DAY_LABELS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

function normalizeDayIndex(day: string | number): number {
  if (typeof day === 'number') return day;
  const idx = DAY_LABELS.findIndex((d) => d.toLowerCase() === day.toLowerCase());
  if (idx >= 0) return idx;
  const numeric = Number(day);
  return Number.isFinite(numeric) ? numeric : 0;
}

export function SettingsPage() {
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();

  const isOwner = user?.roles.some((r) => r === 'TenantOwner' || r === 'PlatformAdmin') ?? false;
  const isManagerOrOwner =
    isOwner || (user?.roles.some((r) => r === 'BranchManager') ?? false);

  const [selectedRestaurantId, setSelectedRestaurantId] = useState('');
  const [selectedBranchId, setSelectedBranchId] = useState('');

  // Branding state
  const [brandDisplayName, setBrandDisplayName] = useState('');
  const [primaryColorHex, setPrimaryColorHex] = useState('#B45309');
  const [supportEmail, setSupportEmail] = useState('');
  const [supportPhone, setSupportPhone] = useState('');

  // Restaurant tax/currency/policy state
  const [currencyCode, setCurrencyCode] = useState('INR');
  const [taxRatePercent, setTaxRatePercent] = useState('5.00');
  const [serviceChargePercent, setServiceChargePercent] = useState('0.00');
  const [allowGuestCancel, setAllowGuestCancel] = useState(true);
  const [qrExpiryMinutes, setQrExpiryMinutes] = useState('180');

  // Branch & hours state
  const [hoursDays, setHoursDays] = useState<BranchOperatingHoursDto[]>([]);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const restaurantsQuery = useQuery({
    queryKey: ['tenant', tenantId, 'restaurants'],
    queryFn: () => apiFetch<RestaurantDto[]>(`/api/v1/tenants/${tenantId}/restaurants`),
    enabled: Boolean(tenantId && isManagerOrOwner),
  });

  const branchesQuery = useQuery({
    queryKey: ['tenant', tenantId, 'branches'],
    queryFn: () => apiFetch<BranchSummaryDto[]>(`/api/v1/tenants/${tenantId}/branches`),
    enabled: Boolean(tenantId && isManagerOrOwner),
  });

  useEffect(() => {
    if (!selectedRestaurantId && restaurantsQuery.data?.length) {
      setSelectedRestaurantId(restaurantsQuery.data[0].id);
    }
  }, [restaurantsQuery.data, selectedRestaurantId]);

  useEffect(() => {
    if (!selectedBranchId && branchesQuery.data?.length) {
      setSelectedBranchId(branchesQuery.data[0].id);
    }
  }, [branchesQuery.data, selectedBranchId]);

  const brandingQuery = useQuery({
    queryKey: ['tenant', tenantId, 'branding'],
    queryFn: () => apiFetch<TenantBrandingDto>(`/api/v1/tenants/${tenantId}/branding`),
    enabled: Boolean(tenantId && isManagerOrOwner),
  });

  useEffect(() => {
    if (brandingQuery.data) {
      setBrandDisplayName(brandingQuery.data.brandDisplayName ?? brandingQuery.data.tenantName);
      setPrimaryColorHex(brandingQuery.data.primaryColorHex ?? '#B45309');
      setSupportEmail(brandingQuery.data.supportEmail ?? '');
      setSupportPhone(brandingQuery.data.supportPhone ?? '');
    }
  }, [brandingQuery.data]);

  const settingsQuery = useQuery({
    queryKey: ['tenant', tenantId, 'restaurant', selectedRestaurantId, 'settings'],
    queryFn: () =>
      apiFetch<RestaurantSettingsDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${selectedRestaurantId}/settings`,
      ),
    enabled: Boolean(tenantId && selectedRestaurantId),
  });

  useEffect(() => {
    if (settingsQuery.data) {
      setCurrencyCode(settingsQuery.data.currencyCode);
      setTaxRatePercent(settingsQuery.data.taxRatePercent.toFixed(2));
      setServiceChargePercent(settingsQuery.data.serviceChargePercent.toFixed(2));
      setAllowGuestCancel(settingsQuery.data.allowGuestCancellationBeforeConfirm);
      setQrExpiryMinutes(String(settingsQuery.data.qrSessionExpiryMinutes));
    }
  }, [settingsQuery.data]);

  const hoursQuery = useQuery({
    queryKey: ['tenant', tenantId, 'branch', selectedBranchId, 'hours'],
    queryFn: () =>
      apiFetch<BranchOperatingHoursDto[]>(
        `/api/v1/tenants/${tenantId}/branches/${selectedBranchId}/hours`,
      ),
    enabled: Boolean(tenantId && selectedBranchId),
  });

  useEffect(() => {
    if (hoursQuery.data) {
      setHoursDays(hoursQuery.data);
    }
  }, [hoursQuery.data]);

  const saveBrandingMutation = useMutation({
    mutationFn: () =>
      apiFetch<TenantBrandingDto>(`/api/v1/tenants/${tenantId}/branding`, {
        method: 'PUT',
        body: JSON.stringify({
          brandDisplayName: brandDisplayName.trim() || null,
          primaryColorHex: primaryColorHex.trim() || null,
          supportEmail: supportEmail.trim() || null,
          supportPhone: supportPhone.trim() || null,
        }),
      }),
    onSuccess: (updated) => {
      setErrorMessage(null);
      setStatusMessage('Tenant branding saved.');
      void queryClient.setQueryData(['tenant', tenantId, 'branding'], updated);
    },
    onError: (err) => {
      setStatusMessage(null);
      setErrorMessage(err.message);
    },
  });

  const uploadLogoMutation = useMutation({
    mutationFn: (file: File) => {
      const formData = new FormData();
      formData.append('file', file);
      return apiFetch<TenantBrandingDto>(`/api/v1/tenants/${tenantId}/branding/logo`, {
        method: 'POST',
        body: formData,
      });
    },
    onSuccess: (updated) => {
      setErrorMessage(null);
      setStatusMessage('Brand logo updated.');
      void queryClient.setQueryData(['tenant', tenantId, 'branding'], updated);
    },
    onError: (err) => {
      setStatusMessage(null);
      setErrorMessage(err.message);
    },
  });

  const saveSettingsMutation = useMutation({
    mutationFn: () =>
      apiFetch<RestaurantSettingsDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${selectedRestaurantId}/settings`,
        {
          method: 'PUT',
          body: JSON.stringify({
            currencyCode: currencyCode.trim().toUpperCase(),
            taxRatePercent: Number(taxRatePercent),
            serviceChargePercent: Number(serviceChargePercent),
            allowGuestCancellationBeforeConfirm: allowGuestCancel,
            qrSessionExpiryMinutes: Number(qrExpiryMinutes),
          }),
        },
      ),
    onSuccess: () => {
      setErrorMessage(null);
      setStatusMessage('Restaurant tax, currency, and session settings updated.');
      void queryClient.invalidateQueries({
        queryKey: ['tenant', tenantId, 'restaurant', selectedRestaurantId, 'settings'],
      });
    },
    onError: (err) => {
      setStatusMessage(null);
      setErrorMessage(err.message);
    },
  });

  const saveHoursMutation = useMutation({
    mutationFn: () =>
      apiFetch<BranchOperatingHoursDto[]>(
        `/api/v1/tenants/${tenantId}/branches/${selectedBranchId}/hours`,
        {
          method: 'PUT',
          body: JSON.stringify({
            days: hoursDays.map((d) => ({
              day: normalizeDayIndex(d.day),
              isClosed: d.isClosed,
              openTime: d.openTime,
              closeTime: d.closeTime,
            })),
          }),
        },
      ),
    onSuccess: (updated) => {
      setErrorMessage(null);
      setStatusMessage('Branch operating hours saved.');
      setHoursDays(updated);
    },
    onError: (err) => {
      setStatusMessage(null);
      setErrorMessage(err.message);
    },
  });

  if (!isManagerOrOwner) {
    return (
      <ErrorState
        title="Access Restricted"
        description="Settings require BranchManager or TenantOwner permissions."
      />
    );
  }

  return (
    <section aria-labelledby="settings-heading">
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <div>
            <h1 id="settings-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Tenant Branding, Restaurant Settings & Hours
            </h1>
            <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>
              Configure tax rates, service charge, currency, branch hours, and branding.
            </p>
          </div>
          <Link to="/dashboard" className="btn" style={{ textDecoration: 'none', background: '#52525b' }}>
            Workspace
          </Link>
        </div>
      </div>

      {errorMessage ? (
        <div className="card" role="alert">
          <span className="badge badge-error">Error</span>
          <p style={{ margin: '0.5rem 0 0' }}>{errorMessage}</p>
        </div>
      ) : null}

      {statusMessage ? (
        <div className="card" role="status">
          <span className="badge badge-success">Saved</span>
          <p style={{ margin: '0.5rem 0 0' }}>{statusMessage}</p>
        </div>
      ) : null}

      <div className="card">
        <h2 style={{ marginTop: 0, fontSize: '1.1rem' }}>Tenant Branding</h2>
        {brandingQuery.isLoading ? (
          <LoadingState title="Loading branding..." />
        ) : (
          <div style={{ display: 'grid', gap: 10 }}>
            {brandingQuery.data?.logoUrl ? (
              <img
                src={`${getApiBaseUrl()}${brandingQuery.data.logoUrl}`}
                alt="Tenant Logo"
                style={{ width: 96, height: 96, objectFit: 'cover', borderRadius: 8, border: '1px solid var(--color-border)' }}
              />
            ) : null}
            <div style={{ display: 'grid', gap: 8, gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))' }}>
              <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
                Display Name
                <input
                  value={brandDisplayName}
                  onChange={(e) => setBrandDisplayName(e.target.value)}
                  disabled={!isOwner}
                  style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                />
              </label>
              <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
                Primary Color Hex
                <input
                  value={primaryColorHex}
                  onChange={(e) => setPrimaryColorHex(e.target.value)}
                  disabled={!isOwner}
                  style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                />
              </label>
              <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
                Support Email
                <input
                  type="email"
                  value={supportEmail}
                  onChange={(e) => setSupportEmail(e.target.value)}
                  disabled={!isOwner}
                  style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                />
              </label>
              <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
                Support Phone
                <input
                  value={supportPhone}
                  onChange={(e) => setSupportPhone(e.target.value)}
                  disabled={!isOwner}
                  style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                />
              </label>
            </div>
            {isOwner ? (
              <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'center' }}>
                <button
                  type="button"
                  className="btn"
                  disabled={saveBrandingMutation.isPending}
                  onClick={() => saveBrandingMutation.mutate()}
                >
                  {saveBrandingMutation.isPending ? 'Saving...' : 'Save Branding'}
                </button>
                <label className="btn" style={{ cursor: 'pointer', background: '#3f3f46' }}>
                  {uploadLogoMutation.isPending ? 'Uploading Logo...' : 'Upload Logo'}
                  <input
                    type="file"
                    accept="image/png,image/jpeg,image/webp"
                    style={{ display: 'none' }}
                    onChange={(e) => {
                      const file = e.target.files?.[0];
                      if (file) uploadLogoMutation.mutate(file);
                    }}
                  />
                </label>
              </div>
            ) : null}
          </div>
        )}
      </div>

      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
          <h2 style={{ margin: 0, fontSize: '1.1rem' }}>Tax, Service Charge & Currency</h2>
          <select
            aria-label="Select restaurant"
            value={selectedRestaurantId}
            onChange={(e) => setSelectedRestaurantId(e.target.value)}
            style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          >
            {restaurantsQuery.data?.map((r) => (
              <option key={r.id} value={r.id}>
                {r.name}
              </option>
            ))}
          </select>
        </div>

        {settingsQuery.isLoading ? (
          <LoadingState title="Loading restaurant settings..." />
        ) : (
          <div style={{ display: 'grid', gap: 10, marginTop: 12 }}>
            <div style={{ display: 'grid', gap: 8, gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))' }}>
              <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
                Currency (3-letter ISO)
                <input
                  maxLength={3}
                  value={currencyCode}
                  onChange={(e) => setCurrencyCode(e.target.value)}
                  disabled={!isOwner}
                  style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                />
              </label>
              <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
                Tax Rate (%)
                <input
                  type="number"
                  step="0.01"
                  value={taxRatePercent}
                  onChange={(e) => setTaxRatePercent(e.target.value)}
                  disabled={!isOwner}
                  style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                />
              </label>
              <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
                Service Charge (%)
                <input
                  type="number"
                  step="0.01"
                  value={serviceChargePercent}
                  onChange={(e) => setServiceChargePercent(e.target.value)}
                  disabled={!isOwner}
                  style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                />
              </label>
              <label style={{ display: 'grid', gap: 4, fontSize: '0.85rem' }}>
                QR Session Expiry (mins)
                <input
                  type="number"
                  value={qrExpiryMinutes}
                  onChange={(e) => setQrExpiryMinutes(e.target.value)}
                  disabled={!isOwner}
                  style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                />
              </label>
            </div>
            <label style={{ display: 'flex', gap: 8, alignItems: 'center', fontSize: '0.9rem' }}>
              <input
                type="checkbox"
                checked={allowGuestCancel}
                onChange={(e) => setAllowGuestCancel(e.target.checked)}
                disabled={!isOwner}
              />
              Allow guests to cancel orders while status is Pending
            </label>
            {isOwner ? (
              <div>
                <button
                  type="button"
                  className="btn"
                  disabled={saveSettingsMutation.isPending}
                  onClick={() => saveSettingsMutation.mutate()}
                >
                  {saveSettingsMutation.isPending ? 'Saving...' : 'Save Restaurant Settings'}
                </button>
              </div>
            ) : null}
          </div>
        )}
      </div>

      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
          <h2 style={{ margin: 0, fontSize: '1.1rem' }}>Branch Operating Hours</h2>
          <select
            aria-label="Select branch for hours"
            value={selectedBranchId}
            onChange={(e) => setSelectedBranchId(e.target.value)}
            style={{ padding: '0.45rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          >
            {branchesQuery.data?.map((b) => (
              <option key={b.id} value={b.id}>
                {b.name} ({b.code})
              </option>
            ))}
          </select>
        </div>

        {hoursQuery.isLoading ? (
          <LoadingState title="Loading branch operating hours..." />
        ) : (
          <div style={{ display: 'grid', gap: 8, marginTop: 12 }}>
            {hoursDays.map((entry, idx) => {
              const dayIdx = normalizeDayIndex(entry.day);
              return (
                <div
                  key={dayIdx}
                  style={{ display: 'flex', gap: 10, alignItems: 'center', flexWrap: 'wrap' }}
                >
                  <strong style={{ width: 100 }}>{DAY_LABELS[dayIdx] ?? `Day ${dayIdx}`}</strong>
                  <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                    <input
                      type="checkbox"
                      checked={entry.isClosed}
                      onChange={(e) => {
                        const next = [...hoursDays];
                        next[idx] = { ...entry, isClosed: e.target.checked };
                        setHoursDays(next);
                      }}
                    />
                    Closed
                  </label>
                  <input
                    aria-label={`${DAY_LABELS[dayIdx]} open time`}
                    type="time"
                    disabled={entry.isClosed}
                    value={entry.openTime}
                    onChange={(e) => {
                      const next = [...hoursDays];
                      next[idx] = { ...entry, openTime: e.target.value };
                      setHoursDays(next);
                    }}
                    style={{ padding: '0.35rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                  />
                  <span>to</span>
                  <input
                    aria-label={`${DAY_LABELS[dayIdx]} close time`}
                    type="time"
                    disabled={entry.isClosed}
                    value={entry.closeTime}
                    onChange={(e) => {
                      const next = [...hoursDays];
                      next[idx] = { ...entry, closeTime: e.target.value };
                      setHoursDays(next);
                    }}
                    style={{ padding: '0.35rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                  />
                </div>
              );
            })}
            <div>
              <button
                type="button"
                className="btn"
                disabled={saveHoursMutation.isPending || hoursDays.length !== 7}
                onClick={() => saveHoursMutation.mutate()}
              >
                {saveHoursMutation.isPending ? 'Saving...' : 'Save Operating Hours'}
              </button>
            </div>
          </div>
        )}
      </div>
    </section>
  );
}
