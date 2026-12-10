import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useRouter } from 'expo-router';
import { useEffect, useState } from 'react';
import {
  ActivityIndicator,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { apiFetch } from '../src/api/client';
import { loadGuestSessionToken } from '../src/auth/tokenStorage';
import { useCartStore } from '../src/store/cartStore';
import type { OrderDetailDto, ValidatedCartResponseDto } from '../src/types/api';

function generateIdempotencyKey(): string {
  return `mob-${Date.now().toString(16)}-${Math.random().toString(16).slice(2, 10)}`;
}

export default function CartScreen() {
  const router = useRouter();
  const queryClient = useQueryClient();
  const { items, updateQuantity, removeItem, clearCart } = useCartStore();
  const [sessionToken, setSessionToken] = useState<string | null>(null);
  const [customerNotes, setCustomerNotes] = useState('');
  const [idempotencyKey, setIdempotencyKey] = useState(() => generateIdempotencyKey());
  const [submitError, setSubmitError] = useState<string | null>(null);

  useEffect(() => {
    void loadGuestSessionToken().then(setSessionToken);
  }, []);

  useEffect(() => {
    setIdempotencyKey(generateIdempotencyKey());
  }, [items, customerNotes]);

  const validationQuery = useQuery({
    queryKey: ['mobile', 'cart', 'validate', sessionToken, items],
    queryFn: () =>
      apiFetch<ValidatedCartResponseDto>('/api/v1/public/cart/validate', {
        method: 'POST',
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
        body: JSON.stringify({
          items: items.map((line) => ({
            menuItemId: line.menuItemId,
            variantId: line.variantId,
            modifierIds: line.modifierIds,
            quantity: line.quantity,
            specialInstructions: line.specialInstructions ?? null,
          })),
        }),
      }),
    enabled: Boolean(sessionToken && items.length > 0),
  });

  const placeOrderMutation = useMutation({
    mutationFn: () =>
      apiFetch<OrderDetailDto>('/api/v1/public/orders', {
        method: 'POST',
        skipAuth: true,
        headers: {
          'X-Guest-Session-Token': sessionToken!,
          'Idempotency-Key': idempotencyKey,
        },
        body: JSON.stringify({
          items: items.map((line) => ({
            menuItemId: line.menuItemId,
            variantId: line.variantId,
            modifierIds: line.modifierIds,
            quantity: line.quantity,
            specialInstructions: line.specialInstructions ?? null,
          })),
          customerNotes: customerNotes.trim() || null,
        }),
      }),
    onSuccess: () => {
      setSubmitError(null);
      setCustomerNotes('');
      clearCart();
      void queryClient.invalidateQueries({ queryKey: ['mobile', 'orders', sessionToken] });
      router.replace('/orders');
    },
    onError: (err) => setSubmitError(err.message),
  });

  if (items.length === 0) {
    return (
      <SafeAreaView style={styles.container} edges={['bottom']}>
        <View style={styles.content}>
          <View style={styles.card}>
            <Text style={styles.title}>Your Cart is Empty</Text>
            <Text style={styles.muted}>Add dishes from the menu to place an order.</Text>
            <Pressable style={styles.button} onPress={() => router.replace('/menu')}>
              <Text style={styles.buttonText}>Browse Menu</Text>
            </Pressable>
            <Pressable style={styles.secondaryButton} onPress={() => router.push('/orders')}>
              <Text style={styles.secondaryButtonText}>View My Orders</Text>
            </Pressable>
          </View>
        </View>
      </SafeAreaView>
    );
  }

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        {items.map((line) => (
          <View key={line.lineKey} style={styles.card}>
            <View style={styles.rowBetween}>
              <Text style={styles.itemTitle}>{line.displayName}</Text>
              <Pressable onPress={() => removeItem(line.lineKey)}>
                <Text style={styles.removeText}>Remove</Text>
              </Pressable>
            </View>
            {line.specialInstructions ? (
              <Text style={styles.muted}>Note: {line.specialInstructions}</Text>
            ) : null}
            <View style={styles.stepper}>
              <Pressable
                style={styles.stepBtn}
                onPress={() => updateQuantity(line.lineKey, line.quantity - 1)}
              >
                <Text style={styles.stepText}>-</Text>
              </Pressable>
              <Text style={styles.qtyText}>{line.quantity}</Text>
              <Pressable
                style={styles.stepBtn}
                onPress={() => updateQuantity(line.lineKey, line.quantity + 1)}
              >
                <Text style={styles.stepText}>+</Text>
              </Pressable>
            </View>
          </View>
        ))}

        {validationQuery.isLoading ? (
          <View style={styles.card}>
            <ActivityIndicator />
            <Text style={styles.muted}>Validating prices and availability with server...</Text>
          </View>
        ) : validationQuery.isError ? (
          <View style={styles.errorCard}>
            <Text style={styles.errorTitle}>Cart Validation Failed</Text>
            <Text style={styles.errorText}>{validationQuery.error.message}</Text>
            <Pressable style={styles.button} onPress={() => void validationQuery.refetch()}>
              <Text style={styles.buttonText}>Retry Validation</Text>
            </Pressable>
          </View>
        ) : validationQuery.data ? (
          <View style={styles.card}>
            {validationQuery.data.issues.length > 0 ? (
              <View style={styles.errorCard}>
                {validationQuery.data.issues.map((issue, idx) => (
                  <Text key={idx} style={styles.errorText}>
                    {issue.message}
                  </Text>
                ))}
              </View>
            ) : (
              <Text style={styles.successText}>Server Totals Verified</Text>
            )}

            <View style={styles.rowBetween}>
              <Text style={styles.muted}>Subtotal</Text>
              <Text style={styles.rowValue}>
                {validationQuery.data.currencyCode} {validationQuery.data.subtotal.toFixed(2)}
              </Text>
            </View>
            <View style={styles.rowBetween}>
              <Text style={styles.muted}>
                Service ({validationQuery.data.serviceChargePercent}%)
              </Text>
              <Text style={styles.rowValue}>
                {validationQuery.data.currencyCode}{' '}
                {validationQuery.data.serviceChargeAmount.toFixed(2)}
              </Text>
            </View>
            <View style={styles.rowBetween}>
              <Text style={styles.muted}>Tax ({validationQuery.data.taxRatePercent}%)</Text>
              <Text style={styles.rowValue}>
                {validationQuery.data.currencyCode} {validationQuery.data.taxAmount.toFixed(2)}
              </Text>
            </View>
            <View style={styles.rowBetween}>
              <Text style={styles.totalLabel}>Total</Text>
              <Text style={styles.totalValue}>
                {validationQuery.data.currencyCode} {validationQuery.data.totalAmount.toFixed(2)}
              </Text>
            </View>

            <TextInput
              style={styles.input}
              placeholder="Order notes (optional)"
              value={customerNotes}
              onChangeText={setCustomerNotes}
              maxLength={500}
            />

            {submitError ? <Text style={styles.errorText}>{submitError}</Text> : null}

            <Pressable
              accessibilityRole="button"
              disabled={!validationQuery.data.isValid || placeOrderMutation.isPending}
              style={[
                styles.button,
                !validationQuery.data.isValid || placeOrderMutation.isPending
                  ? styles.disabled
                  : null,
              ]}
              onPress={() => placeOrderMutation.mutate()}
            >
              <Text style={styles.buttonText}>
                {placeOrderMutation.isPending ? 'Submitting Order...' : 'Place Order'}
              </Text>
            </Pressable>

            <Pressable style={styles.secondaryButton} onPress={clearCart}>
              <Text style={styles.secondaryButtonText}>Clear Cart</Text>
            </Pressable>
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
    gap: 6,
  },
  title: { fontSize: 18, fontWeight: '700', color: '#18181b' },
  itemTitle: { fontSize: 16, fontWeight: '600', color: '#18181b' },
  muted: { fontSize: 14, color: '#52525b' },
  removeText: { fontSize: 13, color: '#991b1b', fontWeight: '600' },
  successText: { fontSize: 14, fontWeight: '700', color: '#065f46' },
  errorTitle: { fontSize: 15, fontWeight: '700', color: '#991b1b' },
  errorText: { fontSize: 13, color: '#991b1b' },
  rowBetween: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  rowValue: { fontSize: 14, fontWeight: '600', color: '#18181b' },
  totalLabel: { fontSize: 16, fontWeight: '700', color: '#18181b' },
  totalValue: { fontSize: 17, fontWeight: '700', color: '#b45309' },
  input: {
    borderWidth: 1,
    borderColor: '#d4d4d8',
    borderRadius: 8,
    paddingHorizontal: 12,
    paddingVertical: 10,
    fontSize: 15,
    minHeight: 44,
    marginTop: 4,
  },
  stepper: { flexDirection: 'row', alignItems: 'center', gap: 10 },
  stepBtn: {
    width: 38,
    height: 38,
    borderRadius: 8,
    backgroundColor: '#e4e4e7',
    alignItems: 'center',
    justifyContent: 'center',
  },
  stepText: { fontSize: 16, fontWeight: '700' },
  qtyText: { fontSize: 15, fontWeight: '700', minWidth: 20, textAlign: 'center' },
  button: {
    backgroundColor: '#b45309',
    borderRadius: 8,
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 16,
  },
  disabled: { opacity: 0.5 },
  buttonText: { color: '#ffffff', fontWeight: '600', fontSize: 14 },
  secondaryButton: {
    marginTop: 4,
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
