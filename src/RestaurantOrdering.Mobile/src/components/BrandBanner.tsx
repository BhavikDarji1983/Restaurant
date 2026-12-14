import { Image, StyleSheet, Text, View } from 'react-native';
import { resolveAssetUrl } from '../api/client';

interface BrandBannerProps {
  displayName: string;
  logoUrl?: string | null;
  primaryColorHex?: string | null;
  subtitle?: string | null;
  size?: number;
}

export function BrandBanner({
  displayName,
  logoUrl,
  primaryColorHex,
  subtitle,
  size = 52,
}: BrandBannerProps) {
  const accentColor =
    primaryColorHex && /^#[0-9A-Fa-f]{6}$/.test(primaryColorHex)
      ? primaryColorHex
      : '#b45309';

  const initials =
    displayName
      .trim()
      .split(/\s+/)
      .slice(0, 2)
      .map((part) => part[0]?.toUpperCase() ?? '')
      .join('') || 'RO';

  return (
    <View style={styles.row}>
      {logoUrl ? (
        <Image
          source={{ uri: resolveAssetUrl(logoUrl) }}
          accessibilityLabel={`${displayName} logo`}
          style={[
            styles.logo,
            {
              width: size,
              height: size,
              borderColor: accentColor,
            },
          ]}
        />
      ) : (
        <View
          style={[
            styles.fallback,
            {
              width: size,
              height: size,
              backgroundColor: accentColor,
            },
          ]}
        >
          <Text style={[styles.initials, { fontSize: Math.max(15, Math.round(size * 0.36)) }]}>
            {initials}
          </Text>
        </View>
      )}
      <View style={styles.textWrap}>
        <Text style={styles.name}>{displayName}</Text>
        {subtitle ? <Text style={styles.subtitle}>{subtitle}</Text> : null}
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  row: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
  },
  logo: {
    borderRadius: 10,
    borderWidth: 2,
    backgroundColor: '#ffffff',
    resizeMode: 'cover',
  },
  fallback: {
    borderRadius: 10,
    alignItems: 'center',
    justifyContent: 'center',
  },
  initials: {
    color: '#ffffff',
    fontWeight: '700',
  },
  textWrap: {
    flex: 1,
    gap: 2,
  },
  name: {
    fontSize: 18,
    fontWeight: '700',
    color: '#18181b',
  },
  subtitle: {
    fontSize: 13,
    color: '#52525b',
  },
});
