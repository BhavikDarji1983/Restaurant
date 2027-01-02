import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { apiFetch } from '../../shared/api/client';
import { ErrorState, LoadingState } from '../../shared/components/StateViews';
import { useActiveBranding } from '../../shared/hooks/useActiveBranding';
import type {
  BrochureLayoutStyle,
  BrochureSectionDto,
  BrochureThemeKey,
  MenuBrochureDto,
  MenuCategoryDto,
  MenuItemSummaryDto,
  PagedResultDto,
  QrDisplayMode,
} from '../../shared/types/api';
import { BrochureView } from './BrochureView';

interface MenuBrochureBuilderProps {
  tenantId: string;
  restaurantId: string;
  canEdit: boolean;
}

export function MenuBrochureBuilder({ tenantId, restaurantId, canEdit }: MenuBrochureBuilderProps) {
  const queryClient = useQueryClient();
  const branding = useActiveBranding();

  const [title, setTitle] = useState('');
  const [subtitle, setSubtitle] = useState('');
  const [footerText, setFooterText] = useState('');
  const [themeKey, setThemeKey] = useState<BrochureThemeKey>('classic');
  const [layoutStyle, setLayoutStyle] = useState<BrochureLayoutStyle>('cards');
  const [primaryColorHex, setPrimaryColorHex] = useState('#B45309');
  const [accentColorHex, setAccentColorHex] = useState('#1E40AF');
  const [showLogo, setShowLogo] = useState(true);
  const [showPrices, setShowPrices] = useState(true);
  const [showDescriptions, setShowDescriptions] = useState(true);
  const [showDietaryBadges, setShowDietaryBadges] = useState(true);
  const [showItemImages, setShowItemImages] = useState(true);
  const [useUploadedAsset, setUseUploadedAsset] = useState(false);
  const [sections, setSections] = useState<BrochureSectionDto[]>([]);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const brochureQuery = useQuery({
    queryKey: ['restaurant', restaurantId, 'menu', 'brochure'],
    queryFn: () =>
      apiFetch<MenuBrochureDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/brochure`,
      ),
    enabled: Boolean(tenantId && restaurantId),
  });

  useEffect(() => {
    const data = brochureQuery.data;
    if (!data) return;
    setTitle(data.title);
    setSubtitle(data.subtitle ?? '');
    setFooterText(data.footerText ?? '');
    setThemeKey(data.themeKey);
    setLayoutStyle(data.layoutStyle);
    setPrimaryColorHex(data.primaryColorHex ?? branding?.primaryColorHex ?? '#B45309');
    setAccentColorHex(data.accentColorHex ?? '#1E40AF');
    setShowLogo(data.showLogo);
    setShowPrices(data.showPrices);
    setShowDescriptions(data.showDescriptions);
    setShowDietaryBadges(data.showDietaryBadges);
    setShowItemImages(data.showItemImages);
    setUseUploadedAsset(data.useUploadedAsset);
    setSections(data.sections);
  }, [brochureQuery.data, branding?.primaryColorHex]);

  const applyServerState = (updated: MenuBrochureDto, message: string) => {
    queryClient.setQueryData(['restaurant', restaurantId, 'menu', 'brochure'], updated);
    setErrorMessage(null);
    setStatusMessage(message);
  };

  const saveDraftMutation = useMutation({
    mutationFn: () =>
      apiFetch<MenuBrochureDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/brochure`,
        {
          method: 'PUT',
          body: JSON.stringify({
            title: title.trim(),
            subtitle: subtitle.trim() || null,
            footerText: footerText.trim() || null,
            themeKey,
            primaryColorHex: primaryColorHex.trim() || null,
            accentColorHex: accentColorHex.trim() || null,
            layoutStyle,
            showLogo,
            showPrices,
            showDescriptions,
            showDietaryBadges,
            showItemImages,
            useUploadedAsset,
            sections,
          }),
        },
      ),
    onSuccess: (updated) => applyServerState(updated, 'Brochure draft saved.'),
    onError: (err) => setErrorMessage(err.message),
  });

  const publishMutation = useMutation({
    mutationFn: async () => {
      // Save latest editor state first, then publish snapshot atomically.
      await apiFetch<MenuBrochureDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/brochure`,
        {
          method: 'PUT',
          body: JSON.stringify({
            title: title.trim(),
            subtitle: subtitle.trim() || null,
            footerText: footerText.trim() || null,
            themeKey,
            primaryColorHex: primaryColorHex.trim() || null,
            accentColorHex: accentColorHex.trim() || null,
            layoutStyle,
            showLogo,
            showPrices,
            showDescriptions,
            showDietaryBadges,
            showItemImages,
            useUploadedAsset,
            sections,
          }),
        },
      );
      return apiFetch<MenuBrochureDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/brochure/publish`,
        { method: 'POST' },
      );
    },
    onSuccess: (updated) =>
      applyServerState(updated, 'Brochure published live to all table QR codes.'),
    onError: (err) => setErrorMessage(err.message),
  });

  const qrModeMutation = useMutation({
    mutationFn: (mode: QrDisplayMode) =>
      apiFetch<MenuBrochureDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/qr-display-mode`,
        {
          method: 'PUT',
          body: JSON.stringify({ qrDisplayMode: mode }),
        },
      ),
    onSuccess: (updated) =>
      applyServerState(
        updated,
        `Table QR display mode switched to ${
          updated.qrDisplayMode === 'Brochure' ? 'Custom Menu Brochure' : 'Digital Menu List'
        }.`,
      ),
    onError: (err) => setErrorMessage(err.message),
  });

  const uploadAssetMutation = useMutation({
    mutationFn: (file: File) => {
      const formData = new FormData();
      formData.append('file', file);
      return apiFetch<MenuBrochureDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/brochure/asset`,
        { method: 'POST', body: formData },
      );
    },
    onSuccess: (updated) => {
      setUseUploadedAsset(true);
      applyServerState(updated, 'Brochure file uploaded.');
    },
    onError: (err) => setErrorMessage(err.message),
  });

  const deleteAssetMutation = useMutation({
    mutationFn: () =>
      apiFetch<MenuBrochureDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/brochure/asset`,
        { method: 'DELETE' },
      ),
    onSuccess: (updated) => {
      setUseUploadedAsset(false);
      applyServerState(updated, 'Uploaded brochure file removed.');
    },
    onError: (err) => setErrorMessage(err.message),
  });

  const syncFromCatalog = async () => {
    setErrorMessage(null);
    try {
      const [categories, itemsPage] = await Promise.all([
        apiFetch<MenuCategoryDto[]>(
          `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/categories`,
        ),
        apiFetch<PagedResultDto<MenuItemSummaryDto>>(
          `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/items?page=1&pageSize=200`,
        ),
      ]);
      const itemsByCat = new Map<string, MenuItemSummaryDto[]>();
      for (const item of itemsPage.items.filter((i) => i.isActive)) {
        const list = itemsByCat.get(item.menuCategoryId) ?? [];
        list.push(item);
        itemsByCat.set(item.menuCategoryId, list);
      }

      const synced: BrochureSectionDto[] = categories
        .filter((c) => c.isActive)
        .map((cat, idx) => ({
          id: cat.id,
          title: cat.name,
          subtitle: cat.description,
          menuCategoryId: cat.id,
          sortOrder: idx + 1,
          items: (itemsByCat.get(cat.id) ?? []).map((item) => ({
            menuItemId: item.id,
            name: item.name,
            description: item.description,
            price: item.basePrice,
            imageUrl: item.imageUrl,
            isVegetarian: item.isVegetarian,
            isVegan: item.isVegan,
            isGlutenFree: item.isGlutenFree,
            isSpicy: item.isSpicy,
            allergenInfo: item.allergenInfo,
            isAvailable: item.isActive,
          })),
        }));

      setSections(synced);
      setStatusMessage('Synced sections and items from your Menu Catalog. Remember to save or publish.');
    } catch (err) {
      setErrorMessage(err instanceof Error ? err.message : 'Unable to sync catalog.');
    }
  };

  if (brochureQuery.isLoading) {
    return <LoadingState title="Loading menu brochure builder..." />;
  }

  if (brochureQuery.isError || !brochureQuery.data) {
    return (
      <ErrorState
        title="Unable to load brochure"
        description={brochureQuery.error?.message ?? 'Unknown error'}
        onRetry={() => void brochureQuery.refetch()}
      />
    );
  }

  const currentMode = brochureQuery.data.qrDisplayMode;

  return (
    <div style={{ display: 'grid', gap: '1rem' }}>
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 12, alignItems: 'center' }}>
          <div>
            <h2 style={{ margin: 0, fontSize: '1.15rem' }}>Table QR Display Mode</h2>
            <p style={{ margin: '0.25rem 0 0', fontSize: '0.88rem', color: 'var(--color-text-muted)' }}>
              Switch what guests see when scanning existing table QR codes — updates immediately without reprinting QR codes.
            </p>
          </div>
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            <button
              type="button"
              className="btn"
              disabled={!canEdit || qrModeMutation.isPending}
              style={{
                background: currentMode === 'DigitalMenu' ? 'var(--color-primary)' : '#e4e4e7',
                color: currentMode === 'DigitalMenu' ? '#ffffff' : '#18181b',
              }}
              onClick={() => qrModeMutation.mutate('DigitalMenu')}
            >
              Digital Menu List
            </button>
            <button
              type="button"
              className="btn"
              disabled={!canEdit || qrModeMutation.isPending}
              style={{
                background: currentMode === 'Brochure' ? 'var(--color-primary)' : '#e4e4e7',
                color: currentMode === 'Brochure' ? '#ffffff' : '#18181b',
              }}
              onClick={() => qrModeMutation.mutate('Brochure')}
            >
              Custom Menu Brochure
            </button>
          </div>
        </div>
        <div style={{ marginTop: 10, display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
          <span className={`badge ${brochureQuery.data.isPublished ? 'badge-success' : 'badge-warning'}`}>
            {brochureQuery.data.isPublished
              ? `Published ${brochureQuery.data.publishedAtUtc ? new Date(brochureQuery.data.publishedAtUtc).toLocaleString() : ''}`
              : 'Not Published Yet'}
          </span>
          {currentMode === 'Brochure' && !brochureQuery.data.isPublished ? (
            <span className="badge badge-warning">
              Publish your brochure below so QR guests see it.
            </span>
          ) : null}
        </div>
      </div>

      {errorMessage ? (
        <div className="card" role="alert" style={{ background: 'var(--color-error-bg)', color: 'var(--color-error-text)' }}>
          {errorMessage}
        </div>
      ) : null}
      {statusMessage ? (
        <div className="card" role="status" style={{ background: 'var(--color-success-bg)', color: 'var(--color-success-text)' }}>
          {statusMessage}
        </div>
      ) : null}

      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 10, alignItems: 'center', marginBottom: 12 }}>
          <h3 style={{ margin: 0, fontSize: '1.08rem' }}>Brochure Settings & Theme</h3>
          {canEdit ? (
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <button type="button" className="btn" style={{ background: '#52525b' }} onClick={() => void syncFromCatalog()}>
                Sync from Catalog
              </button>
              <button
                type="button"
                className="btn"
                disabled={saveDraftMutation.isPending || !title.trim()}
                onClick={() => saveDraftMutation.mutate()}
              >
                {saveDraftMutation.isPending ? 'Saving...' : 'Save Draft'}
              </button>
              <button
                type="button"
                className="btn"
                disabled={publishMutation.isPending || !title.trim()}
                style={{ background: '#065f46' }}
                onClick={() => publishMutation.mutate()}
              >
                {publishMutation.isPending ? 'Publishing...' : 'Publish Live to QR'}
              </button>
            </div>
          ) : null}
        </div>

        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: 10 }}>
          <label style={fieldLabel}>
            Brochure Title
            <input value={title} onChange={(e) => setTitle(e.target.value)} disabled={!canEdit} style={inputStyle} />
          </label>
          <label style={fieldLabel}>
            Subtitle
            <input value={subtitle} onChange={(e) => setSubtitle(e.target.value)} disabled={!canEdit} style={inputStyle} />
          </label>
          <label style={fieldLabel}>
            Footer Text
            <input value={footerText} onChange={(e) => setFooterText(e.target.value)} disabled={!canEdit} style={inputStyle} />
          </label>
          <label style={fieldLabel}>
            Theme
            <select value={themeKey} onChange={(e) => setThemeKey(e.target.value as BrochureThemeKey)} disabled={!canEdit} style={inputStyle}>
              <option value="classic">Classic</option>
              <option value="bistro">Bistro</option>
              <option value="minimal">Minimal</option>
              <option value="dark">Dark</option>
            </select>
          </label>
          <label style={fieldLabel}>
            Layout Style
            <select value={layoutStyle} onChange={(e) => setLayoutStyle(e.target.value as BrochureLayoutStyle)} disabled={!canEdit} style={inputStyle}>
              <option value="cards">Cards Grid</option>
              <option value="two-column">Two Column</option>
              <option value="single-column">Single Column</option>
            </select>
          </label>
          <label style={fieldLabel}>
            Primary Color
            <input value={primaryColorHex} onChange={(e) => setPrimaryColorHex(e.target.value)} disabled={!canEdit} placeholder="#B45309" style={inputStyle} />
          </label>
          <label style={fieldLabel}>
            Accent Color
            <input value={accentColorHex} onChange={(e) => setAccentColorHex(e.target.value)} disabled={!canEdit} placeholder="#1E40AF" style={inputStyle} />
          </label>
        </div>

        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 14, marginTop: 12, fontSize: '0.88rem' }}>
          <label><input type="checkbox" checked={showLogo} onChange={(e) => setShowLogo(e.target.checked)} disabled={!canEdit} /> Show Logo</label>
          <label><input type="checkbox" checked={showPrices} onChange={(e) => setShowPrices(e.target.checked)} disabled={!canEdit} /> Show Prices</label>
          <label><input type="checkbox" checked={showDescriptions} onChange={(e) => setShowDescriptions(e.target.checked)} disabled={!canEdit} /> Show Descriptions</label>
          <label><input type="checkbox" checked={showDietaryBadges} onChange={(e) => setShowDietaryBadges(e.target.checked)} disabled={!canEdit} /> Show Dietary Badges</label>
          <label><input type="checkbox" checked={showItemImages} onChange={(e) => setShowItemImages(e.target.checked)} disabled={!canEdit} /> Show Item Images</label>
          <label><input type="checkbox" checked={useUploadedAsset} onChange={(e) => setUseUploadedAsset(e.target.checked)} disabled={!canEdit} /> Use Uploaded Brochure PDF/Image</label>
        </div>

        {canEdit ? (
          <div style={{ marginTop: 14, paddingTop: 12, borderTop: '1px solid var(--color-border)', display: 'flex', flexWrap: 'wrap', gap: 10, alignItems: 'center' }}>
            <label style={{ fontSize: '0.88rem', fontWeight: 600 }}>
              Upload Brochure PDF/Image:
              <input
                type="file"
                accept=".pdf,.jpg,.jpeg,.png,.webp"
                onChange={(e) => {
                  const file = e.target.files?.[0];
                  if (file) uploadAssetMutation.mutate(file);
                }}
                style={{ marginLeft: 8 }}
              />
            </label>
            {brochureQuery.data.uploadedAssetUrl ? (
              <button
                type="button"
                className="btn"
                style={{ background: '#991b1b', fontSize: '0.82rem', padding: '0.35rem 0.7rem' }}
                disabled={deleteAssetMutation.isPending}
                onClick={() => deleteAssetMutation.mutate()}
              >
                Remove Uploaded File
              </button>
            ) : null}
          </div>
        ) : null}
      </div>

      {!useUploadedAsset && sections.length > 0 && canEdit ? (
        <div className="card">
          <h3 style={{ marginTop: 0, fontSize: '1.05rem' }}>Sections ({sections.length})</h3>
          <div style={{ display: 'grid', gap: 10 }}>
            {sections.map((section, sIdx) => (
              <div key={section.id} style={{ border: '1px solid var(--color-border)', borderRadius: 8, padding: 10 }}>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center', marginBottom: 6 }}>
                  <input
                    value={section.title}
                    onChange={(e) =>
                      setSections((prev) =>
                        prev.map((sec, idx) => (idx === sIdx ? { ...sec, title: e.target.value } : sec)),
                      )
                    }
                    style={{ ...inputStyle, maxWidth: 260, fontWeight: 600 }}
                  />
                  <span style={{ fontSize: '0.82rem', color: 'var(--color-text-muted)' }}>
                    {section.items.length} items
                  </span>
                  <button
                    type="button"
                    className="btn"
                    style={{ background: '#991b1b', padding: '0.2rem 0.55rem', fontSize: '0.78rem' }}
                    onClick={() => setSections((prev) => prev.filter((_, idx) => idx !== sIdx))}
                  >
                    Remove Section
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>
      ) : null}

      <div>
        <h3 style={{ margin: '0 0 0.5rem', fontSize: '1.05rem' }}>Live Brochure Preview</h3>
        <BrochureView
          title={title || 'Menu Brochure'}
          subtitle={subtitle || null}
          footerText={footerText || null}
          themeKey={themeKey}
          primaryColorHex={primaryColorHex || null}
          accentColorHex={accentColorHex || null}
          layoutStyle={layoutStyle}
          showLogo={showLogo}
          showPrices={showPrices}
          showDescriptions={showDescriptions}
          showDietaryBadges={showDietaryBadges}
          showItemImages={showItemImages}
          useUploadedAsset={useUploadedAsset}
          uploadedAssetUrl={brochureQuery.data.uploadedAssetUrl}
          uploadedAssetContentType={brochureQuery.data.uploadedAssetContentType}
          uploadedAssetFileName={brochureQuery.data.uploadedAssetFileName}
          logoUrl={branding?.logoUrl ?? null}
          currencyCode="INR"
          sections={sections}
        />
      </div>
    </div>
  );
}

const fieldLabel: React.CSSProperties = {
  display: 'grid',
  gap: 4,
  fontSize: '0.85rem',
  fontWeight: 600,
};

const inputStyle: React.CSSProperties = {
  width: '100%',
  padding: '0.45rem 0.6rem',
  borderRadius: 6,
  border: '1px solid var(--color-border)',
  fontSize: '0.9rem',
  fontWeight: 400,
};
