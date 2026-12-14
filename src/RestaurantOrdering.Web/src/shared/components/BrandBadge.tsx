import { resolveAssetUrl } from '../api/client';

interface BrandBadgeProps {
  displayName: string;
  logoUrl?: string | null;
  primaryColorHex?: string | null;
  subtitle?: string | null;
  size?: number;
}

export function BrandBadge({
  displayName,
  logoUrl,
  primaryColorHex,
  subtitle,
  size = 44,
}: BrandBadgeProps) {
  const accentColor = primaryColorHex && /^#[0-9A-Fa-f]{6}$/.test(primaryColorHex)
    ? primaryColorHex
    : 'var(--color-primary)';

  const initials = displayName
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? '')
    .join('') || 'RO';

  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: 12, minWidth: 0 }}>
      {logoUrl ? (
        <img
          src={resolveAssetUrl(logoUrl)}
          alt={`${displayName} logo`}
          style={{
            width: size,
            height: size,
            borderRadius: 8,
            objectFit: 'cover',
            border: `2px solid ${accentColor}`,
            flexShrink: 0,
            backgroundColor: '#ffffff',
          }}
        />
      ) : (
        <div
          aria-hidden="true"
          style={{
            width: size,
            height: size,
            borderRadius: 8,
            backgroundColor: accentColor,
            color: '#ffffff',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            fontWeight: 700,
            fontSize: Math.max(13, Math.round(size * 0.36)),
            flexShrink: 0,
          }}
        >
          {initials}
        </div>
      )}
      <div style={{ minWidth: 0 }}>
        <div style={{ fontWeight: 700, fontSize: '1.05rem', color: 'var(--color-text)' }}>
          {displayName}
        </div>
        {subtitle ? (
          <div style={{ fontSize: '0.85rem', color: 'var(--color-text-muted)' }}>
            {subtitle}
          </div>
        ) : null}
      </div>
    </div>
  );
}
