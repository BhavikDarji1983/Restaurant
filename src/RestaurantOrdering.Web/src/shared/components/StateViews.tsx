import type { ReactNode } from 'react';

interface StateProps {
  title: string;
  description?: string;
  action?: ReactNode;
}

export function LoadingState({ title, description }: StateProps) {
  return (
    <div className="card" role="status" aria-live="polite">
      <p style={{ margin: 0, fontWeight: 600 }}>{title}</p>
      {description ? (
        <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>{description}</p>
      ) : null}
    </div>
  );
}

export function EmptyState({ title, description, action }: StateProps) {
  return (
    <div className="card">
      <h2 style={{ margin: '0 0 0.25rem', fontSize: '1.05rem' }}>{title}</h2>
      {description ? (
        <p style={{ margin: '0 0 0.75rem', color: 'var(--color-text-muted)' }}>{description}</p>
      ) : null}
      {action}
    </div>
  );
}

interface ErrorStateProps extends StateProps {
  onRetry?: () => void;
  retryLabel?: string;
}

export function ErrorState({
  title,
  description,
  onRetry,
  retryLabel = 'Retry',
}: ErrorStateProps) {
  return (
    <div className="card" role="alert">
      <span className="badge badge-error">Error</span>
      <h2 style={{ margin: '0.5rem 0 0.25rem', fontSize: '1.05rem' }}>{title}</h2>
      {description ? (
        <p style={{ margin: '0 0 0.75rem', color: 'var(--color-text-muted)' }}>{description}</p>
      ) : null}
      {onRetry ? (
        <button type="button" className="btn" onClick={onRetry}>
          {retryLabel}
        </button>
      ) : null}
    </div>
  );
}
