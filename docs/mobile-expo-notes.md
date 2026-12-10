# Expo Mobile Notes (Expo Go vs Development Builds)

`src/RestaurantOrdering.Mobile` uses Expo Router, TanStack Query, Zustand (client cart state), `@microsoft/signalr`, `expo-secure-store`, `expo-camera`, and `expo-notifications` (`app.json` defines the `restaurant-ordering` custom deep link scheme).

## When Expo Go Works vs Development Build Required
- **Expo Go works for rapid local UI iteration** of standard React Native views, TanStack Query calls, Zustand cart flows, SignalR over HTTP/WS, and basic QR camera scanning in compatible Expo SDK versions.
- **EAS / Custom Development Build (`npx expo prebuild` / `eas build --profile development`) is REQUIRED for:**
  1. Custom URL scheme deep linking (`restaurant-ordering://scan?token=...`) in standalone OS link handling on Android/iOS.
  2. Remote Push Notifications (`expo-notifications` on Android SDK 53+ and iOS APNs production tokens).
  3. Consistent native `expo-camera` permissions, custom app icon/splash, and hardened SSL/ATS behavior against non-localhost API origins.

## Environment Configuration
Set `EXPO_PUBLIC_API_BASE_URL` (e.g., `http://<LAN-IP>:5000` for physical device testing on local network or `https://api.example.com` for staging/production). Never embed JWT signing secrets, database credentials, or payment provider secrets in mobile bundles.

## Verification
```powershell
cd src/RestaurantOrdering.Mobile
npm install
npm run typecheck
```
