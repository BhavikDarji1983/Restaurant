import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import {
  ActivityIndicator,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  View,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { apiFetch } from '../src/api/client';
import { useAuth } from '../src/auth/AuthContext';
import { SignedInUserStrip } from '../src/components/RoleBadge';
import { useMobileBranchOrderHub } from '../src/realtime/useOrderHub';
import type { BranchSummaryDto, OrderDetailDto, OrderStatus } from '../src/types/api';

function formatElapsed(isoStart: string, nowMs: number): string {
  const diffSec = Math.max(0, Math.floor((nowMs - new Date(isoStart).getTime()) / 1000));
  const mins = Math.floor(diffSec / 60);
  const secs = diffSec % 60;
  return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
}

export default function KitchenScreen() {
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();

  const [selectedBranchId, setSelectedBranchId] = useState<string>('');
  const [nowMs, setNowMs] = useState(() => Date.now());
  const [actionError, setActionError] = useState<string | null>(null);

  useEffect(() => {
    const id = setInterval(() => setNowMs(Date.now()), 1000);
    return () => clearInterval(id);
  }, []);

  const branchesQuery = useQuery({
    queryKey: ['mobile', 'tenant', tenantId, 'branches'],
    queryFn: () => apiFetch<BranchSummaryDto[]>(`/api/v1/tenants/${tenantId}/branches`),
    enabled: Boolean(tenantId),
  });

  useEffect(() => {
    if (!selectedBranchId && branchesQuery.data && branchesQuery.data.length > 0) {
      setSelectedBranchId(branchesQuery.data[0].id);
    }
  }, [branchesQuery.data, selectedBranchId]);

  const realtimeStatus = useMobileBranchOrderHub({
    tenantId,
    branchId: selectedBranchId,
    enabled: Boolean(tenantId && selectedBranchId),
    onOrderEvent: () => {
      void queryClient.invalidateQueries({
        queryKey: ['mobile', 'branch', selectedBranchId, 'kitchen-queue'],
      });
    },
    onReconnect: () => {
      void queryClient.invalidateQueries({
        queryKey: ['mobile', 'branch', selectedBranchId, 'kitchen-queue'],
      });
    },
  });

  const queueQuery = useQuery({
    queryKey: ['mobile', 'branch', selectedBranchId, 'kitchen-queue'],
    queryFn: () =>
      apiFetch<OrderDetailDto[]>(
        `/api/v1/tenants/${tenantId}/branches/${selectedBranchId}/orders/kitchen-queue`,
      ),
    enabled: Boolean(tenantId && selectedBranchId),
  });

  const transitionMutation = useMutation({
    mutationFn: ({ orderId, targetStatus }: { orderId: string; targetStatus: OrderStatus }) =>
      apiFetch<OrderDetailDto>(
        `/api/v1/tenants/${tenantId}/branches/${selectedBranchId}/orders/${orderId}/transition`,
        {
          method: 'POST',
          body: JSON.stringify({ targetStatus }),
        },
      ),
    onSuccess: () => {
      setActionError(null);
      void queryClient.invalidateQueries({
        queryKey: ['mobile', 'branch', selectedBranchId, 'kitchen-queue'],
      });
    },
    onError: (err) => setActionError(err.message),
  });

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content}>
        <View style={styles.card}>
          <Text style={styles.title}>Kitchen Display ({realtimeStatus})</Text>
          {user ? (
            <SignedInUserStrip
              fullName={user.fullName}
              email={user.email}
              roles={user.roles}
            />
          ) : null}
          <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.chipRow}>
            {branchesQuery.data?.map((branch) => (
              <Pressable
                key={branch.id}
                style={[styles.chip, selectedBranchId === branch.id ? styles.chipActive : null]}
                onPress={() => setSelectedBranchId(branch.id)}
              >
                <Text style={selectedBranchId === branch.id ? styles.chipTextActive : styles.chipText}>
                  {branch.name}
                </Text>
              </Pressable>
            ))}
          </ScrollView>
        </View>

        {actionError ? (
          <View style={styles.errorCard}>
            <Text style={styles.errorText}>{actionError}</Text>
          </View>
        ) : null}

        {queueQuery.isLoading ? (
          <View style={styles.card}>
            <ActivityIndicator />
          </View>
        ) : queueQuery.isError ? (
          <View style={styles.card}>
            <Text style={styles.errorText}>{queueQuery.error.message}</Text>
            <Pressable style={styles.button} onPress={() => void queueQuery.refetch()}>
              <Text style={styles.buttonText}>Retry</Text>
            </Pressable>
          </View>
        ) : !queueQuery.data || queueQuery.data.length === 0 ? (
          <View style={styles.card}>
            <Text style={styles.muted}>No active kitchen tickets.</Text>
          </View>
        ) : (
          queueQuery.data.map((order) => (
            <View key={order.id} style={styles.card}>
              <View style={styles.rowBetween}>
                <Text style={styles.title}>
                  {order.orderNumber} (Table {order.tableNumber})
                </Text>
                <Text style={styles.timerBadge}>
                  {order.status} • {formatElapsed(order.confirmedAtUtc ?? order.placedAtUtc, nowMs)}
                </Text>
              </View>
              {order.items.map((item) => (
                <Text key={item.id} style={styles.itemLine}>
                  • {item.quantity}x {item.itemName}
                  {item.variantName ? ` (${item.variantName})` : ''}
                  {item.specialInstructions ? ` [${item.specialInstructions}]` : ''}
                </Text>
              ))}
              {order.status === 'Confirmed' ? (
                <Pressable
                  style={styles.button}
                  onPress={() =>
                    transitionMutation.mutate({ orderId: order.id, targetStatus: 'Preparing' })
                  }
                >
                  <Text style={styles.buttonText}>Start Preparing</Text>
                </Pressable>
              ) : order.status === 'Preparing' ? (
                <Pressable
                  style={[styles.button, { backgroundColor: '#065f46' }]}
                  onPress={() =>
                    transitionMutation.mutate({ orderId: order.id, targetStatus: 'Ready' })
                  }
                >
                  <Text style={styles.buttonText}>Mark Ready</Text>
                </Pressable>
              ) : null}
            </View>
          ))
        )}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1 },
  content: { padding: 16, gap: 12 },
  card: {
    backgroundColor: '#ffffff',
    borderRadius: 12,
    padding: 14,
    borderWidth: 1,
    borderColor: '#e4e4e7',
    gap: 8,
  },
  errorCard: {
    backgroundColor: '#fef2f2',
    borderRadius: 12,
    padding: 12,
    borderWidth: 1,
    borderColor: '#fecaca',
  },
  title: { fontSize: 16, fontWeight: '700', color: '#18181b' },
  muted: { fontSize: 14, color: '#52525b' },
  errorText: { fontSize: 13, color: '#991b1b' },
  itemLine: { fontSize: 14, color: '#18181b' },
  timerBadge: {
    backgroundColor: '#fffbeb',
    color: '#92400e',
    paddingHorizontal: 8,
    paddingVertical: 3,
    borderRadius: 6,
    fontSize: 12,
    fontWeight: '700',
  },
  chipRow: { gap: 8, paddingVertical: 2 },
  chip: {
    paddingHorizontal: 12,
    paddingVertical: 8,
    borderRadius: 999,
    borderWidth: 1,
    borderColor: '#d4d4d8',
  },
  chipActive: { backgroundColor: '#b45309', borderColor: '#b45309' },
  chipText: { fontSize: 13, fontWeight: '600', color: '#18181b' },
  chipTextActive: { fontSize: 13, fontWeight: '600', color: '#ffffff' },
  rowBetween: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  button: {
    backgroundColor: '#b45309',
    borderRadius: 8,
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 14,
  },
  buttonText: { color: '#ffffff', fontWeight: '600', fontSize: 14 },
});
