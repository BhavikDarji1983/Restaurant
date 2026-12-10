import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { Navigate, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { apiFetch } from '../../shared/api/client';
import { ApiError, type AuthResponseDto } from '../../shared/types/api';
import { useAuth } from './AuthContext';

const registerSchema = z.object({
  tenantName: z.string().trim().min(2, 'Organization name is required.'),
  tenantSlug: z
    .string()
    .trim()
    .regex(/^[a-z0-9]+(?:-[a-z0-9]+)*$/, 'Use lowercase letters, numbers, and hyphens.'),
  restaurantName: z.string().trim().min(2, 'Restaurant name is required.'),
  branchName: z.string().trim().min(2, 'Initial branch name is required.'),
  branchCode: z
    .string()
    .trim()
    .regex(/^[A-Za-z0-9_-]+$/, 'Use letters, numbers, hyphens, or underscores.'),
  timeZoneId: z.string().trim().min(2, 'Time zone is required.'),
  currencyCode: z
    .string()
    .trim()
    .regex(/^[A-Za-z]{3}$/, 'Enter a 3-letter currency code (e.g. INR, USD).'),
  ownerFullName: z.string().trim().min(2, 'Your full name is required.'),
  ownerEmail: z.string().trim().email('Enter a valid email address.'),
  ownerPassword: z
    .string()
    .min(8, 'Password must be at least 8 characters.')
    .regex(/[A-Z]/, 'Password must include at least one uppercase letter.')
    .regex(/[a-z]/, 'Password must include at least one lowercase letter.')
    .regex(/[0-9]/, 'Password must include at least one digit.'),
});

type RegisterFormValues = z.infer<typeof registerSchema>;

export function RegisterPage() {
  const { isAuthenticated, applyAuthSession } = useAuth();
  const navigate = useNavigate();
  const [serverError, setServerError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<RegisterFormValues>({
    resolver: zodResolver(registerSchema),
    defaultValues: {
      tenantName: '',
      tenantSlug: '',
      restaurantName: '',
      branchName: 'Main Dining',
      branchCode: 'MAIN',
      timeZoneId: 'UTC',
      currencyCode: 'INR',
      ownerFullName: '',
      ownerEmail: '',
      ownerPassword: '',
    },
  });

  if (isAuthenticated) {
    return <Navigate to="/dashboard" replace />;
  }

  const onSubmit = async (values: RegisterFormValues) => {
    setServerError(null);
    try {
      const response = await apiFetch<AuthResponseDto>('/api/v1/onboarding/register', {
        method: 'POST',
        skipAuth: true,
        body: JSON.stringify(values),
      });
      applyAuthSession(response);
      navigate('/dashboard', { replace: true });
    } catch (error) {
      if (error instanceof ApiError) {
        const fieldMessages = error.fieldErrors
          ? Object.values(error.fieldErrors).flat().filter(Boolean)
          : [];
        setServerError(
          fieldMessages.length > 0 ? `${error.message} ${fieldMessages.join(' ')}` : error.message,
        );
      } else {
        setServerError('Registration failed. Please check inputs.');
      }
    }
  };

  return (
    <section aria-labelledby="register-heading" style={{ maxWidth: 640, margin: '1rem auto' }}>
      <div className="card">
        <h1 id="register-heading" style={{ marginTop: 0, fontSize: '1.35rem' }}>
          Onboard Restaurant Organization
        </h1>
        <p style={{ color: 'var(--color-text-muted)', marginTop: 0 }}>
          Create your tenant workspace, first restaurant, initial branch, and owner account.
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
          <div className="meta-grid" style={{ marginTop: 0 }}>
            <FormInput label="Organization Name" id="tenantName" error={errors.tenantName?.message}>
              <input id="tenantName" {...register('tenantName')} style={inputStyle} />
            </FormInput>
            <FormInput label="Organization Slug" id="tenantSlug" error={errors.tenantSlug?.message}>
              <input id="tenantSlug" placeholder="spice-garden" {...register('tenantSlug')} style={inputStyle} />
            </FormInput>
            <FormInput label="Restaurant Name" id="restaurantName" error={errors.restaurantName?.message}>
              <input id="restaurantName" {...register('restaurantName')} style={inputStyle} />
            </FormInput>
            <FormInput label="Initial Branch Name" id="branchName" error={errors.branchName?.message}>
              <input id="branchName" {...register('branchName')} style={inputStyle} />
            </FormInput>
            <FormInput label="Branch Code" id="branchCode" error={errors.branchCode?.message}>
              <input id="branchCode" {...register('branchCode')} style={inputStyle} />
            </FormInput>
            <FormInput label="Currency (ISO 3-letter)" id="currencyCode" error={errors.currencyCode?.message}>
              <input id="currencyCode" maxLength={3} {...register('currencyCode')} style={inputStyle} />
            </FormInput>
            <FormInput label="Time Zone" id="timeZoneId" error={errors.timeZoneId?.message}>
              <input id="timeZoneId" {...register('timeZoneId')} style={inputStyle} />
            </FormInput>
            <FormInput label="Owner Full Name" id="ownerFullName" error={errors.ownerFullName?.message}>
              <input id="ownerFullName" {...register('ownerFullName')} style={inputStyle} />
            </FormInput>
            <FormInput label="Owner Email" id="ownerEmail" error={errors.ownerEmail?.message}>
              <input id="ownerEmail" type="email" {...register('ownerEmail')} style={inputStyle} />
            </FormInput>
            <FormInput label="Owner Password" id="ownerPassword" error={errors.ownerPassword?.message}>
              <input id="ownerPassword" type="password" {...register('ownerPassword')} style={inputStyle} />
            </FormInput>
          </div>

          <button type="submit" className="btn" disabled={isSubmitting} style={{ marginTop: '1.25rem', width: '100%' }}>
            {isSubmitting ? 'Creating workspace...' : 'Create Restaurant Workspace'}
          </button>
        </form>
      </div>
    </section>
  );
}

const inputStyle: React.CSSProperties = {
  width: '100%',
  padding: '0.5rem 0.625rem',
  borderRadius: 6,
  border: '1px solid var(--color-border)',
  fontSize: '0.95rem',
};

function FormInput({
  label,
  id,
  error,
  children,
}: {
  label: string;
  id: string;
  error?: string;
  children: React.ReactNode;
}) {
  return (
    <div>
      <label htmlFor={id} style={{ display: 'block', fontWeight: 600, fontSize: '0.875rem', marginBottom: 4 }}>
        {label}
      </label>
      {children}
      {error ? (
        <p role="alert" style={{ color: 'var(--color-error-text)', margin: '0.25rem 0 0', fontSize: '0.8rem' }}>
          {error}
        </p>
      ) : null}
    </div>
  );
}
