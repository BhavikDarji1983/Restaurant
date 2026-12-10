export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  correlationId?: string;
  errorCode?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  public readonly status: number;
  public readonly errorCode: string;
  public readonly correlationId?: string;
  public readonly fieldErrors?: Record<string, string[]>;

  constructor(
    message: string,
    status: number,
    errorCode = 'api_error',
    correlationId?: string,
    fieldErrors?: Record<string, string[]>,
  ) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.errorCode = errorCode;
    this.correlationId = correlationId;
    this.fieldErrors = fieldErrors;
  }
}

export interface SystemInfoDto {
  service: string;
  version: string;
  environment: string;
  utcTime: string;
}

export interface HealthCheckItem {
  name: string;
  status: string;
  durationMs: number;
}

export interface HealthReportDto {
  status: string;
  totalDurationMs: number;
  checks: HealthCheckItem[];
}
