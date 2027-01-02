import { StyleSheet, Text, View } from 'react-native';

const ROLE_META: Record<string, { label: string; bg: string; fg: string; border: string }> = {
  PlatformAdmin: {
    label: 'Platform Admin',
    bg: '#f3e8ff',
    fg: '#6b21a8',
    border: '#d8b4fe',
  },
  TenantOwner: {
    label: 'Tenant Owner',
    bg: '#dbeafe',
    fg: '#1e40af',
    border: '#93c5fd',
  },
  BranchManager: {
    label: 'Branch Manager',
    bg: '#d1fae5',
    fg: '#065f46',
    border: '#6ee7b7',
  },
  Staff: {
    label: 'Staff',
    bg: '#fef3c7',
    fg: '#92400e',
    border: '#fcd34d',
  },
  KitchenStaff: {
    label: 'Kitchen Staff',
    bg: '#ffedd5',
    fg: '#9a3412',
    border: '#fdba74',
  },
};

export function RoleBadgeList({ roles }: { roles: string[] }) {
  const list = roles.length > 0 ? roles : ['None'];

  return (
    <View style={styles.list}>
      {list.map((role) => {
        const meta = ROLE_META[role] ?? {
          label: role === 'None' ? 'No Role' : role,
          bg: '#f4f4f5',
          fg: '#3f3f46',
          border: '#d4d4d8',
        };
        return (
          <View
            key={role}
            style={[styles.badge, { backgroundColor: meta.bg, borderColor: meta.border }]}
          >
            <Text style={[styles.badgeText, { color: meta.fg }]}>{meta.label}</Text>
          </View>
        );
      })}
    </View>
  );
}

export function SignedInUserStrip({
  fullName,
  email,
  roles,
}: {
  fullName: string;
  email: string;
  roles: string[];
}) {
  const showDistinctEmail =
    fullName.trim().length > 0 && fullName.trim().toLowerCase() !== email.trim().toLowerCase();

  return (
    <View style={styles.userStrip}>
      <View style={styles.userInfo}>
        <Text style={styles.userName}>{fullName.trim() || email}</Text>
        {showDistinctEmail ? <Text style={styles.userEmail}>{email}</Text> : null}
      </View>
      <RoleBadgeList roles={roles} />
    </View>
  );
}

const styles = StyleSheet.create({
  list: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 6,
    alignItems: 'center',
  },
  badge: {
    paddingHorizontal: 10,
    paddingVertical: 3,
    borderRadius: 999,
    borderWidth: 1,
  },
  badgeText: {
    fontSize: 12,
    fontWeight: '700',
  },
  userStrip: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 8,
    padding: 10,
    borderRadius: 8,
    borderWidth: 1,
    borderColor: '#e4e4e7',
    backgroundColor: '#f7f7f5',
  },
  userInfo: {
    flexShrink: 1,
  },
  userName: {
    fontSize: 14,
    fontWeight: '700',
    color: '#18181b',
  },
  userEmail: {
    fontSize: 12,
    color: '#52525b',
  },
});
