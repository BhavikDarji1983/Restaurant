import { zodResolver } from '@hookform/resolvers/zod';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { apiFetch } from '../../shared/api/client';
import { RoleBadgeList } from '../../shared/components/RoleBadge';
import {
  ApiError,
  type BranchSummaryDto,
  type CreateStaffUserRequest,
  type StaffMemberDto,
  type TenantAssignableRole,
} from '../../shared/types/api';

const BRANCH_SCOPED_ROLES = new Set<TenantAssignableRole>([
  'BranchManager',
  'Staff',
  'KitchenStaff',
]);

const ROLE_OPTIONS: Array<{ value: TenantAssignableRole; label: string; hint: string }> = [
  { value: 'BranchManager', label: 'Branch Manager', hint: 'Orders, KDS, payments, refunds, menu, tables, reports' },
  { value: 'Staff', label: 'Staff', hint: 'Orders console & cash payment capture' },
  { value: 'KitchenStaff', label: 'Kitchen Staff', hint: 'Kitchen display queue (Preparing → Ready)' },
  { value: 'TenantOwner', label: 'Tenant Owner', hint: 'Full tenant access (branch assignment optional)' },
];

const createStaffSchema = z
  .object({
    fullName: z.string().trim().min(2, 'Full name is required (min 2 characters).').max(200),
    email: z.string().trim().email('Enter a valid email address.').max(256),
    password: z
      .string()
      .min(8, 'Password must be at least 8 characters.')
      .max(128, 'Password must be 128 characters or fewer.')
      .regex(/[A-Z]/, 'Password must include at least one uppercase letter.')
      .regex(/[a-z]/, 'Password must include at least one lowercase letter.')
      .regex(/[0-9]/, 'Password must include at least one digit.'),
    role: z.enum(['BranchManager', 'Staff', 'KitchenStaff', 'TenantOwner']),
    branchIds: z.array(z.string()),
  })
  .superRefine((values, ctx) => {
    if (BRANCH_SCOPED_ROLES.has(values.role) && values.branchIds.length === 0) {
      ctx.addIssue({
        code: z.ZodIssueCode.custom,
        path: ['branchIds'],
        message: 'Select at least one branch for branch-scoped roles.',
      });
    }
  });

type CreateStaffFormValues = z.infer<typeof createStaffSchema>;

interface CreateStaffFormProps {
  tenantId: string;
  branches: BranchSummaryDto[];
  defaultBranchId: string;
  onCreated: (member: StaffMemberDto) => void;
  onCancel?: () => void;
}

export function CreateStaffForm({
  tenantId,
  branches,
  defaultBranchId,
  onCreated,
  onCancel,
}: CreateStaffFormProps) {
  const [serverError, setServerError] = useState<string | null>(null);
  const [createdMember, setCreatedMember] = useState<StaffMemberDto | null>(null);

  const {
    register,
    handleSubmit,
    watch,
    setValue,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<CreateStaffFormValues>({
    resolver: zodResolver(createStaffSchema),
    defaultValues: {
      fullName: '',
      email: '',
      password: '',
      role: 'BranchManager',
      branchIds: defaultBranchId ? [defaultBranchId] : [],
    },
  });

  const selectedRole = watch('role');
  const selectedBranchIds = watch('branchIds');
  const requiresBranch = BRANCH_SCOPED_ROLES.has(selectedRole);

  useEffect(() => {
    if (selectedBranchIds.length === 0 && defaultBranchId) {
      setValue('branchIds', [defaultBranchId], { shouldValidate: false });
    }
  }, [defaultBranchId, selectedBranchIds.length, setValue]);

  const toggleBranch = (branchId: string) => {
    const exists = selectedBranchIds.includes(branchId);
    const next = exists
      ? selectedBranchIds.filter((id) => id !== branchId)
      : [...selectedBranchIds, branchId];
    setValue('branchIds', next, { shouldValidate: true });
  };

  const onSubmit = async (values: CreateStaffFormValues) => {
    setServerError(null);
    setCreatedMember(null);

    const payload: CreateStaffUserRequest = {
      fullName: values.fullName.trim(),
      email: values.email.trim(),
      password: values.password,
      role: values.role,
      branchIds: values.branchIds,
    };

    try {
      const created = await apiFetch<StaffMemberDto>(`/api/v1/tenants/${tenantId}/staff`, {
        method: 'POST',
        body: JSON.stringify(payload),
      });
      setCreatedMember(created);
      onCreated(created);
      reset({
        fullName: '',
        email: '',
        password: '',
        role: values.role,
        branchIds: defaultBranchId ? [defaultBranchId] : values.branchIds,
      });
    } catch (error) {
      if (error instanceof ApiError) {
        const fieldMessages = error.fieldErrors
          ? Object.values(error.fieldErrors).flat().filter(Boolean)
          : [];
        setServerError(
          fieldMessages.length > 0 ? `${error.message} ${fieldMessages.join(' ')}` : error.message,
        );
      } else {
        setServerError('Failed to create staff member. Please check inputs and try again.');
      }
    }
  };

  return (
    <div className="card">
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          gap: '0.75rem',
          flexWrap: 'wrap',
          marginBottom: '0.75rem',
        }}
      >
        <div>
          <h3 style={{ margin: 0, fontSize: '1.05rem' }}>Add Staff Member</h3>
          <p style={{ margin: '0.2rem 0 0', fontSize: '0.85rem', color: 'var(--color-text-muted)' }}>
            Create a Branch Manager, Staff, Kitchen Staff, or Tenant Owner login.
          </p>
        </div>
        {onCancel ? (
          <button
            type="button"
            className="btn"
            style={{ background: '#52525b', padding: '0.35rem 0.75rem', fontSize: '0.85rem' }}
            onClick={onCancel}
          >
            Close
          </button>
        ) : null}
      </div>

      {serverError ? (
        <div
          role="alert"
          style={{
            marginBottom: '0.85rem',
            padding: '0.65rem 0.85rem',
            borderRadius: 8,
            background: 'var(--color-error-bg)',
            color: 'var(--color-error-text)',
          }}
        >
          {serverError}
        </div>
      ) : null}

      {createdMember ? (
        <div
          role="status"
          style={{
            marginBottom: '0.85rem',
            padding: '0.65rem 0.85rem',
            borderRadius: 8,
            background: 'var(--color-success-bg)',
            color: 'var(--color-success-text)',
            display: 'flex',
            alignItems: 'center',
            flexWrap: 'wrap',
            gap: '0.5rem',
          }}
        >
          <span>
            Created <strong>{createdMember.fullName}</strong> ({createdMember.email})
          </span>
          <RoleBadgeList roles={createdMember.roles} compact />
        </div>
      ) : null}

      <form
        onSubmit={(e) => void handleSubmit(onSubmit)(e)}
        noValidate
        style={{ display: 'grid', gap: '0.9rem' }}
      >
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))',
            gap: '0.85rem',
          }}
        >
          <div>
            <label htmlFor="staff-full-name" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Full Name
            </label>
            <input
              id="staff-full-name"
              type="text"
              placeholder="e.g. Priya Sharma"
              {...register('fullName')}
              style={{
                width: '100%',
                padding: '0.55rem 0.7rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
              }}
            />
            {errors.fullName ? (
              <p role="alert" style={{ margin: '0.25rem 0 0', color: 'var(--color-error-text)', fontSize: '0.82rem' }}>
                {errors.fullName.message}
              </p>
            ) : null}
          </div>

          <div>
            <label htmlFor="staff-email" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Email / Login Username
            </label>
            <input
              id="staff-email"
              type="email"
              placeholder="e.g. kitchen@yourrestaurant.com"
              {...register('email')}
              style={{
                width: '100%',
                padding: '0.55rem 0.7rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
              }}
            />
            {errors.email ? (
              <p role="alert" style={{ margin: '0.25rem 0 0', color: 'var(--color-error-text)', fontSize: '0.82rem' }}>
                {errors.email.message}
              </p>
            ) : null}
          </div>

          <div>
            <label htmlFor="staff-password" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Temporary Password
            </label>
            <input
              id="staff-password"
              type="password"
              autoComplete="new-password"
              placeholder="Min 8 chars, upper, lower, digit"
              {...register('password')}
              style={{
                width: '100%',
                padding: '0.55rem 0.7rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
              }}
            />
            {errors.password ? (
              <p role="alert" style={{ margin: '0.25rem 0 0', color: 'var(--color-error-text)', fontSize: '0.82rem' }}>
                {errors.password.message}
              </p>
            ) : null}
          </div>

          <div>
            <label htmlFor="staff-role" style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
              Role
            </label>
            <select
              id="staff-role"
              {...register('role')}
              style={{
                width: '100%',
                padding: '0.55rem 0.7rem',
                borderRadius: 8,
                border: '1px solid var(--color-border)',
                background: '#ffffff',
              }}
            >
              {ROLE_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
            <p style={{ margin: '0.25rem 0 0', fontSize: '0.8rem', color: 'var(--color-text-muted)' }}>
              {ROLE_OPTIONS.find((o) => o.value === selectedRole)?.hint}
            </p>
          </div>
        </div>

        <div>
          <span style={{ display: 'block', fontWeight: 600, marginBottom: 6 }}>
            Assign Branches {requiresBranch ? '(required)' : '(optional)'}
          </span>
          {branches.length === 0 ? (
            <p style={{ margin: 0, fontSize: '0.85rem', color: 'var(--color-text-muted)' }}>
              No active branches available.
            </p>
          ) : (
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: '0.6rem' }}>
              {branches.map((branch) => {
                const checked = selectedBranchIds.includes(branch.id);
                return (
                  <label
                    key={branch.id}
                    style={{
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: '0.4rem',
                      padding: '0.4rem 0.75rem',
                      borderRadius: 8,
                      border: `1px solid ${checked ? 'var(--color-primary)' : 'var(--color-border)'}`,
                      background: checked ? '#fffbeb' : '#ffffff',
                      cursor: 'pointer',
                      fontSize: '0.875rem',
                    }}
                  >
                    <input
                      type="checkbox"
                      checked={checked}
                      onChange={() => toggleBranch(branch.id)}
                    />
                    <span>
                      <strong>{branch.name}</strong> ({branch.code})
                    </span>
                  </label>
                );
              })}
            </div>
          )}
          {errors.branchIds ? (
            <p role="alert" style={{ margin: '0.25rem 0 0', color: 'var(--color-error-text)', fontSize: '0.82rem' }}>
              {errors.branchIds.message}
            </p>
          ) : null}
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <button type="submit" className="btn" disabled={isSubmitting}>
            {isSubmitting ? 'Creating...' : 'Create Staff Account'}
          </button>
        </div>
      </form>
    </div>
  );
}
