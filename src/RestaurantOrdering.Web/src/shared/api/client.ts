import { ApiError, type ProblemDetails } from '../types/api';

const RAW_API_BASE_URL =
  import.meta.env.VITE_API_BASE_URL?.replace(/\/+$/, '') || '';
const USE_VITE_PROXY = import.meta.env.DEV && import.meta.env.VITE_USE_PROXY !== 'false';
const API_BASE_URL = USE_VITE_PROXY ? '' : RAW_API_BASE_URL || 'http://localhost:5000';

interface AuthHandlers {
  getAccessToken: () => string | null;
  refreshSession: () => Promise<string | null>;
}

let authHandlers: AuthHandlers | null = null;

export function configureAuthHandlers(handlers: AuthHandlers | null): void {
  authHandlers = handlers;
}

export function getCurrentAccessToken(): string | null {
  return authHandlers?.getAccessToken() ?? null;
}

function generateCorrelationId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID().replace(/-/g, '');
  }
  return `${Date.now().toString(16)}${Math.random().toString(16).slice(2, 10)}`;
}

export interface RequestOptions extends Omit<RequestInit, 'headers'> {
  headers?: Record<string, string>;
  skipAuth?: boolean;
}

async function performFetch(
  url: string,
  options: RequestOptions,
  correlationId: string,
  accessToken: string | null,
): Promise<Response> {
  const isFormData = typeof FormData !== 'undefined' && options.body instanceof FormData;
  const headers: Record<string, string> = {
    Accept: 'application/json',
    ...(isFormData ? {} : { 'Content-Type': 'application/json' }),
    'X-Correlation-ID': correlationId,
    ...options.headers,
  };

  if (!options.skipAuth && accessToken) {
    headers.Authorization = `Bearer ${accessToken}`;
  }

  try {
    return await fetch(url, {
      ...options,
      headers,
    });
  } catch (networkError) {
    const targetLabel = API_BASE_URL || 'same-origin Vite proxy';
    throw new ApiError(
      networkError instanceof Error
        ? `Cannot reach API (${targetLabel}): ${networkError.message}. Verify the backend server is running.`
        : `Cannot reach API (${targetLabel}). Verify the backend server is running.`,
      0,
      'network_error',
      correlationId,
    );
  }
}

async function executeAuthorizedRequest(path: string, options: RequestOptions = {}): Promise<Response> {
  const correlationId = generateCorrelationId();
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  const url = `${API_BASE_URL}${normalizedPath}`;

  let response = await performFetch(
    url,
    options,
    correlationId,
    authHandlers?.getAccessToken() ?? null,
  );

  if (response.status === 401 && !options.skipAuth && authHandlers) {
    const refreshedAccessToken = await authHandlers.refreshSession();
    if (refreshedAccessToken) {
      response = await performFetch(url, options, correlationId, refreshedAccessToken);
    }
  }

  const responseCorrelationId = response.headers.get('X-Correlation-ID') ?? correlationId;

  if (!response.ok) {
    let problem: ProblemDetails | undefined;
    const contentType = response.headers.get('content-type') ?? '';
    if (contentType.includes('application/json') || contentType.includes('problem+json')) {
      try {
        problem = (await response.json()) as ProblemDetails;
      } catch {
        problem = undefined;
      }
    }

    throw new ApiError(
      problem?.detail ?? problem?.title ?? `Request failed with status ${response.status}.`,
      response.status,
      problem?.errorCode ?? 'http_error',
      problem?.correlationId ?? responseCorrelationId,
      problem?.errors,
    );
  }

  return response;
}

export async function apiFetch<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await executeAuthorizedRequest(path, options);

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export async function apiFetchBlob(
  path: string,
  options: RequestOptions = {},
): Promise<{ blob: Blob; fileName: string | null }> {
  const response = await executeAuthorizedRequest(path, {
    ...options,
    headers: {
      Accept: 'text/csv, application/octet-stream, */*',
      ...options.headers,
    },
  });

  const disposition = response.headers.get('content-disposition') ?? '';
  const match = /filename\*?=(?:UTF-8''|")?([^";]+)/i.exec(disposition);
  const fileName = match?.[1] ? match[1].replace(/"/g, '').trim() : null;

  return { blob: await response.blob(), fileName };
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
