import { useRouter } from 'expo-router';
import { useEffect, useState } from 'react';
import {
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { apiFetch } from '../src/api/client';
import { useAuth } from '../src/auth/AuthContext';
import { RoleBadgeList } from '../src/components/RoleBadge';
import { ApiError, type CurrentUserDto } from '../src/types/api';

export default function ProfileScreen() {
  const router = useRouter();
  const { user, updateUserProfile } = useAuth();
  const [fullName, setFullName] = useState(user?.fullName ?? '');
  const [phoneNumber, setPhoneNumber] = useState(user?.phoneNumber ?? '');
  const [isSaving, setIsSaving] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  useEffect(() => {
    if (user) {
      setFullName(user.fullName ?? '');
      setPhoneNumber(user.phoneNumber ?? '');
    }
  }, [user]);

  if (!user) {
    return (
      <SafeAreaView style={styles.container} edges={['bottom']}>
        <View style={styles.content}>
          <View style={styles.card}>
            <Text style={styles.title}>Not Signed In</Text>
            <Pressable style={styles.button} onPress={() => router.replace('/login')}>
              <Text style={styles.buttonText}>Go to Sign In</Text>
            </Pressable>
          </View>
        </View>
      </SafeAreaView>
    );
  }

  const handleSave = async () => {
    const trimmedName = fullName.trim();
    if (trimmedName.length < 2) {
      setErrorMessage('Display name must be at least 2 characters.');
      setSuccessMessage(null);
      return;
    }

    setIsSaving(true);
    setErrorMessage(null);
    setSuccessMessage(null);
    try {
      const updated = await apiFetch<CurrentUserDto>('/api/v1/auth/me', {
        method: 'PUT',
        body: JSON.stringify({
          fullName: trimmedName,
          phoneNumber: phoneNumber.trim() || null,
        }),
      });
      await updateUserProfile(updated);
      setSuccessMessage('Profile updated successfully.');
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'Unable to update profile right now.',
      );
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <SafeAreaView style={styles.container} edges={['bottom']}>
      <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
        <View style={styles.card}>
          <Text style={styles.title}>My Profile</Text>
          <Text style={styles.rowText}>Email: {user.email}</Text>
          <Text style={styles.rowText}>Tenant: {user.tenantName ?? 'Platform'}</Text>
          <RoleBadgeList roles={user.roles} />
        </View>

        <View style={styles.card}>
          <Text style={styles.label}>Display Name / Full Name</Text>
          <TextInput
            style={styles.input}
            value={fullName}
            onChangeText={setFullName}
            placeholder="e.g. Bhavik Darji"
            autoCapitalize="words"
          />

          <Text style={styles.label}>Phone Number (optional)</Text>
          <TextInput
            style={styles.input}
            value={phoneNumber}
            onChangeText={setPhoneNumber}
            placeholder="e.g. +91-9876543210"
            keyboardType="phone-pad"
          />

          {errorMessage ? <Text style={styles.errorText}>{errorMessage}</Text> : null}
          {successMessage ? <Text style={styles.successText}>{successMessage}</Text> : null}

          <Pressable
            accessibilityRole="button"
            disabled={isSaving}
            style={[styles.button, isSaving ? styles.buttonDisabled : null]}
            onPress={() => void handleSave()}
          >
            <Text style={styles.buttonText}>{isSaving ? 'Saving...' : 'Save Profile'}</Text>
          </Pressable>
        </View>
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
  },
  content: {
    padding: 16,
    gap: 12,
  },
  card: {
    backgroundColor: '#ffffff',
    borderRadius: 12,
    padding: 16,
    borderWidth: 1,
    borderColor: '#e4e4e7',
    gap: 8,
  },
  title: {
    fontSize: 18,
    fontWeight: '700',
    color: '#18181b',
  },
  rowText: {
    fontSize: 14,
    color: '#18181b',
  },
  label: {
    fontSize: 14,
    fontWeight: '600',
    color: '#18181b',
    marginTop: 4,
  },
  input: {
    borderWidth: 1,
    borderColor: '#d4d4d8',
    borderRadius: 8,
    paddingHorizontal: 12,
    paddingVertical: 10,
    fontSize: 15,
    color: '#18181b',
    backgroundColor: '#ffffff',
  },
  button: {
    marginTop: 8,
    backgroundColor: '#b45309',
    paddingVertical: 12,
    borderRadius: 8,
    alignItems: 'center',
    minHeight: 44,
    justifyContent: 'center',
  },
  buttonDisabled: {
    opacity: 0.65,
  },
  buttonText: {
    color: '#ffffff',
    fontWeight: '600',
    fontSize: 14,
  },
  errorText: {
    color: '#991b1b',
    fontSize: 13,
  },
  successText: {
    color: '#065f46',
    fontSize: 13,
    fontWeight: '600',
  },
});
