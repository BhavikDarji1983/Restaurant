export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  traceId?: string;
  correlationId?: string;
  errorCode?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  public readonly status: number;
  public readonly errorCode: string;
  public readonly correlationId?: string;

  constructor(
    message: string,
    status: number,
    errorCode = 'api_error',
    correlationId?: string,
  ) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.errorCode = errorCode;
    this.correlationId = correlationId;
  }
}

export interface SystemInfoDto {
  service: string;
  version: string;
  environment: string;
  utcTime: string;
}

export interface HealthReportDto {
  status: string;
  totalDurationMs: number;
  checks: Array<{
    name: string;
    status: string;
    durationMs: number;
  }>;
}
