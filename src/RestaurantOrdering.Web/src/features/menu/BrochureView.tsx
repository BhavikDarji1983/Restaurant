import { resolveAssetUrl } from '../../shared/api/client';
import type {
  BrochureLayoutStyle,
  BrochureSectionDto,
  BrochureThemeKey,
} from '../../shared/types/api';

interface BrochureViewProps {
  title: string;
  subtitle?: string | null;
  footerText?: string | null;
  themeKey: BrochureThemeKey;
  primaryColorHex?: string | null;
  accentColorHex?: string | null;
  layoutStyle: BrochureLayoutStyle;
  showLogo: boolean;
  showPrices: boolean;
  showDescriptions: boolean;
  showDietaryBadges: boolean;
  showItemImages: boolean;
  useUploadedAsset: boolean;
  uploadedAssetUrl?: string | null;
  uploadedAssetContentType?: string | null;
  uploadedAssetFileName?: string | null;
  logoUrl?: string | null;
  currencyCode: string;
  branchLabel?: string | null;
  sections: BrochureSectionDto[];
}

const THEME_STYLES: Record<
  BrochureThemeKey,
  { bg: string; surface: string; text: string; muted: string; border: string; font: string }
> = {
  classic: {
    bg: '#fffaf3',
    surface: '#ffffff',
    text: '#292524',
    muted: '#57534e',
    border: '#e7e0d4',
    font: 'Georgia, "Times New Roman", serif',
  },
  bistro: {
    bg: '#f8fafc',
    surface: '#ffffff',
    text: '#0f172a',
    muted: '#475569',
    border: '#cbd5e1',
    font: 'system-ui, -apple-system, sans-serif',
  },
  minimal: {
    bg: '#ffffff',
    surface: '#fafafa',
    text: '#18181b',
    muted: '#52525b',
    border: '#e4e4e7',
    font: 'system-ui, -apple-system, sans-serif',
  },
  dark: {
    bg: '#18181b',
    surface: '#27272a',
    text: '#f4f4f5',
    muted: '#a1a1aa',
    border: '#3f3f46',
    font: 'system-ui, -apple-system, sans-serif',
  },
};

export function BrochureView({
  title,
  subtitle,
  footerText,
  themeKey,
  primaryColorHex,
  accentColorHex,
  layoutStyle,
  showLogo,
  showPrices,
  showDescriptions,
  showDietaryBadges,
  showItemImages,
  useUploadedAsset,
  uploadedAssetUrl,
  uploadedAssetContentType,
  uploadedAssetFileName,
  logoUrl,
  currencyCode,
  branchLabel,
  sections,
}: BrochureViewProps) {
  const palette = THEME_STYLES[themeKey] ?? THEME_STYLES.classic;
  const primary =
    primaryColorHex && /^#[0-9A-Fa-f]{6}$/.test(primaryColorHex) ? primaryColorHex : '#B45309';
  const accent =
    accentColorHex && /^#[0-9A-Fa-f]{6}$/.test(accentColorHex) ? accentColorHex : primary;

  if (useUploadedAsset && uploadedAssetUrl) {
    const resolvedUrl = resolveAssetUrl(uploadedAssetUrl);
    const isPdf =
      uploadedAssetContentType?.toLowerCase() === 'application/pdf' ||
      uploadedAssetUrl.toLowerCase().endsWith('.pdf');

    return (
      <div
        style={{
          background: palette.bg,
          color: palette.text,
          borderRadius: 14,
          border: `1px solid ${palette.border}`,
          overflow: 'hidden',
          boxShadow: 'var(--shadow-sm)',
        }}
      >
        <div
          style={{
            padding: '1rem 1.25rem',
            borderBottom: `2px solid ${primary}`,
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
            flexWrap: 'wrap',
            gap: 10,
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
            {showLogo && logoUrl ? (
              <img
                src={resolveAssetUrl(logoUrl)}
                alt={`${title} logo`}
                style={{
                  width: 44,
                  height: 44,
                  borderRadius: 8,
                  objectFit: 'cover',
                  border: `1px solid ${primary}`,
                  background: '#ffffff',
                }}
              />
            ) : null}
            <div>
              <h2 style={{ margin: 0, fontSize: '1.25rem', fontFamily: palette.font }}>{title}</h2>
              {branchLabel ? (
                <div style={{ fontSize: '0.82rem', color: palette.muted }}>{branchLabel}</div>
              ) : null}
            </div>
          </div>
          <a
            href={resolvedUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="btn"
            style={{ textDecoration: 'none', background: primary, fontSize: '0.85rem' }}
          >
            {isPdf ? 'Open Full PDF' : 'Open Full Image'}
          </a>
        </div>

        <div style={{ padding: '1rem' }}>
          {isPdf ? (
            <iframe
              src={resolvedUrl}
              title={uploadedAssetFileName ?? title}
              style={{
                width: '100%',
                minHeight: 540,
                border: `1px solid ${palette.border}`,
                borderRadius: 8,
                background: '#ffffff',
              }}
            />
          ) : (
            <img
              src={resolvedUrl}
              alt={uploadedAssetFileName ?? title}
              style={{
                width: '100%',
                height: 'auto',
                display: 'block',
                borderRadius: 8,
                border: `1px solid ${palette.border}`,
              }}
            />
          )}
        </div>

        {footerText ? (
          <div
            style={{
              padding: '0.75rem 1.25rem',
              borderTop: `1px solid ${palette.border}`,
              fontSize: '0.85rem',
              color: palette.muted,
              textAlign: 'center',
            }}
          >
            {footerText}
          </div>
        ) : null}
      </div>
    );
  }

  const gridTemplateColumns =
    layoutStyle === 'two-column'
      ? 'repeat(auto-fit, minmax(260px, 1fr))'
      : layoutStyle === 'cards'
        ? 'repeat(auto-fit, minmax(220px, 1fr))'
        : '1fr';

  return (
    <div
      style={{
        background: palette.bg,
        color: palette.text,
        borderRadius: 14,
        border: `1px solid ${palette.border}`,
        padding: '1.5rem',
        boxShadow: 'var(--shadow-sm)',
        fontFamily: palette.font,
      }}
    >
      <header
        style={{
          textAlign: 'center',
          paddingBottom: '1.1rem',
          marginBottom: '1.25rem',
          borderBottom: `3px double ${primary}`,
        }}
      >
        {showLogo && logoUrl ? (
          <img
            src={resolveAssetUrl(logoUrl)}
            alt={`${title} logo`}
            style={{
              width: 72,
              height: 72,
              borderRadius: 14,
              objectFit: 'cover',
              border: `2px solid ${primary}`,
              background: '#ffffff',
              marginBottom: 10,
            }}
          />
        ) : null}
        <h2 style={{ margin: 0, fontSize: '1.75rem', color: primary, letterSpacing: '0.02em' }}>
          {title}
        </h2>
        {subtitle ? (
          <p style={{ margin: '0.35rem 0 0', fontSize: '0.95rem', color: palette.muted }}>
            {subtitle}
          </p>
        ) : null}
        {branchLabel ? (
          <div style={{ marginTop: 8, fontSize: '0.82rem', color: palette.muted }}>{branchLabel}</div>
        ) : null}
      </header>

      {sections.length === 0 ? (
        <p style={{ textAlign: 'center', color: palette.muted }}>
          No sections added to this brochure yet.
        </p>
      ) : (
        <div style={{ display: 'grid', gap: '1.5rem' }}>
          {sections
            .slice()
            .sort((a, b) => a.sortOrder - b.sortOrder)
            .map((section) => (
              <section key={section.id}>
                <div
                  style={{
                    borderBottom: `2px solid ${accent}`,
                    paddingBottom: 6,
                    marginBottom: 12,
                  }}
                >
                  <h3
                    style={{
                      margin: 0,
                      fontSize: '1.2rem',
                      color: primary,
                      textTransform: 'uppercase',
                      letterSpacing: '0.06em',
                    }}
                  >
                    {section.title}
                  </h3>
                  {section.subtitle ? (
                    <p style={{ margin: '2px 0 0', fontSize: '0.85rem', color: palette.muted }}>
                      {section.subtitle}
                    </p>
                  ) : null}
                </div>

                <div style={{ display: 'grid', gridTemplateColumns, gap: 12 }}>
                  {section.items.map((item, idx) => (
                    <div
                      key={`${section.id}-${item.menuItemId ?? idx}-${item.name}`}
                      style={{
                        background: layoutStyle === 'single-column' ? 'transparent' : palette.surface,
                        border:
                          layoutStyle === 'single-column'
                            ? 'none'
                            : `1px solid ${palette.border}`,
                        borderBottom:
                          layoutStyle === 'single-column'
                            ? `1px dashed ${palette.border}`
                            : `1px solid ${palette.border}`,
                        borderRadius: layoutStyle === 'single-column' ? 0 : 10,
                        padding: layoutStyle === 'single-column' ? '0.5rem 0' : '0.8rem',
                        opacity: item.isAvailable ? 1 : 0.6,
                        display: 'flex',
                        flexDirection: layoutStyle === 'cards' ? 'column' : 'row',
                        gap: 10,
                        justifyContent: 'space-between',
                      }}
                    >
                      {showItemImages && item.imageUrl && layoutStyle === 'cards' ? (
                        <img
                          src={resolveAssetUrl(item.imageUrl)}
                          alt={item.name}
                          style={{
                            width: '100%',
                            height: 125,
                            objectFit: 'cover',
                            borderRadius: 8,
                          }}
                        />
                      ) : null}
                      <div style={{ flex: 1, minWidth: 0 }}>
                        <div
                          style={{
                            display: 'flex',
                            justifyContent: 'space-between',
                            alignItems: 'baseline',
                            gap: 8,
                          }}
                        >
                          <span style={{ fontWeight: 700, fontSize: '1rem' }}>{item.name}</span>
                          {showPrices ? (
                            <span style={{ fontWeight: 700, color: accent, whiteSpace: 'nowrap' }}>
                              {currencyCode} {Number(item.price).toFixed(2)}
                            </span>
                          ) : null}
                        </div>

                        {showDescriptions && item.description ? (
                          <p
                            style={{
                              margin: '4px 0 0',
                              fontSize: '0.86rem',
                              color: palette.muted,
                              lineHeight: 1.4,
                            }}
                          >
                            {item.description}
                          </p>
                        ) : null}

                        {showDietaryBadges ? (
                          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 5, marginTop: 6 }}>
                            {item.isVegetarian ? <span className="badge badge-success">Veg</span> : null}
                            {item.isVegan ? <span className="badge badge-success">Vegan</span> : null}
                            {item.isGlutenFree ? <span className="badge badge-warning">GF</span> : null}
                            {item.isSpicy ? <span className="badge badge-error">Spicy</span> : null}
                            {!item.isAvailable ? (
                              <span className="badge badge-error">Unavailable</span>
                            ) : null}
                          </div>
                        ) : null}
                      </div>
                    </div>
                  ))}
                </div>
              </section>
            ))}
        </div>
      )}

      {footerText ? (
        <footer
          style={{
            marginTop: '1.5rem',
            paddingTop: '0.85rem',
            borderTop: `1px solid ${palette.border}`,
            textAlign: 'center',
            fontSize: '0.85rem',
            color: palette.muted,
          }}
        >
          {footerText}
        </footer>
      ) : null}
    </div>
  );
}
