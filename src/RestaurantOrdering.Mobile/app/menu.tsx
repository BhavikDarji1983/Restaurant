import { useQuery } from '@tanstack/react-query';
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
import { BrandBanner } from '../src/components/BrandBanner';
import { useCartStore } from '../src/store/cartStore';
import type { PublicMenuResponseDto } from '../src/types/api';

export default function GuestMenuScreen() {
  const router = useRouter();
  const cartItems = useCartStore((s) => s.items);
  const cartCount = cartItems.reduce((sum, i) => sum + i.quantity, 0);
  const [sessionToken, setSessionToken] = useState<string | null>(null);
  const [loadedStorage, setLoadedStorage] = useState(false);
  const [search, setSearch] = useState('');
  const [vegOnly, setVegOnly] = useState(false);

  useEffect(() => {
    void loadGuestSessionToken().then((token) => {
      setSessionToken(token);
      setLoadedStorage(true);
    });
  }, []);

  const menuQuery = useQuery({
    queryKey: ['mobile', 'public', 'menu', sessionToken, search, vegOnly],
    queryFn: () => {
      const params = new URLSearchParams();
      if (search.trim()) params.set('search', search.trim());
      if (vegOnly) params.set('vegetarianOnly', 'true');
      const qs = params.toString();
      return apiFetch<PublicMenuResponseDto>(`/api/v1/public/menu${qs ? `?${qs}` : ''}`, {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      });
    },
    enabled: Boolean(sessionToken),
  });

  if (!loadedStorage) {
    return (
      <SafeAreaView style={styles.center}>
        <ActivityIndicator />
      </SafeAreaView>
    );
  }

  if (!sessionToken) {
    return (
      <SafeAreaView style={styles.container} edges={['bottom']}>
        <View style={styles.content}>
          <View style={styles.card}>
            <Text style={styles.title}>No Active Table Session</Text>
            <Text style={styles.muted}>Scan your table QR code first to view the branch menu.</Text>
            <Pressable
              accessibilityRole="button"
              style={styles.button}
              onPress={() => router.replace('/scan')}
            >
              <Text style={styles.buttonText}>Scan Table QR</Text>
            </Pressable>
          </View>
        </View>
      </SafeAreaView>
    );
  }

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        {menuQuery.data ? (
          <View style={styles.card}>
            <BrandBanner
              displayName={
                menuQuery.data.brandDisplayName?.trim() || menuQuery.data.restaurantName
              }
              logoUrl={menuQuery.data.logoUrl}
              primaryColorHex={menuQuery.data.primaryColorHex}
              subtitle={`${menuQuery.data.branchName} · Table ${menuQuery.data.tableNumber}`}
              size={44}
            />
          </View>
        ) : null}
        <View style={styles.card}>
          <TextInput
            style={styles.input}
            placeholder="Search menu items..."
            value={search}
            onChangeText={setSearch}
          />
          <Pressable
            accessibilityRole="button"
            style={[styles.filterPill, vegOnly ? styles.filterPillActive : null]}
            onPress={() => setVegOnly((v) => !v)}
          >
            <Text style={vegOnly ? styles.filterPillTextActive : styles.filterPillText}>
              {vegOnly ? 'Vegetarian: ON' : 'Vegetarian Only'}
            </Text>
          </Pressable>
        </View>

        {menuQuery.isLoading ? (
          <View style={styles.card}>
            <ActivityIndicator />
            <Text style={styles.muted}>Loading menu...</Text>
          </View>
        ) : menuQuery.isError ? (
          <View style={styles.card}>
            <Text style={styles.errorTitle}>Unable to load menu</Text>
            <Text style={styles.muted}>{menuQuery.error.message}</Text>
            <Pressable
              accessibilityRole="button"
              style={styles.button}
              onPress={() => void menuQuery.refetch()}
            >
              <Text style={styles.buttonText}>Retry</Text>
            </Pressable>
          </View>
        ) : !menuQuery.data || menuQuery.data.categories.length === 0 ? (
          <View style={styles.card}>
            <Text style={styles.title}>No menu items found</Text>
            <Text style={styles.muted}>Try clearing search filters.</Text>
          </View>
        ) : (
          menuQuery.data.categories.map((category) => (
            <View key={category.id} style={styles.categorySection}>
              <Text style={styles.categoryTitle}>{category.name}</Text>
              {category.items.map((item) => (
                <View key={item.id} style={styles.card}>
                  <View style={styles.rowBetween}>
                    <Text style={styles.itemTitle}>{item.name}</Text>
                    <Text style={styles.priceText}>
                      {menuQuery.data.currencyCode} {item.effectivePrice.toFixed(2)}
                    </Text>
                  </View>
                  {item.description ? <Text style={styles.muted}>{item.description}</Text> : null}
                  <View style={styles.tagRow}>
                    {item.isVegetarian ? <Text style={styles.vegTag}>Veg</Text> : null}
                    {item.isVegan ? <Text style={styles.vegTag}>Vegan</Text> : null}
                    {item.isGlutenFree ? <Text style={styles.gfTag}>GF</Text> : null}
                    {!item.isAvailable ? (
                      <Text style={styles.soldOutTag}>
                        {item.unavailableReason ?? 'Sold Out'}
                      </Text>
                    ) : null}
                  </View>
                  {item.allergenInfo ? (
                    <Text style={styles.allergenText}>Allergens: {item.allergenInfo}</Text>
                  ) : null}
                  {item.isAvailable ? (
                    <Pressable
                      accessibilityRole="button"
                      style={styles.button}
                      onPress={() => router.push({ pathname: '/customize', params: { itemId: item.id } })}
                    >
                      <Text style={styles.buttonText}>Customize & Add</Text>
                    </Pressable>
                  ) : null}
                </View>
              ))}
            </View>
          ))
        )}

        {cartCount > 0 ? (
          <Pressable
            accessibilityRole="button"
            style={[styles.button, { marginTop: 8 }]}
            onPress={() => router.push('/cart')}
          >
            <Text style={styles.buttonText}>View Cart ({cartCount})</Text>
          </Pressable>
        ) : null}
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
  categorySection: { gap: 8 },
  categoryTitle: { fontSize: 17, fontWeight: '700', color: '#18181b', marginTop: 4 },
  title: { fontSize: 18, fontWeight: '700', color: '#18181b' },
  itemTitle: { fontSize: 16, fontWeight: '600', color: '#18181b', flex: 1 },
  priceText: { fontSize: 15, fontWeight: '700', color: '#b45309' },
  rowBetween: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: 8 },
  muted: { fontSize: 14, color: '#52525b' },
  allergenText: { fontSize: 12, color: '#71717a' },
  errorTitle: { fontSize: 15, fontWeight: '700', color: '#991b1b' },
  input: {
    borderWidth: 1,
    borderColor: '#d4d4d8',
    borderRadius: 8,
    paddingHorizontal: 12,
    paddingVertical: 10,
    fontSize: 15,
    minHeight: 44,
    backgroundColor: '#ffffff',
  },
  filterPill: {
    alignSelf: 'flex-start',
    paddingHorizontal: 12,
    paddingVertical: 8,
    borderRadius: 999,
    borderWidth: 1,
    borderColor: '#d4d4d8',
    minHeight: 38,
    justifyContent: 'center',
  },
  filterPillActive: {
    backgroundColor: '#065f46',
    borderColor: '#065f46',
  },
  filterPillText: { fontSize: 13, fontWeight: '600', color: '#18181b' },
  filterPillTextActive: { fontSize: 13, fontWeight: '600', color: '#ffffff' },
  tagRow: { flexDirection: 'row', gap: 6, flexWrap: 'wrap' },
  vegTag: {
    backgroundColor: '#ecfdf5',
    color: '#065f46',
    paddingHorizontal: 8,
    paddingVertical: 2,
    borderRadius: 6,
    fontSize: 12,
    fontWeight: '600',
  },
  gfTag: {
    backgroundColor: '#fffbeb',
    color: '#92400e',
    paddingHorizontal: 8,
    paddingVertical: 2,
    borderRadius: 6,
    fontSize: 12,
    fontWeight: '600',
  },
  soldOutTag: {
    backgroundColor: '#fef2f2',
    color: '#991b1b',
    paddingHorizontal: 8,
    paddingVertical: 2,
    borderRadius: 6,
    fontSize: 12,
    fontWeight: '600',
  },
  button: {
    backgroundColor: '#b45309',
    borderRadius: 8,
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 16,
  },
  buttonText: { color: '#ffffff', fontWeight: '600', fontSize: 14 },
});
