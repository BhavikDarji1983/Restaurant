import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { apiFetch, resolveAssetUrl } from '../../shared/api/client';
import { BrandBadge } from '../../shared/components/BrandBadge';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import { useGuestOrderHub } from '../../shared/realtime/useOrderHub';
import type {
  GuestSessionInfoDto,
  OrderDetailDto,
  OrderSummaryDto,
  PaymentDto,
  PaymentMethod,
  PublicMenuItemDto,
  PublicMenuResponseDto,
  QrResolveResponseDto,
  ValidatedCartResponseDto,
} from '../../shared/types/api';
import { BrochureView } from '../menu/BrochureView';
import { useCart } from './CartContext';
import { ItemCustomizationModal } from './ItemCustomizationModal';

const GUEST_SESSION_KEY = 'ro_guest_session_token';

function readGuestToken(): string | null {
  try {
    return sessionStorage.getItem(GUEST_SESSION_KEY);
  } catch {
    return null;
  }
}

function saveGuestToken(token: string | null): void {
  try {
    if (!token) {
      sessionStorage.removeItem(GUEST_SESSION_KEY);
    } else {
      sessionStorage.setItem(GUEST_SESSION_KEY, token);
    }
    window.dispatchEvent(new Event('ro-guest-session-changed'));
  } catch {
    // Ignore restricted storage errors.
  }
}

function createIdempotencyKey(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  return `ord-${Date.now()}-${Math.random().toString(16).slice(2, 10)}`;
}

export function ScanQrPage() {
  const [searchParams] = useSearchParams();
  const queryClient = useQueryClient();
  const urlToken = searchParams.get('token') ?? '';
  const [manualToken, setManualToken] = useState(urlToken);
  const [sessionToken, setSessionToken] = useState<string | null>(() => readGuestToken());
  const [resolveError, setResolveError] = useState<string | null>(null);
  const [isResolving, setIsResolving] = useState(false);

  const [menuSearch, setMenuSearch] = useState('');
  const [selectedCategoryId, setSelectedCategoryId] = useState('');
  const [vegOnly, setVegOnly] = useState(false);
  const [veganOnly, setVeganOnly] = useState(false);
  const [gfOnly, setGfOnly] = useState(false);
  const [customizingItem, setCustomizingItem] = useState<PublicMenuItemDto | null>(null);
  const [customerNotes, setCustomerNotes] = useState('');
  const [idempotencyKey, setIdempotencyKey] = useState(() => createIdempotencyKey());
  const [orderError, setOrderError] = useState<string | null>(null);
  const [paymentError, setPaymentError] = useState<string | null>(null);
  const [selectedOrderId, setSelectedOrderId] = useState<string | null>(null);

  const { items: cartItems, totalQuantity, addItem, updateQuantity, removeItem, clearCart } =
    useCart();

  useEffect(() => {
    setIdempotencyKey(createIdempotencyKey());
  }, [cartItems, customerNotes]);

  useEffect(() => {
    if (!urlToken) {
      return;
    }

    let active = true;
    async function resolveFromUrl() {
      setIsResolving(true);
      setResolveError(null);
      try {
        const result = await apiFetch<QrResolveResponseDto>('/api/v1/public/qr/resolve', {
          method: 'POST',
          skipAuth: true,
          body: JSON.stringify({
            token: urlToken,
            existingSessionToken: readGuestToken(),
          }),
        });
        if (active) {
          saveGuestToken(result.sessionToken);
          setSessionToken(result.sessionToken);
        }
      } catch (err) {
        if (active) {
          setResolveError(err instanceof Error ? err.message : 'Invalid or expired QR code.');
        }
      } finally {
        if (active) {
          setIsResolving(false);
        }
      }
    }

    void resolveFromUrl();
    return () => {
      active = false;
    };
  }, [urlToken]);

  const currentSessionQuery = useQuery({
    queryKey: ['public', 'guest-session', sessionToken],
    queryFn: () =>
      apiFetch<GuestSessionInfoDto>('/api/v1/public/sessions/current', {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      }),
    enabled: Boolean(sessionToken),
    retry: 0,
  });

  const publicMenuQuery = useQuery({
    queryKey: [
      'public',
      'menu',
      sessionToken,
      menuSearch,
      selectedCategoryId,
      vegOnly,
      veganOnly,
      gfOnly,
    ],
    queryFn: () => {
      const params = new URLSearchParams();
      if (menuSearch.trim()) params.set('search', menuSearch.trim());
      if (selectedCategoryId) params.set('categoryId', selectedCategoryId);
      if (vegOnly) params.set('vegetarianOnly', 'true');
      if (veganOnly) params.set('veganOnly', 'true');
      if (gfOnly) params.set('glutenFreeOnly', 'true');
      const query = params.toString();
      return apiFetch<PublicMenuResponseDto>(`/api/v1/public/menu${query ? `?${query}` : ''}`, {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      });
    },
    enabled: Boolean(sessionToken && currentSessionQuery.data),
  });

  const cartValidationQuery = useQuery({
    queryKey: ['public', 'cart', 'validate', sessionToken, cartItems],
    queryFn: () =>
      apiFetch<ValidatedCartResponseDto>('/api/v1/public/cart/validate', {
        method: 'POST',
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
        body: JSON.stringify({
          items: cartItems.map((line) => ({
            menuItemId: line.menuItemId,
            variantId: line.variantId,
            modifierIds: line.modifierIds,
            quantity: line.quantity,
            specialInstructions: line.specialInstructions ?? null,
          })),
        }),
      }),
    enabled: Boolean(sessionToken && currentSessionQuery.data && cartItems.length > 0),
  });

  const ordersQuery = useQuery({
    queryKey: ['public', 'orders', sessionToken],
    queryFn: () =>
      apiFetch<OrderSummaryDto[]>('/api/v1/public/orders', {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      }),
    enabled: Boolean(sessionToken && currentSessionQuery.data),
  });

  const guestRealtimeStatus = useGuestOrderHub({
    sessionToken: currentSessionQuery.data ? sessionToken : null,
    onOrderEvent: (evt) => {
      void queryClient.invalidateQueries({ queryKey: ['public', 'orders', sessionToken] });
      if (selectedOrderId === evt.orderId) {
        void queryClient.invalidateQueries({ queryKey: ['public', 'order', sessionToken, evt.orderId] });
        void queryClient.invalidateQueries({ queryKey: ['public', 'order-payments', sessionToken, evt.orderId] });
      }
    },
    onReconnect: () => {
      void queryClient.invalidateQueries({ queryKey: ['public', 'orders', sessionToken] });
      if (selectedOrderId) {
        void queryClient.invalidateQueries({ queryKey: ['public', 'order', sessionToken, selectedOrderId] });
        void queryClient.invalidateQueries({ queryKey: ['public', 'order-payments', sessionToken, selectedOrderId] });
      }
    },
  });

  const orderDetailQuery = useQuery({
    queryKey: ['public', 'order', sessionToken, selectedOrderId],
    queryFn: () =>
      apiFetch<OrderDetailDto>(`/api/v1/public/orders/${selectedOrderId}`, {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      }),
    enabled: Boolean(sessionToken && selectedOrderId),
  });

  const orderPaymentsQuery = useQuery({
    queryKey: ['public', 'order-payments', sessionToken, selectedOrderId],
    queryFn: () =>
      apiFetch<PaymentDto[]>(`/api/v1/public/orders/${selectedOrderId}/payments`, {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
      }),
    enabled: Boolean(sessionToken && selectedOrderId),
  });

  const createPaymentMutation = useMutation({
    mutationFn: ({ orderId, method }: { orderId: string; method: PaymentMethod }) =>
      apiFetch<PaymentDto>(`/api/v1/public/orders/${orderId}/payments`, {
        method: 'POST',
        skipAuth: true,
        headers: {
          'X-Guest-Session-Token': sessionToken!,
          'Idempotency-Key': `pay-${orderId}-${method}-${Date.now()}`,
        },
        body: JSON.stringify({ method }),
      }),
    onSuccess: (created) => {
      setPaymentError(null);
      void queryClient.invalidateQueries({ queryKey: ['public', 'orders', sessionToken] });
      void queryClient.invalidateQueries({ queryKey: ['public', 'order', sessionToken, created.orderId] });
      void queryClient.invalidateQueries({ queryKey: ['public', 'order-payments', sessionToken, created.orderId] });
    },
    onError: (err) => setPaymentError(err.message),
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
          items: cartItems.map((line) => ({
            menuItemId: line.menuItemId,
            variantId: line.variantId,
            modifierIds: line.modifierIds,
            quantity: line.quantity,
            specialInstructions: line.specialInstructions ?? null,
          })),
          customerNotes: customerNotes.trim() || null,
        }),
      }),
    onSuccess: (created) => {
      setOrderError(null);
      setCustomerNotes('');
      clearCart();
      setSelectedOrderId(created.id);
      void queryClient.invalidateQueries({ queryKey: ['public', 'orders', sessionToken] });
      void queryClient.invalidateQueries({ queryKey: ['public', 'menu', sessionToken] });
    },
    onError: (err) => setOrderError(err.message),
  });

  const cancelOrderMutation = useMutation({
    mutationFn: (orderId: string) =>
      apiFetch<OrderDetailDto>(`/api/v1/public/orders/${orderId}/cancel`, {
        method: 'POST',
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': sessionToken! },
        body: JSON.stringify({ reason: 'Cancelled by guest' }),
      }),
    onSuccess: (updated) => {
      setOrderError(null);
      void queryClient.invalidateQueries({ queryKey: ['public', 'orders', sessionToken] });
      void queryClient.invalidateQueries({ queryKey: ['public', 'order', sessionToken, updated.id] });
    },
    onError: (err) => setOrderError(err.message),
  });

  const handleManualResolve = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!manualToken.trim()) {
      return;
    }

    setIsResolving(true);
    setResolveError(null);
    try {
      const result = await apiFetch<QrResolveResponseDto>('/api/v1/public/qr/resolve', {
        method: 'POST',
        skipAuth: true,
        body: JSON.stringify({
          token: manualToken.trim(),
          existingSessionToken: sessionToken,
        }),
      });
      saveGuestToken(result.sessionToken);
      setSessionToken(result.sessionToken);
    } catch (err) {
      setResolveError(err instanceof Error ? err.message : 'Unable to resolve QR code.');
    } finally {
      setIsResolving(false);
    }
  };

  const handleLeaveTable = async () => {
    if (sessionToken) {
      try {
        await apiFetch<void>('/api/v1/public/sessions/close', {
          method: 'POST',
          skipAuth: true,
          headers: { 'X-Guest-Session-Token': sessionToken },
        });
      } catch {
        // Clear local state regardless.
      }
    }
    clearCart();
    saveGuestToken(null);
    setSessionToken(null);
  };

  return (
    <section aria-labelledby="scan-qr-heading" style={{ maxWidth: 920, margin: '1rem auto' }}>
      <div className="card">
        <h1 id="scan-qr-heading" style={{ marginTop: 0, fontSize: '1.35rem' }}>
          Table QR Check-In & Ordering
        </h1>
        <form onSubmit={(e) => void handleManualResolve(e)} style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <input
            aria-label="QR token or scan URL"
            placeholder="Paste table QR token or URL"
            value={manualToken}
            onChange={(e) => setManualToken(e.target.value)}
            style={{ flex: 1, minWidth: 200, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
          />
          <button type="submit" className="btn" disabled={isResolving}>
            {isResolving ? 'Resolving...' : 'Resolve Table'}
          </button>
        </form>
      </div>

      {isResolving ? <LoadingState title="Validating table QR code..." /> : null}
      {resolveError ? <ErrorState title="QR Code Rejected" description={resolveError} /> : null}

      {sessionToken && currentSessionQuery.isLoading ? (
        <LoadingState title="Loading active table session..." />
      ) : sessionToken && currentSessionQuery.isError ? (
        <ErrorState
          title="Table Session Ended"
          description={currentSessionQuery.error.message}
          onRetry={() => void currentSessionQuery.refetch()}
        />
      ) : currentSessionQuery.data ? (
        <>
          <div className="card">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
              <BrandBadge
                displayName={
                  currentSessionQuery.data.brandDisplayName?.trim() ||
                  currentSessionQuery.data.restaurantName
                }
                logoUrl={currentSessionQuery.data.logoUrl}
                primaryColorHex={currentSessionQuery.data.primaryColorHex}
                subtitle={`${currentSessionQuery.data.branchName} — Table ${currentSessionQuery.data.tableNumber}`}
                size={48}
              />
              <button
                type="button"
                className="btn"
                style={{ background: '#52525b' }}
                onClick={() => void handleLeaveTable()}
              >
                End Table Session
              </button>
            </div>
          </div>

          {publicMenuQuery.data?.qrDisplayMode === 'Brochure' && publicMenuQuery.data.brochure ? (
            <div style={{ marginBottom: 16 }}>
              <BrochureView
                title={publicMenuQuery.data.brochure.title}
                subtitle={publicMenuQuery.data.brochure.subtitle}
                footerText={publicMenuQuery.data.brochure.footerText}
                themeKey={publicMenuQuery.data.brochure.themeKey}
                primaryColorHex={publicMenuQuery.data.brochure.primaryColorHex}
                accentColorHex={publicMenuQuery.data.brochure.accentColorHex}
                layoutStyle={publicMenuQuery.data.brochure.layoutStyle}
                showLogo={publicMenuQuery.data.brochure.showLogo}
                showPrices={publicMenuQuery.data.brochure.showPrices}
                showDescriptions={publicMenuQuery.data.brochure.showDescriptions}
                showDietaryBadges={publicMenuQuery.data.brochure.showDietaryBadges}
                showItemImages={publicMenuQuery.data.brochure.showItemImages}
                useUploadedAsset={publicMenuQuery.data.brochure.useUploadedAsset}
                uploadedAssetUrl={publicMenuQuery.data.brochure.uploadedAssetUrl}
                uploadedAssetContentType={publicMenuQuery.data.brochure.uploadedAssetContentType}
                uploadedAssetFileName={publicMenuQuery.data.brochure.uploadedAssetFileName}
                logoUrl={publicMenuQuery.data.brochure.logoUrl}
                currencyCode={publicMenuQuery.data.brochure.currencyCode}
                branchLabel={`${publicMenuQuery.data.brochure.branchName} · Table ${publicMenuQuery.data.brochure.tableNumber}`}
                sections={publicMenuQuery.data.brochure.sections}
              />
            </div>
          ) : (
          <>
          <div className="card">
            <div style={{ display: 'flex', gap: 12, flexWrap: 'wrap', alignItems: 'center', marginBottom: 12 }}>
              <input
                aria-label="Search menu"
                placeholder="Search dishes..."
                value={menuSearch}
                onChange={(e) => setMenuSearch(e.target.value)}
                style={{ flex: 1, minWidth: 180, padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
              />
              {publicMenuQuery.data ? (
                <select
                  aria-label="Filter category"
                  value={selectedCategoryId}
                  onChange={(e) => setSelectedCategoryId(e.target.value)}
                  style={{ padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                >
                  <option value="">All Categories</option>
                  {publicMenuQuery.data.categories.map((cat) => (
                    <option key={cat.id} value={cat.id}>
                      {cat.name}
                    </option>
                  ))}
                </select>
              ) : null}
              <label style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                <input type="checkbox" checked={vegOnly} onChange={(e) => setVegOnly(e.target.checked)} />
                Veg
              </label>
              <label style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                <input type="checkbox" checked={veganOnly} onChange={(e) => setVeganOnly(e.target.checked)} />
                Vegan
              </label>
              <label style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                <input type="checkbox" checked={gfOnly} onChange={(e) => setGfOnly(e.target.checked)} />
                GF
              </label>
            </div>

            {publicMenuQuery.isLoading ? (
              <LoadingState title="Loading menu..." />
            ) : publicMenuQuery.isError ? (
              <ErrorState
                title="Unable to load menu"
                description={publicMenuQuery.error.message}
                onRetry={() => void publicMenuQuery.refetch()}
              />
            ) : !publicMenuQuery.data || publicMenuQuery.data.categories.length === 0 ? (
              <EmptyState title="No menu items match" description="Try clearing filters or ask staff." />
            ) : (
              publicMenuQuery.data.categories.map((category) => (
                <div key={category.id} style={{ marginBottom: 16 }}>
                  <h2 style={{ fontSize: '1.1rem', marginBottom: 8 }}>{category.name}</h2>
                  <div className="meta-grid" style={{ marginTop: 0 }}>
                    {category.items.map((item) => (
                      <div className="meta-item" key={item.id}>
                        {item.imageUrl ? (
                          <img
                            src={resolveAssetUrl(item.imageUrl)}
                            alt={item.name}
                            style={{ width: '100%', height: 120, objectFit: 'cover', borderRadius: 6, marginBottom: 8 }}
                          />
                        ) : null}
                        <div className="meta-value">{item.name}</div>
                        {item.description ? (
                          <div style={{ fontSize: '0.85rem', color: 'var(--color-text-muted)', marginTop: 4 }}>
                            {item.description}
                          </div>
                        ) : null}
                        <div style={{ marginTop: 6, fontWeight: 600 }}>
                          {publicMenuQuery.data.currencyCode} {item.effectivePrice.toFixed(2)}
                        </div>
                        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', marginTop: 6 }}>
                          {item.isVegetarian ? <span className="badge badge-success">Veg</span> : null}
                          {item.isVegan ? <span className="badge badge-success">Vegan</span> : null}
                          {item.isGlutenFree ? <span className="badge badge-warning">GF</span> : null}
                          {!item.isAvailable ? (
                            <span className="badge badge-error">
                              {item.unavailableReason ?? 'Sold Out'}
                            </span>
                          ) : null}
                        </div>
                        {item.allergenInfo ? (
                          <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)', marginTop: 4 }}>
                            Allergens: {item.allergenInfo}
                          </div>
                        ) : null}
                        <button
                          type="button"
                          className="btn"
                          disabled={!item.isAvailable}
                          style={{ marginTop: 10, width: '100%' }}
                          onClick={() => setCustomizingItem(item)}
                        >
                          {item.isAvailable ? 'Customize & Add' : 'Unavailable'}
                        </button>
                      </div>
                    ))}
                  </div>
                </div>
              ))
            )}
          </div>
          </>
          )}

          <div className="card" aria-labelledby="cart-summary-heading">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
              <h2 id="cart-summary-heading" style={{ margin: 0, fontSize: '1.15rem' }}>
                Your Cart ({totalQuantity})
              </h2>
              {cartItems.length > 0 ? (
                <button
                  type="button"
                  className="btn"
                  style={{ background: '#52525b', padding: '0.35rem 0.75rem' }}
                  onClick={clearCart}
                >
                  Clear Cart
                </button>
              ) : null}
            </div>

            {orderError ? (
              <div role="alert" style={{ color: 'var(--color-error-text)', marginTop: 8 }}>
                {orderError}
              </div>
            ) : null}

            {cartItems.length === 0 ? (
              <p style={{ color: 'var(--color-text-muted)', marginBottom: 0 }}>
                Select items from the menu above to calculate server-confirmed totals and place an order.
              </p>
            ) : (
              <>
                <div style={{ display: 'grid', gap: 8, marginTop: 12 }}>
                  {cartItems.map((line) => (
                    <div
                      key={line.lineKey}
                      className="meta-item"
                      style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}
                    >
                      <div>
                        <div style={{ fontWeight: 600 }}>{line.displayName}</div>
                        {line.specialInstructions ? (
                          <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)' }}>
                            Note: {line.specialInstructions}
                          </div>
                        ) : null}
                      </div>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                        <button
                          type="button"
                          className="btn"
                          style={{ padding: '0.25rem 0.6rem' }}
                          onClick={() => updateQuantity(line.lineKey, line.quantity - 1)}
                        >
                          -
                        </button>
                        <span>{line.quantity}</span>
                        <button
                          type="button"
                          className="btn"
                          style={{ padding: '0.25rem 0.6rem' }}
                          onClick={() => updateQuantity(line.lineKey, line.quantity + 1)}
                        >
                          +
                        </button>
                        <button
                          type="button"
                          className="btn"
                          style={{ padding: '0.25rem 0.6rem', background: '#991b1b' }}
                          onClick={() => removeItem(line.lineKey)}
                        >
                          Remove
                        </button>
                      </div>
                    </div>
                  ))}
                </div>

                {cartValidationQuery.isLoading ? (
                  <LoadingState title="Calculating server totals..." />
                ) : cartValidationQuery.isError ? (
                  <ErrorState
                    title="Unable to validate cart"
                    description={cartValidationQuery.error.message}
                    onRetry={() => void cartValidationQuery.refetch()}
                  />
                ) : cartValidationQuery.data ? (
                  <div className="meta-item" style={{ marginTop: 12 }}>
                    {cartValidationQuery.data.issues.length > 0 ? (
                      <div role="alert" style={{ marginBottom: 10 }}>
                        <span className="badge badge-error">Action Required</span>
                        {cartValidationQuery.data.issues.map((issue, idx) => (
                          <p key={idx} style={{ color: 'var(--color-error-text)', margin: '4px 0 0' }}>
                            {issue.message}
                          </p>
                        ))}
                      </div>
                    ) : (
                      <span className="badge badge-success">Server Totals Verified</span>
                    )}
                    <div className="meta-grid">
                      <div className="meta-item">
                        <div className="meta-label">Subtotal</div>
                        <div className="meta-value">
                          {cartValidationQuery.data.currencyCode}{' '}
                          {cartValidationQuery.data.subtotal.toFixed(2)}
                        </div>
                      </div>
                      <div className="meta-item">
                        <div className="meta-label">
                          Service ({cartValidationQuery.data.serviceChargePercent}%)
                        </div>
                        <div className="meta-value">
                          {cartValidationQuery.data.currencyCode}{' '}
                          {cartValidationQuery.data.serviceChargeAmount.toFixed(2)}
                        </div>
                      </div>
                      <div className="meta-item">
                        <div className="meta-label">Tax ({cartValidationQuery.data.taxRatePercent}%)</div>
                        <div className="meta-value">
                          {cartValidationQuery.data.currencyCode}{' '}
                          {cartValidationQuery.data.taxAmount.toFixed(2)}
                        </div>
                      </div>
                      <div className="meta-item">
                        <div className="meta-label">Total</div>
                        <div className="meta-value">
                          {cartValidationQuery.data.currencyCode}{' '}
                          {cartValidationQuery.data.totalAmount.toFixed(2)}
                        </div>
                      </div>
                    </div>

                    <div style={{ marginTop: 12 }}>
                      <label htmlFor="order-notes" style={{ display: 'block', fontWeight: 600, fontSize: '0.875rem', marginBottom: 4 }}>
                        Order Notes (Optional)
                      </label>
                      <input
                        id="order-notes"
                        maxLength={500}
                        placeholder="Kitchen instructions, cutlery request..."
                        value={customerNotes}
                        onChange={(e) => setCustomerNotes(e.target.value)}
                        style={{ width: '100%', padding: '0.5rem', borderRadius: 6, border: '1px solid var(--color-border)' }}
                      />
                    </div>

                    <button
                      type="button"
                      className="btn"
                      disabled={!cartValidationQuery.data.isValid || placeOrderMutation.isPending}
                      style={{ marginTop: 12, width: '100%' }}
                      onClick={() => placeOrderMutation.mutate()}
                    >
                      {placeOrderMutation.isPending ? 'Submitting Order...' : 'Place Order'}
                    </button>
                  </div>
                ) : null}
              </>
            )}
          </div>

          <div className="card" aria-labelledby="table-orders-heading">
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
              <h2 id="table-orders-heading" style={{ margin: 0, fontSize: '1.15rem' }}>
                Table Orders{' '}
                <span className={`badge ${guestRealtimeStatus === 'connected' ? 'badge-success' : 'badge-warning'}`}>
                  {guestRealtimeStatus}
                </span>
              </h2>
              <button
                type="button"
                className="btn"
                style={{ padding: '0.35rem 0.75rem' }}
                onClick={() => void ordersQuery.refetch()}
              >
                Refresh Status
              </button>
            </div>

            {paymentError ? (
              <div role="alert" style={{ color: 'var(--color-error-text)', marginTop: 8 }}>
                {paymentError}
              </div>
            ) : null}

            {ordersQuery.isLoading ? (
              <LoadingState title="Loading table orders..." />
            ) : !ordersQuery.data || ordersQuery.data.length === 0 ? (
              <p style={{ color: 'var(--color-text-muted)', marginBottom: 0 }}>
                No orders placed in this table session yet.
              </p>
            ) : (
              <div className="meta-grid">
                {ordersQuery.data.map((order) => (
                  <div className="meta-item" key={order.id}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 6 }}>
                      <strong>{order.orderNumber}</strong>
                      <div style={{ display: 'flex', gap: 4 }}>
                        <span className="badge badge-warning">{order.status}</span>
                        <span
                          className={`badge ${
                            order.paymentStatus === 'Paid'
                              ? 'badge-success'
                              : order.paymentStatus === 'Failed'
                                ? 'badge-error'
                                : 'badge-warning'
                          }`}
                        >
                          {order.paymentStatus}
                        </span>
                      </div>
                    </div>
                    <div style={{ fontSize: '0.9rem', marginTop: 6 }}>
                      {order.itemCount} item(s) — {order.currencyCode} {order.totalAmount.toFixed(2)}
                    </div>
                    <div style={{ display: 'flex', gap: 8, marginTop: 8 }}>
                      <button
                        type="button"
                        className="btn"
                        style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem' }}
                        onClick={() => setSelectedOrderId(order.id)}
                      >
                        Track Details
                      </button>
                      {order.status === 'Pending' ? (
                        <button
                          type="button"
                          className="btn"
                          style={{ padding: '0.3rem 0.6rem', fontSize: '0.8rem', background: '#991b1b' }}
                          onClick={() => {
                            if (window.confirm(`Cancel order ${order.orderNumber}?`)) {
                              cancelOrderMutation.mutate(order.id);
                            }
                          }}
                        >
                          Cancel
                        </button>
                      ) : null}
                    </div>
                  </div>
                ))}
              </div>
            )}

            {selectedOrderId && orderDetailQuery.data ? (
              <div className="meta-item" style={{ marginTop: 12 }}>
                <strong>
                  {orderDetailQuery.data.orderNumber} — Status: {orderDetailQuery.data.status} • Payment:{' '}
                  {orderDetailQuery.data.paymentStatus}
                </strong>
                <ul style={{ margin: '8px 0', paddingLeft: 18 }}>
                  {orderDetailQuery.data.items.map((item) => (
                    <li key={item.id}>
                      {item.quantity}x {item.itemName}
                      {item.variantName ? ` (${item.variantName})` : ''} —{' '}
                      {orderDetailQuery.data.currencyCode} {item.lineTotal.toFixed(2)}
                    </li>
                  ))}
                </ul>
                <div style={{ fontSize: '0.85rem', color: 'var(--color-text-muted)' }}>
                  History:{' '}
                  {orderDetailQuery.data.statusHistory
                    .map((h) => `${h.toStatus} (${new Date(h.changedAtUtc).toLocaleTimeString()})`)
                    .join(' → ')}
                </div>

                {orderDetailQuery.data.status !== 'Cancelled' &&
                orderDetailQuery.data.status !== 'Rejected' &&
                orderDetailQuery.data.paymentStatus !== 'Paid' &&
                orderDetailQuery.data.paymentStatus !== 'Refunded' &&
                orderDetailQuery.data.paymentStatus !== 'PartiallyRefunded' ? (
                  <div style={{ marginTop: 10, display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.35rem 0.7rem', fontSize: '0.85rem', background: '#065f46' }}
                      disabled={createPaymentMutation.isPending}
                      onClick={() =>
                        createPaymentMutation.mutate({
                          orderId: orderDetailQuery.data.id,
                          method: 'Cash',
                        })
                      }
                    >
                      Request Pay Cash at Table
                    </button>
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.35rem 0.7rem', fontSize: '0.85rem' }}
                      disabled={createPaymentMutation.isPending}
                      onClick={() =>
                        createPaymentMutation.mutate({
                          orderId: orderDetailQuery.data.id,
                          method: 'OnlineRazorpay',
                        })
                      }
                    >
                      Pay Online (Razorpay)
                    </button>
                  </div>
                ) : null}

                {orderPaymentsQuery.data && orderPaymentsQuery.data.length > 0 ? (
                  <div style={{ marginTop: 10, fontSize: '0.85rem' }}>
                    <strong>Payment Attempts:</strong>
                    <ul style={{ margin: '4px 0 0', paddingLeft: 18 }}>
                      {orderPaymentsQuery.data.map((p) => (
                        <li key={p.id}>
                          {p.method} — <strong>{p.status}</strong> ({p.currencyCode} {p.amount.toFixed(2)})
                          {p.checkout?.providerOrderId
                            ? ` • Razorpay Order: ${p.checkout.providerOrderId} (Key: ${p.checkout.keyId ?? 'configured'}) — waiting for webhook confirmation`
                            : ''}
                          {p.failureReason ? ` • Error: ${p.failureReason}` : ''}
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}
              </div>
            ) : null}
          </div>

          {customizingItem ? (
            <ItemCustomizationModal
              item={customizingItem}
              currencyCode={currentSessionQuery.data.currencyCode}
              onClose={() => setCustomizingItem(null)}
              onConfirm={(selection) => {
                addItem(selection);
                setCustomizingItem(null);
              }}
            />
          ) : null}
        </>
      ) : null}
    </section>
  );
}
