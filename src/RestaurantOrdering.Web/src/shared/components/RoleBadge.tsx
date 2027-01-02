const ROLE_META: Record<string, { label: string; className: string }> = {
  PlatformAdmin: { label: 'Platform Admin', className: 'role-platform-admin' },
  TenantOwner: { label: 'Tenant Owner', className: 'role-tenant-owner' },
  BranchManager: { label: 'Branch Manager', className: 'role-branch-manager' },
  Staff: { label: 'Staff', className: 'role-staff' },
  KitchenStaff: { label: 'Kitchen Staff', className: 'role-kitchen-staff' },
};

export function formatRoleLabel(role: string): string {
  return ROLE_META[role]?.label ?? role;
}

export function RoleBadge({ role, compact = false }: { role: string; compact?: boolean }) {
  const meta = ROLE_META[role] ?? { label: role, className: 'role-default' };

  return (
    <span
      className={`role-badge ${meta.className}${compact ? ' role-badge-compact' : ''}`}
      title={`Role: ${role}`}
    >
      {meta.label}
    </span>
  );
}

export function RoleBadgeList({
  roles,
  compact = false,
}: {
  roles: string[];
  compact?: boolean;
}) {
  if (roles.length === 0) {
    return <span className="role-badge role-default">No Role</span>;
  }

  return (
    <span className="role-badge-list" aria-label={`Roles: ${roles.map(formatRoleLabel).join(', ')}`}>
      {roles.map((role) => (
        <RoleBadge key={role} role={role} compact={compact} />
      ))}
    </span>
  );
}
