import { ApiError, type ProblemDetails } from '../types/api';

const API_BASE_URL =
  process.env.EXPO_PUBLIC_API_BASE_URL?.replace(/\/+$/, '') || 'http://localhost:5000';

function generateCorrelationId(): string {
  return `${Date.now().toString(16)}${Math.random().toString(16).slice(2, 10)}`;
}

export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const correlationId = generateCorrelationId();
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  const url = `${API_BASE_URL}${normalizedPath}`;

  let response: Response;
  try {
    response = await fetch(url, {
      ...init,
      headers: {
        Accept: 'application/json',
        'Content-Type': 'application/json',
        'X-Correlation-ID': correlationId,
        ...(init.headers as Record<string, string> | undefined),
      },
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

  return (await response.json()) as T;
}

export function getApiBaseUrl(): string {
  return API_BASE_URL;
}
