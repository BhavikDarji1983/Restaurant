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
import { loadGuestSessionToken } from '../src/auth/tokenStorage';
import { useMobileGuestOrderHub } from '../src/realtime/useOrderHub';
import type { OrderDetailDto, OrderSummaryDto } from '../src/types/api';

export default function GuestOrdersScreen() {
  const queryClient = useQueryClient();
  const [sessionToken, setSessionToken] = useState<string | null>(null);
  const [selectedOrderId, setSelectedOrderId] = useState<string | null>(null);

  useEffect(() => {
    void loadGuestSessionToken().then(setSessionToken);
  }, []);

  const realtimeStatus = useMobileGuestOrderHub({
    sessionToken,
    onOrderEvent: (evt) => {
      void queryClient.invalidateQueries({ queryKey: ['mobile', 'orders', sessionToken] });
      if (selectedOrderId === evt.orderId) {
        void queryClient.invalidateQueries({
          queryKey: ['mobile', 'order', sessionToken, evt.orderId],
        });
      }
    },
    onReconnect: () => {
      void queryClient.invalidateQueries({ queryKey: ['mobile', 'orders', sessionToken] });
    },
  });

  const ordersQuery = useQuery({
    queryKey: ['mobile', 'orders', sessionToken],
    queryFn: () =>
      apiFetch<OrderSummaryDto[]>('/api/v1/public/orders', {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      }),
    enabled: Boolean(sessionToken),
  });

  const detailQuery = useQuery({
    queryKey: ['mobile', 'order', sessionToken, selectedOrderId],
    queryFn: () =>
      apiFetch<OrderDetailDto>(`/api/v1/public/orders/${selectedOrderId}`, {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      }),
    enabled: Boolean(sessionToken && selectedOrderId),
  });

  const cancelMutation = useMutation({
    mutationFn: (orderId: string) =>
      apiFetch<OrderDetailDto>(`/api/v1/public/orders/${orderId}/cancel`, {
        method: 'POST',
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
        body: JSON.stringify({ reason: 'Cancelled by guest' }),
      }),
    onSuccess: (updated) => {
      void queryClient.invalidateQueries({ queryKey: ['mobile', 'orders', sessionToken] });
      void queryClient.invalidateQueries({
        queryKey: ['mobile', 'order', sessionToken, updated.id],
      });
    },
  });

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content}>
        <Pressable style={styles.secondaryButton} onPress={() => void ordersQuery.refetch()}>
          <Text style={styles.secondaryButtonText}>Refresh Order Status ({realtimeStatus})</Text>
        </Pressable>

        {ordersQuery.isLoading ? (
          <View style={styles.card}>
            <ActivityIndicator />
          </View>
        ) : ordersQuery.isError ? (
          <View style={styles.card}>
            <Text style={styles.errorText}>{ordersQuery.error.message}</Text>
          </View>
        ) : !ordersQuery.data || ordersQuery.data.length === 0 ? (
          <View style={styles.card}>
            <Text style={styles.title}>No Orders Yet</Text>
            <Text style={styles.muted}>Orders placed during your table session will appear here.</Text>
          </View>
        ) : (
          ordersQuery.data.map((order) => (
            <View key={order.id} style={styles.card}>
              <View style={styles.rowBetween}>
                <Text style={styles.title}>{order.orderNumber}</Text>
                <Text style={styles.statusBadge}>{order.status}</Text>
              </View>
              <Text style={styles.muted}>
                {order.itemCount} item(s) — {order.currencyCode} {order.totalAmount.toFixed(2)}
              </Text>
              <View style={styles.rowActions}>
                <Pressable
                  style={styles.button}
                  onPress={() => setSelectedOrderId(order.id)}
                >
                  <Text style={styles.buttonText}>Details</Text>
                </Pressable>
                {order.status === 'Pending' ? (
                  <Pressable
                    style={styles.dangerButton}
                    onPress={() => cancelMutation.mutate(order.id)}
                  >
                    <Text style={styles.buttonText}>Cancel</Text>
                  </Pressable>
                ) : null}
              </View>
            </View>
          ))
        )}

        {selectedOrderId && detailQuery.data ? (
          <View style={styles.card}>
            <Text style={styles.title}>
              {detailQuery.data.orderNumber} ({detailQuery.data.status})
            </Text>
            {detailQuery.data.items.map((item) => (
              <Text key={item.id} style={styles.muted}>
                {item.quantity}x {item.itemName}
                {item.variantName ? ` (${item.variantName})` : ''} —{' '}
                {detailQuery.data.currencyCode} {item.lineTotal.toFixed(2)}
              </Text>
            ))}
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
  title: { fontSize: 16, fontWeight: '700', color: '#18181b' },
  muted: { fontSize: 14, color: '#52525b' },
  errorText: { fontSize: 14, color: '#991b1b' },
  statusBadge: {
    backgroundColor: '#fffbeb',
    color: '#92400e',
    paddingHorizontal: 8,
    paddingVertical: 3,
    borderRadius: 6,
    fontWeight: '700',
    fontSize: 12,
  },
  rowBetween: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  rowActions: { flexDirection: 'row', gap: 8, marginTop: 4 },
  button: {
    backgroundColor: '#b45309',
    borderRadius: 8,
    minHeight: 40,
    paddingHorizontal: 14,
    alignItems: 'center',
    justifyContent: 'center',
  },
  dangerButton: {
    backgroundColor: '#991b1b',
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
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
  },
  secondaryButtonText: { color: '#18181b', fontWeight: '600', fontSize: 14 },
});
