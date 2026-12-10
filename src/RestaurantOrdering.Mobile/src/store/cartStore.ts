import { create } from 'zustand';
import type { CartLineRequest } from '../types/api';

export interface MobileCartItem extends CartLineRequest {
  lineKey: string;
  displayName: string;
}

interface CartState {
  items: MobileCartItem[];
  addItem: (item: Omit<MobileCartItem, 'lineKey'>) => void;
  updateQuantity: (lineKey: string, quantity: number) => void;
  removeItem: (lineKey: string) => void;
  clearCart: () => void;
}

function buildLineKey(item: Omit<MobileCartItem, 'lineKey'>): string {
  const sortedMods = [...item.modifierIds].sort().join(',');
  const notes = (item.specialInstructions ?? '').trim().toLowerCase();
  return `${item.menuItemId}::${item.variantId ?? 'base'}::${sortedMods}::${notes}`;
}

export const useCartStore = create<CartState>((set) => ({
  items: [],
  addItem: (incoming) =>
    set((state) => {
      const lineKey = buildLineKey(incoming);
      const existing = state.items.find((x) => x.lineKey === lineKey);
      if (existing) {
        return {
          items: state.items.map((x) =>
            x.lineKey === lineKey
              ? { ...x, quantity: Math.min(50, x.quantity + incoming.quantity) }
              : x,
          ),
        };
      }
      return { items: [...state.items, { ...incoming, lineKey }] };
    }),
  updateQuantity: (lineKey, quantity) =>
    set((state) => ({
      items:
        quantity <= 0
          ? state.items.filter((x) => x.lineKey !== lineKey)
          : state.items.map((x) =>
              x.lineKey === lineKey ? { ...x, quantity: Math.min(50, quantity) } : x,
            ),
    })),
  removeItem: (lineKey) =>
    set((state) => ({
      items: state.items.filter((x) => x.lineKey !== lineKey),
    })),
  clearCart: () => set({ items: [] }),
}));
