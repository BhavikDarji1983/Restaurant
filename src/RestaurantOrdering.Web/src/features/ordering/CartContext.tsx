import {
  createContext,
  useCallback,
  useContext,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import type { CartLineRequest } from '../../shared/types/api';

const CART_STORAGE_KEY = 'ro_guest_cart_v1';

export interface LocalCartItem extends CartLineRequest {
  lineKey: string;
  displayName: string;
}

interface CartContextValue {
  items: LocalCartItem[];
  totalQuantity: number;
  addItem: (item: Omit<LocalCartItem, 'lineKey'>) => void;
  updateQuantity: (lineKey: string, quantity: number) => void;
  removeItem: (lineKey: string) => void;
  clearCart: () => void;
}

const CartContext = createContext<CartContextValue | undefined>(undefined);

function buildLineKey(item: Omit<LocalCartItem, 'lineKey'>): string {
  const sortedMods = [...item.modifierIds].sort().join(',');
  const notes = (item.specialInstructions ?? '').trim().toLowerCase();
  return `${item.menuItemId}::${item.variantId ?? 'base'}::${sortedMods}::${notes}`;
}

function readStoredCart(): LocalCartItem[] {
  try {
    const raw = sessionStorage.getItem(CART_STORAGE_KEY);
    return raw ? (JSON.parse(raw) as LocalCartItem[]) : [];
  } catch {
    return [];
  }
}

function saveStoredCart(items: LocalCartItem[]): void {
  try {
    sessionStorage.setItem(CART_STORAGE_KEY, JSON.stringify(items));
  } catch {
    // Ignore storage failures.
  }
}

export function CartProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<LocalCartItem[]>(() => readStoredCart());

  const commit = useCallback((updater: (prev: LocalCartItem[]) => LocalCartItem[]) => {
    setItems((prev) => {
      const next = updater(prev);
      saveStoredCart(next);
      return next;
    });
  }, []);

  const addItem = useCallback(
    (incoming: Omit<LocalCartItem, 'lineKey'>) => {
      const lineKey = buildLineKey(incoming);
      commit((prev) => {
        const existing = prev.find((x) => x.lineKey === lineKey);
        if (existing) {
          return prev.map((x) =>
            x.lineKey === lineKey
              ? { ...x, quantity: Math.min(50, x.quantity + incoming.quantity) }
              : x,
          );
        }
        return [...prev, { ...incoming, lineKey }];
      });
    },
    [commit],
  );

  const updateQuantity = useCallback(
    (lineKey: string, quantity: number) => {
      commit((prev) =>
        quantity <= 0
          ? prev.filter((x) => x.lineKey !== lineKey)
          : prev.map((x) => (x.lineKey === lineKey ? { ...x, quantity: Math.min(50, quantity) } : x)),
      );
    },
    [commit],
  );

  const removeItem = useCallback(
    (lineKey: string) => {
      commit((prev) => prev.filter((x) => x.lineKey !== lineKey));
    },
    [commit],
  );

  const clearCart = useCallback(() => {
    commit(() => []);
  }, [commit]);

  const totalQuantity = useMemo(
    () => items.reduce((sum, item) => sum + item.quantity, 0),
    [items],
  );

  const value = useMemo<CartContextValue>(
    () => ({
      items,
      totalQuantity,
      addItem,
      updateQuantity,
      removeItem,
      clearCart,
    }),
    [items, totalQuantity, addItem, updateQuantity, removeItem, clearCart],
  );

  return <CartContext.Provider value={value}>{children}</CartContext.Provider>;
}

export function useCart(): CartContextValue {
  const ctx = useContext(CartContext);
  if (!ctx) {
    throw new Error('useCart must be used inside CartProvider.');
  }
  return ctx;
}
