import { useQuery } from '@tanstack/react-query';
import { Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { apiFetch, getApiBaseUrl } from '../src/api/client';
import type { HealthReportDto, SystemInfoDto } from '../src/types/api';

export default function FoundationStatusScreen() {
  const infoQuery = useQuery({
    queryKey: ['system', 'info'],
    queryFn: () => apiFetch<SystemInfoDto>('/api/v1/system/info'),
  });

  const healthQuery = useQuery({
    queryKey: ['system', 'health', 'ready'],
    queryFn: () => apiFetch<HealthReportDto>('/health/ready'),
    retry: 0,
  });

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content}>
        <View style={styles.card}>
          <Text style={styles.title}>Mobile Foundation Status</Text>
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
});
