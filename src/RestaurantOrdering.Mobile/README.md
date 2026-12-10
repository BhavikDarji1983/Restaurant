# RestaurantOrdering Mobile (Expo)

Shared React Native + Expo TypeScript app for Customer QR ordering, Staff order operations, and Kitchen display workflow.

## Environment Variables
- `EXPO_PUBLIC_API_BASE_URL`: Base URL of `RestaurantOrdering.API` (for physical devices or emulators, use your LAN IP or tunnel rather than `localhost`).

## Expo Go vs Development Builds
- **Expo Go:** Suitable for initial UI layout and basic HTTP API checks.
- **Development Build (`npx expo run:android` / `npx expo run:ios` / EAS Build):** Required for production-equivalent testing of `expo-notifications` (remote push notifications in SDK 52+), background/device camera permissions, and custom native configuration.
