import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { apiFetch, getApiBaseUrl } from '../../shared/api/client';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import type {
  GuestSessionInfoDto,
  PublicMenuResponseDto,
  QrResolveResponseDto,
} from '../../shared/types/api';

const GUEST_SESSION_KEY = 'ro_guest_session_token';

function readGuestToken(): string | null {
  try {
    return sessionStorage.getItem(GUEST_SESSION_KEY);
  } catch {
    return null;
  }
}

function saveGuestToken(token: string | null): void {
  try {
    if (!token) {
      sessionStorage.removeItem(GUEST_SESSION_KEY);
    } else {
      sessionStorage.setItem(GUEST_SESSION_KEY, token);
    }
  } catch {
    // Ignore restricted storage errors.
  }
}

export function ScanQrPage() {
  const [searchParams] = useSearchParams();
  const urlToken = searchParams.get('token') ?? '';
  const [manualToken, setManualToken] = useState(urlToken);
  const [sessionToken, setSessionToken] = useState<string | null>(() => readGuestToken());
  const [resolveError, setResolveError] = useState<string | null>(null);
  const [isResolving, setIsResolving] = useState(false);

  const [menuSearch, setMenuSearch] = useState('');
  const [vegOnly, setVegOnly] = useState(false);

  useEffect(() => {
    if (!urlToken) {
      return;
    }

    let active = true;
    async function resolveFromUrl() {
      setIsResolving(true);
      setResolveError(null);
      try {
        const result = await apiFetch<QrResolveResponseDto>('/api/v1/public/qr/resolve', {
          method: 'POST',
          skipAuth: true,
          body: JSON.stringify({
            token: urlToken,
            existingSessionToken: readGuestToken(),
          }),
        });
        if (active) {
          saveGuestToken(result.sessionToken);
          setSessionToken(result.sessionToken);
        }
      } catch (err) {
        if (active) {
          setResolveError(err instanceof Error ? err.message : 'Invalid or expired QR code.');
        }
      } finally {
        if (active) {
          setIsResolving(false);
        }
      }
    }

    void resolveFromUrl();
    return () => {
      active = false;
    };
  }, [urlToken]);

  const currentSessionQuery = useQuery({
    queryKey: ['public', 'guest-session', sessionToken],
    queryFn: () =>
      apiFetch<GuestSessionInfoDto>('/api/v1/public/sessions/current', {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      }),
    enabled: Boolean(sessionToken),
    retry: 0,
  });

  const publicMenuQuery = useQuery({
    queryKey: ['public', 'menu', sessionToken, menuSearch, vegOnly],
    queryFn: () => {
      const params = new URLSearchParams();
      if (menuSearch.trim()) params.set('search', menuSearch.trim());
      if (vegOnly) params.set('vegetarianOnly', 'true');
      const query = params.toString();
      return apiFetch<PublicMenuResponseDto>(`/api/v1/public/menu${query ? `?${query}` : ''}`, {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      });
    },
    enabled: Boolean(sessionToken && currentSessionQuery.data),
  });

  const handleManualResolve = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!manualToken.trim()) {
      return;
    }

    setIsResolving(true);
    setResolveError(null);
    try {
      const result = await apiFetch<QrResolveResponseDto>('/api/v1/public/qr/resolve', {
        method: 'POST',
        skipAuth: true,
        body: JSON.stringify({
          token: manualToken.trim(),
          existingSessionToken: sessionToken,
        }),
      });
      saveGuestToken(result.sessionToken);
      setSessionToken(result.sessionToken);
    } catch (err) {
      setResolveError(err instanceof Error ? err.message : 'Unable to resolve QR code.');
    } finally {
      setIsResolving(false);
    }
  };

  const handleLeaveTable = async () => {
    if (sessionToken) {
      try {
        await apiFetch<void>('/api/v1/public/sessions/close', {
          method: 'POST',
          skipAuth: true,
          headers: { 'X-Guest-Session-Token': sessionToken },
        });
      } catch {
        // Clear local state regardless.
      }
    }
    saveGuestToken(null);
    setSessionToken(null);
  };

  return (
    <section aria-labelledby="scan-qr-heading" style={{ maxWidth: 820, margin: '1rem auto' }}>
      <div className="card">
        <h1 id="scan-qr-heading" style={{ marginTop: 0, fontSize: '1.35rem' }}>
          Table QR Check-In & Menu
        </h1>
        <form onSubmit={(e) => void handleManualResolve(e)} style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <input
            aria-label="QR token or scan URL"
            placeholder="Paste table QR token or URL"
            value={manualToken}
            onChange={(e) => setManualToken(e.target.value)}
            style={{ flex: 1, minWidth: 200, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          />
          <button type="submit" className="btn" disabled={isResolving}>
            {isResolving ? 'Resolving...' : 'Resolve Table'}
          </button>
        </form>
      </div>

      {isResolving ? <LoadingState title="Validating table QR code..." /> : null}

      {resolveError ? <ErrorState title="QR Code Rejected" description={resolveError} /> : null}

      {sessionToken && currentSessionQuery.isLoading ? (
        <LoadingState title="Loading active table session..." />
      ) : sessionToken && currentSessionQuery.isError ? (
        <ErrorState
          title="Table Session Ended"
          description={currentSessionQuery.error.message}
          onRetry={() => void currentSessionQuery.refetch()}
        />
      ) : currentSessionQuery.data ? (
        <>
          <div className="card">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
              <div>
                <span className="badge badge-success">
                  {currentSessionQuery.data.restaurantName} — {currentSessionQuery.data.branchName} — Table{' '}
                  {currentSessionQuery.data.tableNumber}
                </span>
              </div>
              <button
                type="button"
                className="btn"
                style={{ background: '#52525b' }}
                onClick={() => void handleLeaveTable()}
              >
                End Table Session
              </button>
            </div>
          </div>

          <div className="card">
            <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'center', marginBottom: 12 }}>
              <input
                aria-label="Search menu"
                placeholder="Search dishes..."
                value={menuSearch}
                onChange={(e) => setMenuSearch(e.target.value)}
                style={{ flex: 1, minWidth: 180, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
              />
              <label style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                <input
                  type="checkbox"
                  checked={vegOnly}
                  onChange={(e) => setVegOnly(e.target.checked)}
                />
                Vegetarian Only
              </label>
            </div>

            {publicMenuQuery.isLoading ? (
              <LoadingState title="Loading menu..." />
            ) : publicMenuQuery.isError ? (
              <ErrorState
                title="Unable to load menu"
                description={publicMenuQuery.error.message}
                onRetry={() => void publicMenuQuery.refetch()}
              />
            ) : !publicMenuQuery.data || publicMenuQuery.data.categories.length === 0 ? (
              <EmptyState title="No menu items match" description="Try clearing filters or ask staff." />
            ) : (
              publicMenuQuery.data.categories.map((category) => (
                <div key={category.id} style={{ marginBottom: 16 }}>
                  <h2 style={{ fontSize: '1.1rem', marginBottom: 8 }}>{category.name}</h2>
                  <div className="meta-grid" style={{ marginTop: 0 }}>
                    {category.items.map((item) => (
                      <div className="meta-item" key={item.id}>
                        {item.imageUrl ? (
                          <img
                            src={`${getApiBaseUrl()}${item.imageUrl}`}
                            alt={item.name}
                            style={{ width: '100%', height: 120, objectFit: 'cover', borderRadius: 6, marginBottom: 8 }}
                          />
                        ) : null}
                        <div className="meta-value">{item.name}</div>
                        {item.description ? (
                          <div style={{ fontSize: '0.85rem', color: 'var(--color-text-muted)', marginTop: 4 }}>
                            {item.description}
                          </div>
                        ) : null}
                        <div style={{ marginTop: 6, fontWeight: 600 }}>
                          {publicMenuQuery.data.currencyCode} {item.effectivePrice.toFixed(2)}
                        </div>
                        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 6 }}>
                          {item.isVegetarian ? <span className="badge badge-success">Veg</span> : null}
                          {item.isVegan ? <span className="badge badge-success">Vegan</span> : null}
                          {item.isGlutenFree ? <span className="badge badge-warning">GF</span> : null}
                          {!item.isAvailable ? (
                            <span className="badge badge-error">
                              {item.unavailableReason ?? 'Sold Out'}
                            </span>
                          ) : null}
                        </div>
                        {item.allergenInfo ? (
                          <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)', marginTop: 4 }}>
                            Allergens: {item.allergenInfo}
                          </div>
                        ) : null}
                      </div>
                    ))}
                  </div>
                </div>
              ))
            )}
          </div>
        </>
      ) : null}
    </section>
  );
}
