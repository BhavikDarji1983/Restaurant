import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useAuth } from '../../features/auth/AuthContext';
import { apiFetch } from '../api/client';
import type { GuestSessionInfoDto, TenantBrandingDto } from '../types/api';

const GUEST_SESSION_KEY = 'ro_guest_session_token';

function readStoredGuestToken(): string | null {
  try {
    return sessionStorage.getItem(GUEST_SESSION_KEY);
  } catch {
    return null;
  }
}

export interface ActiveBranding {
  displayName: string;
  logoUrl: string | null;
  primaryColorHex: string | null;
  subtitle: string | null;
}

export function useActiveBranding(): ActiveBranding | null {
  const { isAuthenticated, user } = useAuth();
  const tenantId = isAuthenticated ? (user?.tenantId ?? '') : '';
  const [guestToken, setGuestToken] = useState<string | null>(() => readStoredGuestToken());

  useEffect(() => {
    const syncGuestToken = () => setGuestToken(readStoredGuestToken());
    window.addEventListener('ro-guest-session-changed', syncGuestToken);
    return () => window.removeEventListener('ro-guest-session-changed', syncGuestToken);
  }, []);

  const effectiveGuestToken = !tenantId ? guestToken : null;

  const tenantBrandingQuery = useQuery({
    queryKey: ['tenant', tenantId, 'branding'],
    queryFn: () => apiFetch<TenantBrandingDto>(`/api/v1/tenants/${tenantId}/branding`),
    enabled: Boolean(tenantId),
    staleTime: 60_000,
    retry: 1,
  });

  const guestSessionQuery = useQuery({
    queryKey: ['public', 'guest-session', effectiveGuestToken],
    queryFn: () =>
      apiFetch<GuestSessionInfoDto>('/api/v1/public/sessions/current', {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': effectiveGuestToken! },
      }),
    enabled: Boolean(effectiveGuestToken),
    staleTime: 60_000,
    retry: 0,
  });

  if (tenantId) {
    const branding = tenantBrandingQuery.data;
    const displayName =
      branding?.brandDisplayName?.trim() ||
      branding?.tenantName ||
      user?.tenantName ||
      'RestaurantOrdering SaaS';
    return {
      displayName,
      logoUrl: branding?.logoUrl ?? null,
      primaryColorHex: branding?.primaryColorHex ?? null,
      subtitle: branding?.supportEmail || branding?.supportPhone || null,
    };
  }

  if (guestSessionQuery.data) {
    const guest = guestSessionQuery.data;
    return {
      displayName: guest.brandDisplayName?.trim() || guest.restaurantName,
      logoUrl: guest.logoUrl ?? null,
      primaryColorHex: guest.primaryColorHex ?? null,
      subtitle: `${guest.branchName} · Table ${guest.tableNumber}`,
    };
  }

  return null;
}
