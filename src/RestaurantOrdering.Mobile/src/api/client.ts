import { ApiError, type ProblemDetails } from '../types/api';

const API_BASE_URL =
  process.env.EXPO_PUBLIC_API_BASE_URL?.replace(/\/+$/, '') || 'http://localhost:5000';

interface MobileAuthHandlers {
  getAccessToken: () => string | null;
  refreshSession: () => Promise<string | null>;
}

let authHandlers: MobileAuthHandlers | null = null;

export function configureMobileAuthHandlers(handlers: MobileAuthHandlers | null): void {
  authHandlers = handlers;
}

export function getMobileAccessToken(): string | null {
  return authHandlers?.getAccessToken() ?? null;
}

function generateCorrelationId(): string {
  return `${Date.now().toString(16)}${Math.random().toString(16).slice(2, 10)}`;
}

export interface MobileRequestInit extends RequestInit {
  skipAuth?: boolean;
}

async function performRequest(
  url: string,
  init: MobileRequestInit,
  correlationId: string,
  accessToken: string | null,
): Promise<Response> {
  const headers: Record<string, string> = {
    Accept: 'application/json',
    'Content-Type': 'application/json',
    'X-Correlation-ID': correlationId,
    ...(init.headers as Record<string, string> | undefined),
  };

  if (!init.skipAuth && accessToken) {
    headers.Authorization = `Bearer ${accessToken}`;
  }

  try {
    return await fetch(url, {
      ...init,
      headers,
    });
  } catch (error) {
    throw new ApiError(
      error instanceof Error
        ? `Network error: ${error.message}`
        : 'Unable to reach API. Verify connectivity and EXPO_PUBLIC_API_BASE_URL.',
      0,
      'network_error',
      correlationId,
    );
  }
}

export async function apiFetch<T>(path: string, init: MobileRequestInit = {}): Promise<T> {
  const correlationId = generateCorrelationId();
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  const url = `${API_BASE_URL}${normalizedPath}`;

  let response = await performRequest(
    url,
    init,
    correlationId,
    authHandlers?.getAccessToken() ?? null,
  );

  if (response.status === 401 && !init.skipAuth && authHandlers) {
    const refreshedAccessToken = await authHandlers.refreshSession();
    if (refreshedAccessToken) {
      response = await performRequest(url, init, correlationId, refreshedAccessToken);
    }
  }

  if (!response.ok) {
    let problem: ProblemDetails | undefined;
    try {
      problem = (await response.json()) as ProblemDetails;
    } catch {
      problem = undefined;
    }

    throw new ApiError(
      problem?.detail ?? problem?.title ?? `Request failed with status ${response.status}.`,
      response.status,
      problem?.errorCode ?? 'http_error',
      problem?.correlationId ?? response.headers.get('X-Correlation-ID') ?? correlationId,
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function getApiBaseUrl(): string {
  return API_BASE_URL;
}

export function resolveAssetUrl(pathOrUrl: string): string {
  if (/^https?:\/\//i.test(pathOrUrl)) {
    return pathOrUrl;
  }
  const normalized = pathOrUrl.startsWith('/') ? pathOrUrl : `/${pathOrUrl}`;
  return `${API_BASE_URL}${normalized}`;
}
