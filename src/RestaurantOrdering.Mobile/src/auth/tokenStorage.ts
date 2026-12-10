import * as SecureStore from 'expo-secure-store';
import { Platform } from 'react-native';
import type { AuthResponseDto } from '../types/api';

const SESSION_KEY = 'ro_mobile_auth_session';

export async function loadStoredSession(): Promise<AuthResponseDto | null> {
  if (Platform.OS === 'web') {
    return null;
  }

  try {
    const raw = await SecureStore.getItemAsync(SESSION_KEY);
    return raw ? (JSON.parse(raw) as AuthResponseDto) : null;
  } catch {
    return null;
  }
}

export async function saveStoredSession(session: AuthResponseDto): Promise<void> {
  if (Platform.OS === 'web') {
    return;
  }

  await SecureStore.setItemAsync(SESSION_KEY, JSON.stringify(session));
}

export async function clearStoredSession(): Promise<void> {
  if (Platform.OS === 'web') {
    return;
  }

  await SecureStore.deleteItemAsync(SESSION_KEY);
}
