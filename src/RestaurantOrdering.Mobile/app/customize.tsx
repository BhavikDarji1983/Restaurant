import { useQuery } from '@tanstack/react-query';
import { useLocalSearchParams, useRouter } from 'expo-router';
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
import type { PublicMenuResponseDto } from '../src/types/api';

export default function CustomizeItemScreen() {
  const router = useRouter();
  const { itemId = '' } = useLocalSearchParams<{ itemId?: string }>();
  const addItem = useCartStore((s) => s.addItem);

  const [sessionToken, setSessionToken] = useState<string | null>(null);
  const [selectedVariantId, setSelectedVariantId] = useState<string | null>(null);
  const [selectedModifierIds, setSelectedModifierIds] = useState<string[]>([]);
  const [quantity, setQuantity] = useState(1);
  const [notes, setNotes] = useState('');
  const [validationError, setValidationError] = useState<string | null>(null);
  const [initializedDefaults, setInitializedDefaults] = useState(false);

  useEffect(() => {
    void loadGuestSessionToken().then(setSessionToken);
  }, []);

  const menuQuery = useQuery({
    queryKey: ['mobile', 'public', 'menu', sessionToken, '', false],
    queryFn: () =>
      apiFetch<PublicMenuResponseDto>('/api/v1/public/menu', {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      }),
    enabled: Boolean(sessionToken),
  });

  const item = menuQuery.data?.categories
    .flatMap((c) => c.items)
    .find((i) => i.id === itemId);

  useEffect(() => {
    if (item && !initializedDefaults) {
      const defVariant = item.variants.find((v) => v.isDefault) ?? item.variants[0] ?? null;
      setSelectedVariantId(defVariant ? defVariant.id : null);
      setSelectedModifierIds(
        item.modifierGroups.flatMap((g) => g.modifiers.filter((m) => m.isDefault).map((m) => m.id)),
      );
      setInitializedDefaults(true);
    }
  }, [item, initializedDefaults]);

  const toggleModifier = (groupId: string, modId: string, maxSelections: number) => {
    if (!item) return;
    setValidationError(null);

    setSelectedModifierIds((prev) => {
      if (prev.includes(modId)) {
        return prev.filter((id) => id !== modId);
      }
      const group = item.modifierGroups.find((g) => g.id === groupId);
      if (!group) return prev;
      const groupModIds = new Set(group.modifiers.map((m) => m.id));
      const count = prev.filter((id) => groupModIds.has(id)).length;

      if (maxSelections === 1) {
        return [...prev.filter((id) => !groupModIds.has(id)), modId];
      }
      if (count >= maxSelections) {
        setValidationError(`Select at most ${maxSelections} option(s) in ${group.name}.`);
        return prev;
      }
      return [...prev, modId];
    });
  };

  const handleAddToCart = () => {
    if (!item) return;

    for (const group of item.modifierGroups) {
      const groupModIds = new Set(group.modifiers.map((m) => m.id));
      const count = selectedModifierIds.filter((id) => groupModIds.has(id)).length;
      const requiredMin = group.isRequired ? Math.max(1, group.minSelections) : group.minSelections;
      if (count < requiredMin) {
        setValidationError(`Select at least ${requiredMin} option(s) in ${group.name}.`);
        return;
      }
    }

    addItem({
      menuItemId: item.id,
      variantId: selectedVariantId,
      modifierIds: selectedModifierIds,
      quantity,
      specialInstructions: notes.trim() ? notes.trim() : null,
      displayName: item.name,
    });
    router.back();
  };

  if (menuQuery.isLoading || !sessionToken) {
    return (
      <SafeAreaView style={styles.center}>
        <ActivityIndicator />
      </SafeAreaView>
    );
  }

  if (!item || !menuQuery.data) {
    return (
      <SafeAreaView style={styles.container} edges={['bottom']}>
        <View style={styles.content}>
          <View style={styles.card}>
            <Text style={styles.title}>Item Not Found</Text>
            <Pressable style={styles.button} onPress={() => router.back()}>
              <Text style={styles.buttonText}>Back to Menu</Text>
            </Pressable>
          </View>
        </View>
      </SafeAreaView>
    );
  }

  const currency = menuQuery.data.currencyCode;

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <View style={styles.card}>
          <Text style={styles.title}>{item.name}</Text>
          {item.description ? <Text style={styles.muted}>{item.description}</Text> : null}
          {item.allergenInfo ? (
            <Text style={styles.muted}>Allergens: {item.allergenInfo}</Text>
          ) : null}
        </View>

        {item.variants.length > 0 ? (
          <View style={styles.card}>
            <Text style={styles.sectionTitle}>Choose Size / Variant</Text>
            {item.variants.map((variant) => {
              const selected = selectedVariantId === variant.id;
              return (
                <Pressable
                  key={variant.id}
                  style={[styles.optionRow, selected ? styles.optionRowSelected : null]}
                  onPress={() => setSelectedVariantId(variant.id)}
                >
                  <Text style={styles.optionText}>{variant.name}</Text>
                  <Text style={styles.priceText}>
                    {currency} {variant.price.toFixed(2)}
                  </Text>
                </Pressable>
              );
            })}
          </View>
        ) : null}

        {item.modifierGroups.map((group) => (
          <View key={group.id} style={styles.card}>
            <Text style={styles.sectionTitle}>
              {group.name} {group.isRequired ? '(Required)' : `(Max ${group.maxSelections})`}
            </Text>
            {group.modifiers.map((mod) => {
              const selected = selectedModifierIds.includes(mod.id);
              return (
                <Pressable
                  key={mod.id}
                  style={[styles.optionRow, selected ? styles.optionRowSelected : null]}
                  onPress={() => toggleModifier(group.id, mod.id, group.maxSelections)}
                >
                  <Text style={styles.optionText}>{mod.name}</Text>
                  <Text style={styles.priceText}>
                    +{currency} {mod.priceDelta.toFixed(2)}
                  </Text>
                </Pressable>
              );
            })}
          </View>
        ))}

        <View style={styles.card}>
          <Text style={styles.sectionTitle}>Special Instructions</Text>
          <TextInput
            style={styles.input}
            placeholder="Spice preference, allergies, etc."
            value={notes}
            onChangeText={setNotes}
            maxLength={250}
          />
        </View>

        {validationError ? (
          <View style={styles.errorCard}>
            <Text style={styles.errorText}>{validationError}</Text>
          </View>
        ) : null}

        <View style={styles.footerRow}>
          <View style={styles.stepper}>
            <Pressable style={styles.stepBtn} onPress={() => setQuantity((q) => Math.max(1, q - 1))}>
              <Text style={styles.stepText}>-</Text>
            </Pressable>
            <Text style={styles.qtyText}>{quantity}</Text>
            <Pressable style={styles.stepBtn} onPress={() => setQuantity((q) => Math.min(50, q + 1))}>
              <Text style={styles.stepText}>+</Text>
            </Pressable>
          </View>
          <Pressable
            accessibilityRole="button"
            disabled={!item.isAvailable}
            style={[styles.button, { flex: 1 }, !item.isAvailable ? styles.disabled : null]}
            onPress={handleAddToCart}
          >
            <Text style={styles.buttonText}>
              {item.isAvailable ? 'Add to Cart' : 'Sold Out'}
            </Text>
          </Pressable>
        </View>
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1 },
  center: { flex: 1, alignItems: 'center', justifyContent: 'center' },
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
  errorText: { color: '#991b1b', fontSize: 13 },
  title: { fontSize: 19, fontWeight: '700', color: '#18181b' },
  sectionTitle: { fontSize: 15, fontWeight: '700', color: '#18181b' },
  muted: { fontSize: 14, color: '#52525b' },
  optionRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    padding: 12,
    borderRadius: 8,
    borderWidth: 1,
    borderColor: '#e4e4e7',
    minHeight: 44,
  },
  optionRowSelected: {
    borderColor: '#b45309',
    backgroundColor: '#fffbeb',
  },
  optionText: { fontSize: 15, color: '#18181b', fontWeight: '500' },
  priceText: { fontSize: 14, color: '#b45309', fontWeight: '700' },
  input: {
    borderWidth: 1,
    borderColor: '#d4d4d8',
    borderRadius: 8,
    paddingHorizontal: 12,
    paddingVertical: 10,
    fontSize: 15,
    minHeight: 44,
  },
  footerRow: { flexDirection: 'row', alignItems: 'center', gap: 12 },
  stepper: { flexDirection: 'row', alignItems: 'center', gap: 10 },
  stepBtn: {
    width: 40,
    height: 44,
    borderRadius: 8,
    backgroundColor: '#e4e4e7',
    alignItems: 'center',
    justifyContent: 'center',
  },
  stepText: { fontSize: 18, fontWeight: '700' },
  qtyText: { fontSize: 16, fontWeight: '700', minWidth: 20, textAlign: 'center' },
  button: {
    backgroundColor: '#b45309',
    borderRadius: 8,
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 16,
  },
  disabled: { opacity: 0.5 },
  buttonText: { color: '#ffffff', fontWeight: '600', fontSize: 15 },
});
