import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { ApiError } from '../../shared/types/api';
import { useAuth } from './AuthContext';

const loginSchema = z.object({
  email: z.string().trim().email('Enter a valid email address.'),
  password: z.string().min(1, 'Password is required.'),
});

type LoginFormValues = z.infer<typeof loginSchema>;

export function LoginPage() {
  const { isAuthenticated, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [serverError, setServerError] = useState<string | null>(null);

  const from = (location.state as { from?: { pathname?: string } } | null)?.from?.pathname ?? '/dashboard';

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  });

  if (isAuthenticated) {
    return <Navigate to={from} replace />;
  }

  const onSubmit = async (values: LoginFormValues) => {
    setServerError(null);
    try {
      await login(values.email, values.password);
      navigate(from, { replace: true });
    } catch (error) {
      if (error instanceof ApiError) {
        setServerError(error.message);
      } else {
        setServerError('Unable to sign in. Please try again.');
      }
    }
  };

  return (
    <section aria-labelledby="login-heading" style={{ maxWidth: 440, margin: '2rem auto' }}>
      <div className="card">
        <h1 id="login-heading" style={{ marginTop: 0, fontSize: '1.35rem' }}>
          Staff & Owner Sign In
        </h1>
        <p style={{ color: 'var(--color-text-muted)', marginTop: 0 }}>
          Sign in with your restaurant account to access tenant and branch operations.
        </p>

        {serverError ? (
          <div
            role="alert"
            style={{
              background: 'var(--color-error-bg)',
              color: 'var(--color-error-text)',
              padding: '0.75rem',
              borderRadius: 8,
              marginBottom: '1rem',
            }}
          >
            {serverError}
          </div>
        ) : null}

        <form onSubmit={(e) => void handleSubmit(onSubmit)(e)} noValidate>
          <div style={{ marginBottom: '1rem' }}>
            <label htmlFor="login-email" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Email
            </label>
            <input
              id="login-email"
              type="email"
              autoComplete="email"
              {...register('email')}
              aria-invalid={errors.email ? 'true' : 'false'}
              style={{
                width: '100%',
                padding: '0.625rem 0.75rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
                fontSize: '1rem',
              }}
            />
            {errors.email ? (
              <p role="alert" style={{ color: 'var(--color-error-text)', margin: '0.25rem 0 0', fontSize: '0.875rem' }}>
                {errors.email.message}
              </p>
            ) : null}
          </div>

          <div style={{ marginBottom: '1.25rem' }}>
            <label htmlFor="login-password" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Password
            </label>
            <input
              id="login-password"
              type="password"
              autoComplete="current-password"
              {...register('password')}
              aria-invalid={errors.password ? 'true' : 'false'}
              style={{
                width: '100%',
                padding: '0.625rem 0.75rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
                fontSize: '1rem',
              }}
            />
            {errors.password ? (
              <p role="alert" style={{ color: 'var(--color-error-text)', margin: '0.25rem 0 0', fontSize: '0.875rem' }}>
                {errors.password.message}
              </p>
            ) : null}
          </div>

          <button type="submit" className="btn" disabled={isSubmitting} style={{ width: '100%' }}>
            {isSubmitting ? 'Signing in...' : 'Sign In'}
          </button>
        </form>
      </div>
    </section>
  );
}
