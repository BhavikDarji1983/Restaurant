import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { Stack } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { AuthProvider } from '../src/auth/AuthContext';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 15_000,
      retry: 1,
    },
  },
});

export default function RootLayout() {
  return (
    <SafeAreaProvider>
      <QueryClientProvider client={queryClient}>
        <AuthProvider>
          <StatusBar style="dark" />
          <Stack
            screenOptions={{
              headerStyle: { backgroundColor: '#ffffff' },
              headerTintColor: '#18181b',
              contentStyle: { backgroundColor: '#f7f7f5' },
            }}
          >
            <Stack.Screen name="index" options={{ title: 'RestaurantOrdering' }} />
            <Stack.Screen name="scan" options={{ title: 'Scan Table QR' }} />
            <Stack.Screen name="menu" options={{ title: 'Table Menu' }} />
            <Stack.Screen name="customize" options={{ title: 'Customize Item' }} />
            <Stack.Screen name="cart" options={{ title: 'Your Cart' }} />
            <Stack.Screen name="orders" options={{ title: 'Table Orders' }} />
            <Stack.Screen name="staff-orders" options={{ title: 'Staff Orders' }} />
            <Stack.Screen name="kitchen" options={{ title: 'Kitchen Display' }} />
            <Stack.Screen name="profile" options={{ title: 'My Profile' }} />
            <Stack.Screen name="login" options={{ title: 'Staff Sign In' }} />
          </Stack>
        </AuthProvider>
      </QueryClientProvider>
    </SafeAreaProvider>
  );
}
