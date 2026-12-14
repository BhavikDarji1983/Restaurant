import { CameraView, useCameraPermissions, type BarcodeScanningResult } from 'expo-camera';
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
import { BrandBanner } from '../src/components/BrandBanner';
import {
  clearGuestSessionToken,
  loadGuestSessionToken,
  saveGuestSessionToken,
} from '../src/auth/tokenStorage';
import {
  ApiError,
  type GuestSessionInfoDto,
  type QrResolveResponseDto,
} from '../src/types/api';

export default function ScanTableQrScreen() {
  const router = useRouter();
  const { token: deepLinkToken } = useLocalSearchParams<{ token?: string }>();
  const [permission, requestPermission] = useCameraPermissions();
  const [manualToken, setManualToken] = useState(deepLinkToken ?? '');
  const [sessionToken, setSessionToken] = useState<string | null>(null);
  const [activeSession, setActiveSession] = useState<GuestSessionInfoDto | null>(null);
  const [isBusy, setIsBusy] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [scannerPaused, setScannerPaused] = useState(false);

  useEffect(() => {
    let active = true;
    async function restoreGuestSession() {
      const storedToken = await loadGuestSessionToken();
      if (!active || !storedToken) {
        return;
      }

      setIsBusy(true);
      try {
        const info = await apiFetch<GuestSessionInfoDto>('/api/v1/public/sessions/current', {
          skipAuth: true,
          headers: { 'X-Guest-Session-Token': storedToken },
        });
        if (active) {
          setSessionToken(storedToken);
          setActiveSession(info);
        }
      } catch {
        await clearGuestSessionToken();
      } finally {
        if (active) {
          setIsBusy(false);
        }
      }
    }

    void restoreGuestSession();
    return () => {
      active = false;
    };
  }, []);

  const resolveToken = async (rawInput: string) => {
    const trimmed = rawInput.trim();
    if (!trimmed || isBusy) {
      return;
    }

    setScannerPaused(true);
    setIsBusy(true);
    setErrorMessage(null);

    try {
      const resolved = await apiFetch<QrResolveResponseDto>('/api/v1/public/qr/resolve', {
        method: 'POST',
        skipAuth: true,
        body: JSON.stringify({
          token: trimmed,
          existingSessionToken: sessionToken,
        }),
      });

      await saveGuestSessionToken(resolved.sessionToken);
      setSessionToken(resolved.sessionToken);

      const info = await apiFetch<GuestSessionInfoDto>('/api/v1/public/sessions/current', {
        skipAuth: true,
        headers: { 'X-Guest-Session-Token': resolved.sessionToken },
      });
      setActiveSession(info);
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError
          ? error.message
          : 'Unable to validate QR code. Check connectivity and try again.',
      );
      setScannerPaused(false);
    } finally {
      setIsBusy(false);
    }
  };

  useEffect(() => {
    if (deepLinkToken) {
      void resolveToken(deepLinkToken);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [deepLinkToken]);

  const handleBarcodeScanned = (result: BarcodeScanningResult) => {
    if (!scannerPaused && result.data) {
      void resolveToken(result.data);
    }
  };

  const handleEndSession = async () => {
    if (sessionToken) {
      try {
        await apiFetch<void>('/api/v1/public/sessions/close', {
          method: 'POST',
          skipAuth: true,
          headers: { 'X-Guest-Session-Token': sessionToken },
        });
      } catch {
        // Clear local state regardless of network status.
      }
    }
    await clearGuestSessionToken();
    setSessionToken(null);
    setActiveSession(null);
    setScannerPaused(false);
  };

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        {activeSession ? (
          <View style={styles.card}>
            <BrandBanner
              displayName={activeSession.brandDisplayName?.trim() || activeSession.restaurantName}
              logoUrl={activeSession.logoUrl}
              primaryColorHex={activeSession.primaryColorHex}
              subtitle={`${activeSession.branchName} · Table ${activeSession.tableNumber}`}
              size={48}
            />
            <Text style={styles.successTitle}>Active Table Session</Text>
            <Text style={styles.rowText}>
              Currency: {activeSession.currencyCode} ({activeSession.taxRatePercent}% tax)
            </Text>
            <Pressable
              accessibilityRole="button"
              style={styles.button}
              onPress={() => router.push('/menu')}
            >
              <Text style={styles.buttonText}>Browse Menu</Text>
            </Pressable>
            <Pressable
              accessibilityRole="button"
              style={styles.secondaryButton}
              onPress={() => router.push('/orders')}
            >
              <Text style={styles.secondaryButtonText}>My Table Orders</Text>
            </Pressable>
            <Pressable
              accessibilityRole="button"
              style={styles.secondaryButton}
              onPress={() => void handleEndSession()}
            >
              <Text style={styles.secondaryButtonText}>Leave Table</Text>
            </Pressable>
          </View>
        ) : (
          <View style={styles.card}>
            <Text style={styles.title}>Scan Table QR Code</Text>
            <Text style={styles.muted}>
              Scan the QR code on your dining table to start ordering.
            </Text>

            {!permission ? (
              <ActivityIndicator />
            ) : !permission.granted ? (
              <View style={styles.permissionBox}>
                <Text style={styles.muted}>
                  Camera access is needed to scan table QR codes.
                </Text>
                <Pressable
                  accessibilityRole="button"
                  style={styles.button}
                  onPress={() => void requestPermission()}
                >
                  <Text style={styles.buttonText}>Allow Camera</Text>
                </Pressable>
              </View>
            ) : (
              <View style={styles.cameraContainer}>
                <CameraView
                  style={styles.camera}
                  barcodeScannerSettings={{ barcodeTypes: ['qr'] }}
                  onBarcodeScanned={scannerPaused ? undefined : handleBarcodeScanned}
                />
              </View>
            )}

            <Text style={styles.label}>Or enter QR token / link manually</Text>
            <TextInput
              style={styles.input}
              autoCapitalize="none"
              placeholder="Paste QR token or scan URL"
              value={manualToken}
              onChangeText={setManualToken}
            />
            <Pressable
              accessibilityRole="button"
              disabled={isBusy}
              style={[styles.button, isBusy ? styles.buttonDisabled : null]}
              onPress={() => void resolveToken(manualToken)}
            >
              <Text style={styles.buttonText}>
                {isBusy ? 'Validating QR...' : 'Check In to Table'}
              </Text>
            </Pressable>
          </View>
        )}

        {errorMessage ? (
          <View style={styles.errorCard}>
            <Text style={styles.errorTitle}>QR Check-In Failed</Text>
            <Text style={styles.errorText}>{errorMessage}</Text>
            <Pressable
              accessibilityRole="button"
              style={styles.secondaryButton}
              onPress={() => {
                setErrorMessage(null);
                setScannerPaused(false);
              }}
            >
              <Text style={styles.secondaryButtonText}>Scan Again</Text>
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
    padding: 16,
    borderWidth: 1,
    borderColor: '#e4e4e7',
    gap: 10,
  },
  errorCard: {
    backgroundColor: '#fef2f2',
    borderRadius: 12,
    padding: 16,
    borderWidth: 1,
    borderColor: '#fecaca',
    gap: 8,
  },
  title: { fontSize: 18, fontWeight: '700', color: '#18181b' },
  muted: { fontSize: 14, color: '#52525b' },
  rowText: { fontSize: 15, color: '#18181b' },
  successTitle: { fontSize: 16, fontWeight: '700', color: '#065f46' },
  errorTitle: { fontSize: 15, fontWeight: '700', color: '#991b1b' },
  errorText: { fontSize: 14, color: '#991b1b' },
  permissionBox: { gap: 8, paddingVertical: 8 },
  cameraContainer: {
    height: 240,
    borderRadius: 10,
    overflow: 'hidden',
    backgroundColor: '#18181b',
  },
  camera: { flex: 1 },
  label: { fontSize: 14, fontWeight: '600', color: '#18181b', marginTop: 4 },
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
  button: {
    backgroundColor: '#b45309',
    borderRadius: 8,
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 16,
  },
  buttonDisabled: { opacity: 0.6 },
  buttonText: { color: '#ffffff', fontWeight: '600', fontSize: 14 },
  secondaryButton: {
    backgroundColor: '#f4f4f5',
    borderWidth: 1,
    borderColor: '#d4d4d8',
    borderRadius: 8,
    minHeight: 44,
    alignItems: 'center',
    justifyContent: 'center',
    paddingHorizontal: 16,
  },
  secondaryButtonText: { color: '#18181b', fontWeight: '600', fontSize: 14 },
});
