import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { apiFetch } from '../../shared/api/client';
import { ErrorState, LoadingState } from '../../shared/components/StateViews';
import type { GuestSessionInfoDto, QrResolveResponseDto } from '../../shared/types/api';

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
    <section aria-labelledby="scan-qr-heading" style={{ maxWidth: 600, margin: '1rem auto' }}>
      <div className="card">
        <h1 id="scan-qr-heading" style={{ marginTop: 0, fontSize: '1.35rem' }}>
          Table QR Check-In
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

      {resolveError ? (
        <ErrorState title="QR Code Rejected" description={resolveError} />
      ) : null}

      {sessionToken && currentSessionQuery.isLoading ? (
        <LoadingState title="Loading active table session..." />
      ) : sessionToken && currentSessionQuery.isError ? (
        <ErrorState
          title="Table Session Ended"
          description={currentSessionQuery.error.message}
          onRetry={() => void currentSessionQuery.refetch()}
        />
      ) : currentSessionQuery.data ? (
        <div className="card">
          <span className="badge badge-success">Table Session Active</span>
          <div className="meta-grid">
            <div className="meta-item">
              <div className="meta-label">Restaurant</div>
              <div className="meta-value">{currentSessionQuery.data.restaurantName}</div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Branch</div>
              <div className="meta-value">{currentSessionQuery.data.branchName}</div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Table</div>
              <div className="meta-value">{currentSessionQuery.data.tableNumber}</div>
            </div>
            <div className="meta-item">
              <div className="meta-label">Currency & Tax</div>
              <div className="meta-value">
                {currentSessionQuery.data.currencyCode} ({currentSessionQuery.data.taxRatePercent}% tax)
              </div>
            </div>
          </div>
          <button
            type="button"
            className="btn"
            style={{ marginTop: 12, background: '#52525b' }}
            onClick={() => void handleLeaveTable()}
          >
            End Table Session
          </button>
        </div>
      ) : null}
    </section>
  );
}
