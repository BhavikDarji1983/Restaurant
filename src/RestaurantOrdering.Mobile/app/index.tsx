import { useQuery } from '@tanstack/react-query';
import { useFocusEffect, useRouter } from 'expo-router';
import { useCallback, useState } from 'react';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { apiFetch, getApiBaseUrl } from '../src/api/client';
import { useAuth } from '../src/auth/AuthContext';
import { loadGuestSessionToken } from '../src/auth/tokenStorage';
import { BrandBanner } from '../src/components/BrandBanner';
import { RoleBadgeList } from '../src/components/RoleBadge';
import type {
  GuestSessionInfoDto,
  HealthReportDto,
  SystemInfoDto,
  TenantBrandingDto,
} from '../src/types/api';

export default function FoundationStatusScreen() {
  const router = useRouter();
  const { user, isAuthenticated, isInitializing, logout } = useAuth();
  const [guestToken, setGuestToken] = useState<string | null>(null);

  useFocusEffect(
    useCallback(() => {
      let active = true;
      void loadGuestSessionToken().then((token) => {
        if (active) {
          setGuestToken(token);
        }
      });
      return () => {
        active = false;
      };
    }, []),
  );

  const tenantId = isAuthenticated ? (user?.tenantId ?? '') : '';

  const brandingQuery = useQuery({
    queryKey: ['mobile', 'tenant', tenantId, 'branding'],
    queryFn: () => apiFetch<TenantBrandingDto>(`/api/v1/tenants/${tenantId}/branding`),
    enabled: Boolean(tenantId),
    staleTime: 60_000,
  });

  const guestSessionQuery = useQuery({
    queryKey: ['mobile', 'guest-session', guestToken],
    queryFn: () =>
      apiFetch<GuestSessionInfoDto>('/api/v1/public/sessions/current', {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': guestToken! },
      }),
    enabled: Boolean(!tenantId && guestToken),
    retry: 0,
  });

  const activeBrand = tenantId
    ? {
        displayName:
          brandingQuery.data?.brandDisplayName?.trim() ||
          brandingQuery.data?.tenantName ||
          user?.tenantName ||
          'RestaurantOrdering',
        logoUrl: brandingQuery.data?.logoUrl ?? null,
        primaryColorHex: brandingQuery.data?.primaryColorHex ?? null,
        subtitle:
          brandingQuery.data?.supportEmail || brandingQuery.data?.supportPhone || null,
      }
    : guestSessionQuery.data
      ? {
          displayName:
            guestSessionQuery.data.brandDisplayName?.trim() ||
            guestSessionQuery.data.restaurantName,
          logoUrl: guestSessionQuery.data.logoUrl ?? null,
          primaryColorHex: guestSessionQuery.data.primaryColorHex ?? null,
          subtitle: `${guestSessionQuery.data.branchName} · Table ${guestSessionQuery.data.tableNumber}`,
        }
      : null;

  const infoQuery = useQuery({
    queryKey: ['system', 'info'],
    queryFn: () => apiFetch<SystemInfoDto>('/api/v1/system/info', { skipAuth: true }),
  });

  const healthQuery = useQuery({
    queryKey: ['system', 'health', 'ready'],
    queryFn: () => apiFetch<HealthReportDto>('/health/ready', { skipAuth: true }),
    retry: 0,
  });

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content}>
        {activeBrand ? (
          <View style={styles.card}>
            <BrandBanner
              displayName={activeBrand.displayName}
              logoUrl={activeBrand.logoUrl}
              primaryColorHex={activeBrand.primaryColorHex}
              subtitle={activeBrand.subtitle}
              size={56}
            />
          </View>
        ) : null}

        <View style={styles.card}>
          <Text style={styles.title}>Customer Ordering</Text>
          <Text style={styles.muted}>
            Scan a table QR code to begin a dining session.
          </Text>
          <Pressable
            accessibilityRole="button"
            style={styles.button}
            onPress={() => router.push('/scan')}
          >
            <Text style={styles.buttonText}>Scan Table QR Code</Text>
          </Pressable>
        </View>

        <View style={styles.card}>
          <Text style={styles.title}>Staff & Kitchen Session</Text>
          {isInitializing ? (
            <Text style={styles.muted}>Restoring secure session...</Text>
          ) : isAuthenticated && user ? (
            <>
              <Text style={styles.successTitle}>
                Signed in: {user.fullName?.trim() || user.email}
              </Text>
              {user.fullName?.trim() &&
              user.fullName.trim().toLowerCase() !== user.email.trim().toLowerCase() ? (
                <Text style={styles.rowText}>Email: {user.email}</Text>
              ) : null}
              <Text style={styles.rowText}>Tenant: {user.tenantName ?? 'Platform'}</Text>
              <RoleBadgeList roles={user.roles} />
              <Text style={styles.rowText}>
                Assigned Branches:{' '}
                {user.assignedBranches.length > 0
                  ? user.assignedBranches.map((b) => b.name).join(', ')
                  : 'All / None'}
              </Text>
              <Pressable
                accessibilityRole="button"
                style={styles.secondaryButton}
                onPress={() => router.push('/profile')}
              >
                <Text style={styles.secondaryButtonText}>Edit Profile</Text>
              </Pressable>
              <Pressable
                accessibilityRole="button"
                style={styles.button}
                onPress={() => router.push('/staff-orders')}
              >
                <Text style={styles.buttonText}>Staff Orders Console</Text>
              </Pressable>
              <Pressable
                accessibilityRole="button"
                style={styles.button}
                onPress={() => router.push('/kitchen')}
              >
                <Text style={styles.buttonText}>Kitchen Display (KDS)</Text>
              </Pressable>
              <Pressable
                accessibilityRole="button"
                style={styles.secondaryButton}
                onPress={() => void logout()}
              >
                <Text style={styles.secondaryButtonText}>Sign Out</Text>
              </Pressable>
            </>
          ) : (
            <>
              <Text style={styles.muted}>Not signed in.</Text>
              <Pressable
                accessibilityRole="button"
                style={styles.button}
                onPress={() => router.push('/login')}
              >
                <Text style={styles.buttonText}>Staff Sign In</Text>
              </Pressable>
            </>
          )}
        </View>

        <View style={styles.card}>
          <Text style={styles.title}>API Foundation Status</Text>
          <Text style={styles.muted}>API Base URL: {getApiBaseUrl()}</Text>
          <Pressable
            accessibilityRole="button"
            style={styles.button}
            onPress={() => {
              void infoQuery.refetch();
              void healthQuery.refetch();
            }}
          >
            <Text style={styles.buttonText}>
              {infoQuery.isFetching || healthQuery.isFetching ? 'Checking...' : 'Refresh Status'}
            </Text>
          </Pressable>
        </View>

        {infoQuery.isLoading ? (
          <View style={styles.card}>
            <Text style={styles.cardHeading}>Connecting to API...</Text>
          </View>
        ) : infoQuery.isError ? (
          <View style={styles.card}>
            <Text style={styles.errorTitle}>API Unreachable</Text>
            <Text style={styles.muted}>{infoQuery.error.message}</Text>
          </View>
        ) : infoQuery.data ? (
          <View style={styles.card}>
            <Text style={styles.successTitle}>API Connected</Text>
            <Text style={styles.rowText}>Service: {infoQuery.data.service}</Text>
            <Text style={styles.rowText}>Version: {infoQuery.data.version}</Text>
            <Text style={styles.rowText}>Environment: {infoQuery.data.environment}</Text>
          </View>
        ) : null}

        {healthQuery.isError ? (
          <View style={styles.card}>
            <Text style={styles.errorTitle}>Readiness Check Failed</Text>
            <Text style={styles.muted}>{healthQuery.error.message}</Text>
          </View>
        ) : healthQuery.data ? (
          <View style={styles.card}>
            <Text style={styles.cardHeading}>Readiness: {healthQuery.data.status}</Text>
            {healthQuery.data.checks.map((check) => (
              <Text key={check.name} style={styles.rowText}>
                {check.name}: {check.status} ({check.durationMs} ms)
              </Text>
            ))}
          </View>
        ) : null}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
  },
  content: {
    padding: 16,
    gap: 12,
  },
  card: {
    backgroundColor: '#ffffff',
    borderRadius: 12,
    padding: 16,
    borderWidth: 1,
    borderColor: '#e4e4e7',
    gap: 8,
  },
  title: {
    fontSize: 18,
    fontWeight: '700',
    color: '#18181b',
  },
  cardHeading: {
    fontSize: 16,
    fontWeight: '600',
    color: '#18181b',
  },
  muted: {
    fontSize: 14,
    color: '#52525b',
  },
  rowText: {
    fontSize: 14,
    color: '#18181b',
  },
  successTitle: {
    fontSize: 15,
    fontWeight: '700',
    color: '#065f46',
  },
  errorTitle: {
    fontSize: 15,
    fontWeight: '700',
    color: '#991b1b',
  },
  button: {
    marginTop: 4,
    backgroundColor: '#b45309',
    paddingVertical: 12,
    paddingHorizontal: 16,
    borderRadius: 8,
    alignItems: 'center',
    minHeight: 44,
    justifyContent: 'center',
  },
  buttonText: {
    color: '#ffffff',
    fontWeight: '600',
    fontSize: 14,
  },
  secondaryButton: {
    marginTop: 4,
    backgroundColor: '#f4f4f5',
    borderWidth: 1,
    borderColor: '#d4d4d8',
    paddingVertical: 12,
    paddingHorizontal: 16,
    borderRadius: 8,
    alignItems: 'center',
    minHeight: 44,
    justifyContent: 'center',
  },
  secondaryButtonText: {
    color: '#18181b',
    fontWeight: '600',
    fontSize: 14,
  },
});
