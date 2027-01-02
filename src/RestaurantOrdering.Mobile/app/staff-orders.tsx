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
import type {
  BranchSummaryDto,
  OrderDetailDto,
  OrderStatus,
  OrderSummaryDto,
  PagedResultDto,
  PaymentDto,
} from '../src/types/api';

export default function StaffOrdersScreen() {
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();

  const [selectedBranchId, setSelectedBranchId] = useState<string>('');
  const [statusFilter, setStatusFilter] = useState<'' | OrderStatus>('');
  const [selectedOrderId, setSelectedOrderId] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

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
    onOrderEvent: (evt) => {
      void queryClient.invalidateQueries({ queryKey: ['mobile', 'branch', selectedBranchId, 'orders'] });
      if (selectedOrderId === evt.orderId) {
        void queryClient.invalidateQueries({
          queryKey: ['mobile', 'branch', selectedBranchId, 'order', evt.orderId],
        });
      }
    },
    onReconnect: () => {
      void queryClient.invalidateQueries({ queryKey: ['mobile', 'branch', selectedBranchId, 'orders'] });
    },
  });

  const ordersQuery = useQuery({
    queryKey: ['mobile', 'branch', selectedBranchId, 'orders', statusFilter],
    queryFn: () => {
      const params = new URLSearchParams({ page: '1', pageSize: '50' });
      if (statusFilter) params.set('status', statusFilter);
      return apiFetch<PagedResultDto<OrderSummaryDto>>(
        `/api/v1/tenants/${tenantId}/branches/${selectedBranchId}/orders?${params.toString()}`,
      );
    },
    enabled: Boolean(tenantId && selectedBranchId),
  });

  const detailQuery = useQuery({
    queryKey: ['mobile', 'branch', selectedBranchId, 'order', selectedOrderId],
    queryFn: () =>
      apiFetch<OrderDetailDto>(
        `/api/v1/tenants/${tenantId}/branches/${selectedBranchId}/orders/${selectedOrderId}`,
      ),
    enabled: Boolean(tenantId && selectedBranchId && selectedOrderId),
  });

  const orderPaymentsQuery = useQuery({
    queryKey: ['mobile', 'branch', selectedBranchId, 'order-payments', selectedOrderId],
    queryFn: () =>
      apiFetch<PaymentDto[]>(
        `/api/v1/tenants/${tenantId}/branches/${selectedBranchId}/orders/${selectedOrderId}/payments`,
      ),
    enabled: Boolean(tenantId && selectedBranchId && selectedOrderId),
  });

  const collectCashMutation = useMutation({
    mutationFn: (orderId: string) =>
      apiFetch<PaymentDto>(
        `/api/v1/tenants/${tenantId}/branches/${selectedBranchId}/orders/${orderId}/payments/cash`,
        {
          method: 'POST',
          headers: { 'Idempotency-Key': `mob-cash-${orderId}-${Date.now()}` },
          body: JSON.stringify({ notes: 'Collected on staff mobile' }),
        },
      ),
    onSuccess: (payment) => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['mobile', 'branch', selectedBranchId, 'orders'] });
      void queryClient.invalidateQueries({
        queryKey: ['mobile', 'branch', selectedBranchId, 'order', payment.orderId],
      });
      void queryClient.invalidateQueries({
        queryKey: ['mobile', 'branch', selectedBranchId, 'order-payments', payment.orderId],
      });
    },
    onError: (err) => setActionError(err.message),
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
    onSuccess: (updated) => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['mobile', 'branch', selectedBranchId, 'orders'] });
      void queryClient.invalidateQueries({
        queryKey: ['mobile', 'branch', selectedBranchId, 'order', updated.id],
      });
    },
    onError: (err) => setActionError(err.message),
  });

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content}>
        <View style={styles.card}>
          <Text style={styles.title}>Staff Orders ({realtimeStatus})</Text>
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
          <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.chipRow}>
            {(['', 'Pending', 'Confirmed', 'Ready', 'Served'] as Array<'' | OrderStatus>).map((st) => (
              <Pressable
                key={st || 'all'}
                style={[styles.chip, statusFilter === st ? styles.chipActive : null]}
                onPress={() => setStatusFilter(st)}
              >
                <Text style={statusFilter === st ? styles.chipTextActive : styles.chipText}>
                  {st || 'All'}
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

        {ordersQuery.isLoading ? (
          <View style={styles.card}>
            <ActivityIndicator />
          </View>
        ) : ordersQuery.isError ? (
          <View style={styles.card}>
            <Text style={styles.errorText}>{ordersQuery.error.message}</Text>
            <Pressable style={styles.button} onPress={() => void ordersQuery.refetch()}>
              <Text style={styles.buttonText}>Retry</Text>
            </Pressable>
          </View>
        ) : !ordersQuery.data || ordersQuery.data.items.length === 0 ? (
          <View style={styles.card}>
            <Text style={styles.muted}>No orders match this filter.</Text>
          </View>
        ) : (
          ordersQuery.data.items.map((order) => (
            <View key={order.id} style={styles.card}>
              <View style={styles.rowBetween}>
                <Text style={styles.title}>
                  {order.orderNumber} (Table {order.tableNumber})
                </Text>
                <Text style={styles.badge}>
                  {order.status} • {order.paymentStatus}
                </Text>
              </View>
              <Text style={styles.muted}>
                {order.itemCount} item(s) — {order.currencyCode} {order.totalAmount.toFixed(2)}
              </Text>
              <View style={styles.rowActions}>
                <Pressable style={styles.secondaryButton} onPress={() => setSelectedOrderId(order.id)}>
                  <Text style={styles.secondaryButtonText}>Details</Text>
                </Pressable>
                {order.status === 'Pending' ? (
                  <Pressable
                    style={styles.button}
                    onPress={() =>
                      transitionMutation.mutate({ orderId: order.id, targetStatus: 'Confirmed' })
                    }
                  >
                    <Text style={styles.buttonText}>Confirm</Text>
                  </Pressable>
                ) : null}
                {order.status === 'Ready' ? (
                  <Pressable
                    style={styles.button}
                    onPress={() =>
                      transitionMutation.mutate({ orderId: order.id, targetStatus: 'Served' })
                    }
                  >
                    <Text style={styles.buttonText}>Serve</Text>
                  </Pressable>
                ) : null}
                {order.status === 'Served' ? (
                  <Pressable
                    style={styles.button}
                    onPress={() =>
                      transitionMutation.mutate({ orderId: order.id, targetStatus: 'Completed' })
                    }
                  >
                    <Text style={styles.buttonText}>Complete</Text>
                  </Pressable>
                ) : null}
                {order.status !== 'Cancelled' &&
                order.status !== 'Rejected' &&
                order.paymentStatus !== 'Paid' &&
                order.paymentStatus !== 'Refunded' &&
                order.paymentStatus !== 'PartiallyRefunded' ? (
                  <Pressable
                    style={styles.button}
                    disabled={collectCashMutation.isPending}
                    onPress={() => collectCashMutation.mutate(order.id)}
                  >
                    <Text style={styles.buttonText}>Collect Cash</Text>
                  </Pressable>
                ) : null}
              </View>
            </View>
          ))
        )}

        {selectedOrderId && detailQuery.data ? (
          <View style={styles.card}>
            <Text style={styles.title}>
              {detailQuery.data.orderNumber} — {detailQuery.data.status} ({detailQuery.data.paymentStatus})
            </Text>
            {detailQuery.data.items.map((item) => (
              <Text key={item.id} style={styles.muted}>
                {item.quantity}x {item.itemName}
                {item.variantName ? ` (${item.variantName})` : ''}
              </Text>
            ))}
            {orderPaymentsQuery.data && orderPaymentsQuery.data.length > 0 ? (
              <View style={{ gap: 4, marginTop: 4 }}>
                <Text style={styles.title}>Payments</Text>
                {orderPaymentsQuery.data.map((p) => (
                  <Text key={p.id} style={styles.muted}>
                    {p.method}: {p.status} ({p.currencyCode} {p.amount.toFixed(2)})
                  </Text>
                ))}
              </View>
            ) : null}
          </View>
        ) : null}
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
  badge: {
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
  rowActions: { flexDirection: 'row', gap: 8, flexWrap: 'wrap' },
  button: {
    backgroundColor: '#b45309',
    borderRadius: 8,
    minHeight: 40,
    paddingHorizontal: 14,
    alignItems: 'center',
    justifyContent: 'center',
  },
  buttonText: { color: '#ffffff', fontWeight: '600', fontSize: 13 },
  secondaryButton: {
    backgroundColor: '#f4f4f5',
    borderWidth: 1,
    borderColor: '#d4d4d8',
    borderRadius: 8,
    minHeight: 40,
    paddingHorizontal: 14,
    alignItems: 'center',
    justifyContent: 'center',
  },
  secondaryButtonText: { color: '#18181b', fontWeight: '600', fontSize: 13 },
});
