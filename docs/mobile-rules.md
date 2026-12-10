# React Native / Expo Rules
Use React Native + Expo + TypeScript, Expo Router, TanStack Query, Zustand only for client state, React Hook Form + Zod, Expo Camera, SecureStore, Notifications, and a compatible SignalR client.

Use one codebase with clear customer, staff, and kitchen navigation areas. Keep modules separable if future app-store needs require separate app binaries.

- Strict typed API contracts; no credentials/private keys in bundle.
- Store auth secrets in SecureStore.
- QR payload is validated by API; it is not authorization by itself.
- Handle permissions, network loss, timeouts, token expiry, reconnects, and API errors.
- Do not claim offline order submission succeeded. Show pending connectivity and require server confirmation.
- After SignalR reconnect, fetch current order state.
- Use safe areas, accessible touch targets, keyboard handling, platform UX, optimized images/lists, and clear loading/error/retry states.
- Push notifications are best-effort; API remains source of truth.
- Document Expo Go limitations and when development builds are needed.
- Screens: QR scanner, restaurant/menu, item customization, cart, checkout, order tracking/history; staff login/branch/order detail/status; kitchen incoming/preparing/ready orders and timers.
