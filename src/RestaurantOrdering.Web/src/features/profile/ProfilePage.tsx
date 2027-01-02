import { zodResolver } from '@hookform/resolvers/zod';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import { Link } from 'react-router-dom';
import { z } from 'zod';
import { apiFetch } from '../../shared/api/client';
import { RoleBadgeList } from '../../shared/components/RoleBadge';
import { ApiError, type CurrentUserDto } from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';

const profileSchema = z.object({
  fullName: z
    .string()
    .trim()
    .min(2, 'Display name must be at least 2 characters.')
    .max(150, 'Display name must be 150 characters or fewer.'),
  phoneNumber: z
    .string()
    .trim()
    .max(40, 'Phone number must be 40 characters or fewer.')
    .optional(),
});

type ProfileFormValues = z.infer<typeof profileSchema>;

export function ProfilePage() {
  const { user, updateUserProfile } = useAuth();
  const [serverError, setServerError] = useState<string | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting, isDirty },
  } = useForm<ProfileFormValues>({
    resolver: zodResolver(profileSchema),
    defaultValues: {
      fullName: user?.fullName ?? '',
      phoneNumber: user?.phoneNumber ?? '',
    },
  });

  useEffect(() => {
    if (user) {
      reset({
        fullName: user.fullName ?? '',
        phoneNumber: user.phoneNumber ?? '',
      });
    }
  }, [user, reset]);

  if (!user) {
    return null;
  }

  const nameMatchesEmail =
    user.fullName.trim().toLowerCase() === user.email.trim().toLowerCase();

  const onSubmit = async (values: ProfileFormValues) => {
    setServerError(null);
    setSuccessMessage(null);
    try {
      const updated = await apiFetch<CurrentUserDto>('/api/v1/auth/me', {
        method: 'PUT',
        body: JSON.stringify({
          fullName: values.fullName.trim(),
          phoneNumber: values.phoneNumber?.trim() || null,
        }),
      });
      updateUserProfile(updated);
      reset({
        fullName: updated.fullName,
        phoneNumber: updated.phoneNumber ?? '',
      });
      setSuccessMessage('Profile updated successfully.');
    } catch (error) {
      if (error instanceof ApiError) {
        const fieldMessages = error.fieldErrors
          ? Object.values(error.fieldErrors).flat().filter(Boolean)
          : [];
        setServerError(
          fieldMessages.length > 0 ? `${error.message} ${fieldMessages.join(' ')}` : error.message,
        );
      } else {
        setServerError('Failed to update profile. Please try again.');
      }
    }
  };

  return (
    <section aria-labelledby="profile-heading" style={{ maxWidth: 680, margin: '0 auto' }}>
      <div className="card">
        <div
          style={{
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
            gap: '1rem',
            flexWrap: 'wrap',
          }}
        >
          <div>
            <h1 id="profile-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              My Profile
            </h1>
            <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>
              Update how your name appears across the header, dashboard, and order views.
            </p>
          </div>
          <Link to="/dashboard" className="btn" style={{ textDecoration: 'none' }}>
            Back to Workspace
          </Link>
        </div>

        <div className="meta-grid">
          <div className="meta-item">
            <div className="meta-label">Email</div>
            <div className="meta-value">{user.email}</div>
          </div>
          <div className="meta-item">
            <div className="meta-label">Tenant</div>
            <div className="meta-value">{user.tenantName ?? 'Platform Scope'}</div>
          </div>
          <div className="meta-item">
            <div className="meta-label">Roles</div>
            <div className="meta-value">
              <RoleBadgeList roles={user.roles} />
            </div>
          </div>
        </div>
      </div>

      <div className="card">
        <h2 style={{ marginTop: 0, fontSize: '1.1rem' }}>Profile Details</h2>

        {nameMatchesEmail ? (
          <div
            role="status"
            style={{
              marginBottom: '1rem',
              padding: '0.65rem 0.85rem',
              borderRadius: 8,
              background: 'var(--color-warning-bg)',
              color: 'var(--color-warning-text)',
              fontSize: '0.9rem',
            }}
          >
            Your display name currently matches your email address. Update it below so your name is
            easy to identify.
          </div>
        ) : null}

        {serverError ? (
          <div
            role="alert"
            style={{
              marginBottom: '1rem',
              padding: '0.65rem 0.85rem',
              borderRadius: 8,
              background: 'var(--color-error-bg)',
              color: 'var(--color-error-text)',
            }}
          >
            {serverError}
          </div>
        ) : null}

        {successMessage ? (
          <div
            role="status"
            style={{
              marginBottom: '1rem',
              padding: '0.65rem 0.85rem',
              borderRadius: 8,
              background: 'var(--color-success-bg)',
              color: 'var(--color-success-text)',
            }}
          >
            {successMessage}
          </div>
        ) : null}

        <form onSubmit={(e) => void handleSubmit(onSubmit)(e)} noValidate style={{ display: 'grid', gap: '1rem' }}>
          <div>
            <label htmlFor="profile-full-name" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Display Name / Full Name
            </label>
            <input
              id="profile-full-name"
              type="text"
              autoComplete="name"
              placeholder="e.g. Bhavik Darji"
              {...register('fullName')}
              style={{
                width: '100%',
                padding: '0.6rem 0.75rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
              }}
            />
            {errors.fullName ? (
              <p role="alert" style={{ margin: '0.25rem 0 0', color: 'var(--color-error-text)', fontSize: '0.85rem' }}>
                {errors.fullName.message}
              </p>
            ) : null}
          </div>

          <div>
            <label htmlFor="profile-email" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Email (read-only)
            </label>
            <input
              id="profile-email"
              type="email"
              value={user.email}
              disabled
              readOnly
              style={{
                width: '100%',
                padding: '0.6rem 0.75rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
                background: 'var(--color-bg)',
                color: 'var(--color-text-muted)',
              }}
            />
          </div>

          <div>
            <label htmlFor="profile-phone" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Phone Number (optional)
            </label>
            <input
              id="profile-phone"
              type="tel"
              autoComplete="tel"
              placeholder="e.g. +91-9876543210"
              {...register('phoneNumber')}
              style={{
                width: '100%',
                padding: '0.6rem 0.75rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
              }}
            />
            {errors.phoneNumber ? (
              <p role="alert" style={{ margin: '0.25rem 0 0', color: 'var(--color-error-text)', fontSize: '0.85rem' }}>
                {errors.phoneNumber.message}
              </p>
            ) : null}
          </div>

          <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
            <button type="submit" className="btn" disabled={isSubmitting || !isDirty}>
              {isSubmitting ? 'Saving...' : 'Save Profile'}
            </button>
            <button
              type="button"
              className="btn"
              style={{ background: '#52525b' }}
              disabled={isSubmitting || !isDirty}
              onClick={() => {
                reset({
                  fullName: user.fullName ?? '',
                  phoneNumber: user.phoneNumber ?? '',
                });
                setServerError(null);
                setSuccessMessage(null);
              }}
            >
              Reset
            </button>
          </div>
        </form>
      </div>
    </section>
  );
}
