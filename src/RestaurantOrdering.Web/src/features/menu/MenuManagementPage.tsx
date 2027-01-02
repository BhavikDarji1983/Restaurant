import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { apiFetch, resolveAssetUrl } from '../../shared/api/client';
import { EmptyState, ErrorState, LoadingState } from '../../shared/components/StateViews';
import type {
  MenuCategoryDto,
  MenuItemDetailDto,
  MenuItemSummaryDto,
  PagedResultDto,
} from '../../shared/types/api';
import { useAuth } from '../auth/AuthContext';
import { MenuBrochureBuilder } from './MenuBrochureBuilder';
import { MenuImportPanel } from './MenuImportPanel';

export function MenuManagementPage() {
  const { restaurantId = '' } = useParams();
  const { user } = useAuth();
  const tenantId = user?.tenantId ?? '';
  const queryClient = useQueryClient();

  const canEdit =
    user?.roles.some((r) => r === 'TenantOwner' || r === 'PlatformAdmin') ?? false;

  const [activeTab, setActiveTab] = useState<'catalog' | 'import' | 'brochure'>('catalog');

  const [categoryName, setCategoryName] = useState('');
  const [itemName, setItemName] = useState('');
  const [itemCategoryId, setItemCategoryId] = useState('');
  const [itemPrice, setItemPrice] = useState('12.00');
  const [itemDescription, setItemDescription] = useState('');
  const [itemAllergens, setItemAllergens] = useState('');
  const [isVegetarian, setIsVegetarian] = useState(false);

  const [searchInput, setSearchInput] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [filterCategoryId, setFilterCategoryId] = useState('');
  const [selectedItemId, setSelectedItemId] = useState<string | null>(null);
  const [variantName, setVariantName] = useState('');
  const [variantPrice, setVariantPrice] = useState('14.00');
  const [groupName, setGroupName] = useState('');
  const [modifierName, setModifierName] = useState('');
  const [modifierDelta, setModifierDelta] = useState('2.00');
  const [selectedGroupId, setSelectedGroupId] = useState('');
  const [actionError, setActionError] = useState<string | null>(null);

  useEffect(() => {
    const timer = setTimeout(() => setDebouncedSearch(searchInput), 250);
    return () => clearTimeout(timer);
  }, [searchInput]);

  const categoriesQuery = useQuery({
    queryKey: ['restaurant', restaurantId, 'menu', 'categories'],
    queryFn: () =>
      apiFetch<MenuCategoryDto[]>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/categories`,
      ),
    enabled: Boolean(tenantId && restaurantId),
  });

  useEffect(() => {
    if (!itemCategoryId && categoriesQuery.data && categoriesQuery.data.length > 0) {
      setItemCategoryId(categoriesQuery.data[0].id);
    }
  }, [categoriesQuery.data, itemCategoryId]);

  const itemsQuery = useQuery({
    queryKey: ['restaurant', restaurantId, 'menu', 'items', debouncedSearch, filterCategoryId],
    queryFn: () => {
      const params = new URLSearchParams({ page: '1', pageSize: '50' });
      if (debouncedSearch.trim()) params.set('search', debouncedSearch.trim());
      if (filterCategoryId) params.set('categoryId', filterCategoryId);
      return apiFetch<PagedResultDto<MenuItemSummaryDto>>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/items?${params.toString()}`,
      );
    },
    enabled: Boolean(tenantId && restaurantId),
  });

  const itemDetailQuery = useQuery({
    queryKey: ['restaurant', restaurantId, 'menu', 'item', selectedItemId],
    queryFn: () =>
      apiFetch<MenuItemDetailDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/items/${selectedItemId}`,
      ),
    enabled: Boolean(tenantId && restaurantId && selectedItemId),
  });

  const createCategoryMutation = useMutation({
    mutationFn: () =>
      apiFetch<MenuCategoryDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/categories`,
        {
          method: 'POST',
          body: JSON.stringify({
            name: categoryName,
            sortOrder: (categoriesQuery.data?.length ?? 0) + 1,
          }),
        },
      ),
    onSuccess: (created) => {
      setCategoryName('');
      setItemCategoryId(created.id);
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'categories'] });
    },
    onError: (err) => setActionError(err.message),
  });

  const createItemMutation = useMutation({
    mutationFn: () =>
      apiFetch<MenuItemDetailDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/items`,
        {
          method: 'POST',
          body: JSON.stringify({
            menuCategoryId: itemCategoryId,
            name: itemName,
            basePrice: Number(itemPrice),
            description: itemDescription || null,
            allergenInfo: itemAllergens || null,
            isVegetarian,
          }),
        },
      ),
    onSuccess: (created) => {
      setItemName('');
      setItemDescription('');
      setItemAllergens('');
      setSelectedItemId(created.id);
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'items'] });
    },
    onError: (err) => setActionError(err.message),
  });

  const deactivateItemMutation = useMutation({
    mutationFn: (itemId: string) =>
      apiFetch<void>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/items/${itemId}`,
        { method: 'DELETE' },
      ),
    onSuccess: () => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'items'] });
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'item'] });
    },
    onError: (err) => setActionError(err.message),
  });

  const uploadImageMutation = useMutation({
    mutationFn: ({ itemId, file }: { itemId: string; file: File }) => {
      const formData = new FormData();
      formData.append('file', file);
      return apiFetch<MenuItemDetailDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/items/${itemId}/image`,
        {
          method: 'POST',
          body: formData,
        },
      );
    },
    onSuccess: () => {
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'items'] });
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'item', selectedItemId] });
    },
    onError: (err) => setActionError(err.message),
  });

  const addVariantMutation = useMutation({
    mutationFn: () =>
      apiFetch(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/items/${selectedItemId}/variants`,
        {
          method: 'POST',
          body: JSON.stringify({ name: variantName, price: Number(variantPrice) }),
        },
      ),
    onSuccess: () => {
      setVariantName('');
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'item', selectedItemId] });
    },
    onError: (err) => setActionError(err.message),
  });

  const addGroupMutation = useMutation({
    mutationFn: () =>
      apiFetch(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/items/${selectedItemId}/modifier-groups`,
        {
          method: 'POST',
          body: JSON.stringify({
            name: groupName,
            isRequired: false,
            minSelections: 0,
            maxSelections: 3,
          }),
        },
      ),
    onSuccess: () => {
      setGroupName('');
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'item', selectedItemId] });
    },
    onError: (err) => setActionError(err.message),
  });

  const addModifierMutation = useMutation({
    mutationFn: () =>
      apiFetch(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/modifier-groups/${selectedGroupId}/modifiers`,
        {
          method: 'POST',
          body: JSON.stringify({ name: modifierName, priceDelta: Number(modifierDelta) }),
        },
      ),
    onSuccess: () => {
      setModifierName('');
      setActionError(null);
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu', 'item', selectedItemId] });
    },
    onError: (err) => setActionError(err.message),
  });

  return (
    <section aria-labelledby="menu-mgmt-heading">
      <div className="card">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
          <div>
            <h1 id="menu-mgmt-heading" style={{ margin: 0, fontSize: '1.35rem' }}>
              Menu Catalog Management
            </h1>
            <p style={{ margin: '0.25rem 0 0', color: 'var(--color-text-muted)' }}>
              Restaurant ID: <code>{restaurantId}</code>
            </p>
          </div>
          <Link to="/dashboard" className="btn" style={{ textDecoration: 'none' }}>
            Back to Workspace
          </Link>
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginTop: 12 }}>
          <button
            type="button"
            className="btn"
            style={{
              background: activeTab === 'catalog' ? 'var(--color-primary)' : '#e4e4e7',
              color: activeTab === 'catalog' ? '#ffffff' : '#18181b',
            }}
            onClick={() => setActiveTab('catalog')}
          >
            Menu Catalog
          </button>
          <button
            type="button"
            className="btn"
            style={{
              background: activeTab === 'import' ? 'var(--color-primary)' : '#e4e4e7',
              color: activeTab === 'import' ? '#ffffff' : '#18181b',
            }}
            onClick={() => setActiveTab('import')}
          >
            Import Menu
          </button>
          <button
            type="button"
            className="btn"
            style={{
              background: activeTab === 'brochure' ? 'var(--color-primary)' : '#e4e4e7',
              color: activeTab === 'brochure' ? '#ffffff' : '#18181b',
            }}
            onClick={() => setActiveTab('brochure')}
          >
            Menu Brochure
          </button>
        </div>
      </div>

      {activeTab === 'import' ? (
        <MenuImportPanel tenantId={tenantId} restaurantId={restaurantId} canEdit={canEdit} />
      ) : activeTab === 'brochure' ? (
        <MenuBrochureBuilder tenantId={tenantId} restaurantId={restaurantId} canEdit={canEdit} />
      ) : (
        <>
      {actionError ? (
        <div className="card" role="alert">
          <span className="badge badge-error">Error</span>
          <p style={{ margin: '0.5rem 0 0' }}>{actionError}</p>
        </div>
      ) : null}

      {canEdit ? (
        <div className="meta-grid" style={{ marginTop: 0, marginBottom: '1rem' }}>
          <form
            className="card"
            onSubmit={(e) => {
              e.preventDefault();
              if (categoryName.trim()) createCategoryMutation.mutate();
            }}
          >
            <h2 style={{ marginTop: 0, fontSize: '1.05rem' }}>Add Category</h2>
            <div style={{ display: 'flex', gap: 8 }}>
              <input
                aria-label="Category name"
                placeholder="e.g. Starters"
                value={categoryName}
                onChange={(e) => setCategoryName(e.target.value)}
                style={inputStyle}
              />
              <button type="submit" className="btn" disabled={createCategoryMutation.isPending}>
                Add
              </button>
            </div>
          </form>

          <form
            className="card"
            onSubmit={(e) => {
              e.preventDefault();
              if (itemName.trim() && itemCategoryId) createItemMutation.mutate();
            }}
          >
            <h2 style={{ marginTop: 0, fontSize: '1.05rem' }}>Add Menu Item</h2>
            <div style={{ display: 'grid', gap: 8 }}>
              <select
                aria-label="Item category"
                value={itemCategoryId}
                onChange={(e) => setItemCategoryId(e.target.value)}
                style={inputStyle}
              >
                <option value="">Select category...</option>
                {categoriesQuery.data?.map((cat) => (
                  <option key={cat.id} value={cat.id}>
                    {cat.name}
                  </option>
                ))}
              </select>
              <div style={{ display: 'flex', gap: 8 }}>
                <input
                  aria-label="Item name"
                  placeholder="e.g. Margherita Pizza"
                  value={itemName}
                  onChange={(e) => setItemName(e.target.value)}
                  style={inputStyle}
                />
                <input
                  aria-label="Base price"
                  type="number"
                  step="0.01"
                  min="0"
                  value={itemPrice}
                  onChange={(e) => setItemPrice(e.target.value)}
                  style={{ ...inputStyle, maxWidth: 110 }}
                />
              </div>
              <input
                aria-label="Description"
                placeholder="Description (optional)"
                value={itemDescription}
                onChange={(e) => setItemDescription(e.target.value)}
                style={inputStyle}
              />
              <input
                aria-label="Allergens"
                placeholder="Allergens (e.g. Dairy, Gluten)"
                value={itemAllergens}
                onChange={(e) => setItemAllergens(e.target.value)}
                style={inputStyle}
              />
              <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: '0.9rem' }}>
                <input
                  type="checkbox"
                  checked={isVegetarian}
                  onChange={(e) => setIsVegetarian(e.target.checked)}
                />
                Vegetarian
              </label>
              <button
                type="submit"
                className="btn"
                disabled={!itemCategoryId || createItemMutation.isPending}
              >
                Create Item
              </button>
            </div>
          </form>
        </div>
      ) : null}

      <div className="card">
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 12 }}>
          <input
            aria-label="Search menu items"
            placeholder="Search menu items..."
            value={searchInput}
            onChange={(e) => setSearchInput(e.target.value)}
            style={{ ...inputStyle, flex: 1, minWidth: 180 }}
          />
          <select
            aria-label="Filter by category"
            value={filterCategoryId}
            onChange={(e) => setFilterCategoryId(e.target.value)}
            style={{ ...inputStyle, maxWidth: 220 }}
          >
            <option value="">All Categories</option>
            {categoriesQuery.data?.map((cat) => (
              <option key={cat.id} value={cat.id}>
                {cat.name}
              </option>
            ))}
          </select>
        </div>

        {itemsQuery.isLoading ? (
          <LoadingState title="Loading menu items..." />
        ) : itemsQuery.isError ? (
          <ErrorState
            title="Failed to load menu"
            description={itemsQuery.error.message}
            onRetry={() => void itemsQuery.refetch()}
          />
        ) : !itemsQuery.data || itemsQuery.data.items.length === 0 ? (
          <EmptyState title="No menu items yet" description="Create a category and add items above." />
        ) : (
          <div className="meta-grid" style={{ marginTop: 0 }}>
            {itemsQuery.data.items.map((item) => (
              <div className="meta-item" key={item.id}>
                <div className="meta-label">{item.categoryName}</div>
                <div className="meta-value">{item.name}</div>
                <div style={{ fontSize: '0.9rem', marginTop: 4 }}>
                  Base: {item.basePrice.toFixed(2)}{' '}
                  {item.isVegetarian ? <span className="badge badge-success">Veg</span> : null}
                </div>
                {item.allergenInfo ? (
                  <div style={{ fontSize: '0.8rem', color: 'var(--color-text-muted)', marginTop: 4 }}>
                    Allergens: {item.allergenInfo}
                  </div>
                ) : null}
                <div style={{ display: 'flex', gap: 8, marginTop: 10 }}>
                  <button
                    type="button"
                    className="btn"
                    style={{ padding: '0.35rem 0.65rem', fontSize: '0.8rem' }}
                    onClick={() => setSelectedItemId(item.id)}
                  >
                    Customize / Image
                  </button>
                  {canEdit && item.isActive ? (
                    <button
                      type="button"
                      className="btn"
                      style={{ padding: '0.35rem 0.65rem', fontSize: '0.8rem', background: '#991b1b' }}
                      onClick={() => {
                        if (window.confirm(`Deactivate ${item.name}?`)) {
                          deactivateItemMutation.mutate(item.id);
                        }
                      }}
                    >
                      Deactivate
                    </button>
                  ) : null}
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      {selectedItemId && itemDetailQuery.data ? (
        <div className="card">
          <h2 style={{ marginTop: 0 }}>{itemDetailQuery.data.name} — Details & Modifiers</h2>
          {itemDetailQuery.data.imageUrl ? (
            <img
              src={resolveAssetUrl(itemDetailQuery.data.imageUrl)}
              alt={itemDetailQuery.data.name}
              style={{ maxWidth: 220, borderRadius: 8, marginBottom: 12 }}
            />
          ) : null}

          {canEdit ? (
            <div style={{ marginBottom: 16 }}>
              <label style={{ display: 'block', fontWeight: 600, marginBottom: 4 }}>
                Upload Item Image (JPG/PNG/WebP)
              </label>
              <input
                type="file"
                accept="image/jpeg,image/png,image/webp"
                onChange={(e) => {
                  const file = e.target.files?.[0];
                  if (file) {
                    uploadImageMutation.mutate({ itemId: selectedItemId, file });
                  }
                }}
              />
            </div>
          ) : null}

          <div className="meta-grid">
            <div className="meta-item">
              <div className="meta-label">Variants ({itemDetailQuery.data.variants.length})</div>
              {itemDetailQuery.data.variants.map((v) => (
                <div key={v.id} style={{ fontSize: '0.9rem', marginTop: 4 }}>
                  {v.name}: {v.price.toFixed(2)}
                </div>
              ))}
              {canEdit ? (
                <form
                  style={{ display: 'flex', gap: 6, marginTop: 8 }}
                  onSubmit={(e) => {
                    e.preventDefault();
                    if (variantName.trim()) addVariantMutation.mutate();
                  }}
                >
                  <input
                    placeholder="Variant (e.g. Large)"
                    value={variantName}
                    onChange={(e) => setVariantName(e.target.value)}
                    style={inputStyle}
                  />
                  <input
                    type="number"
                    step="0.01"
                    value={variantPrice}
                    onChange={(e) => setVariantPrice(e.target.value)}
                    style={{ ...inputStyle, maxWidth: 85 }}
                  />
                  <button type="submit" className="btn">
                    Add
                  </button>
                </form>
              ) : null}
            </div>

            <div className="meta-item">
              <div className="meta-label">
                Modifier Groups ({itemDetailQuery.data.modifierGroups.length})
              </div>
              {itemDetailQuery.data.modifierGroups.map((g) => (
                <div key={g.id} style={{ marginTop: 8, fontSize: '0.9rem' }}>
                  <strong>{g.name}</strong> ({g.modifiers.map((m) => `${m.name} +${m.priceDelta.toFixed(2)}`).join(', ') || 'No options'})
                </div>
              ))}
              {canEdit ? (
                <div style={{ display: 'grid', gap: 8, marginTop: 8 }}>
                  <form
                    style={{ display: 'flex', gap: 6 }}
                    onSubmit={(e) => {
                      e.preventDefault();
                      if (groupName.trim()) addGroupMutation.mutate();
                    }}
                  >
                    <input
                      placeholder="New Group (e.g. Toppings)"
                      value={groupName}
                      onChange={(e) => setGroupName(e.target.value)}
                      style={inputStyle}
                    />
                    <button type="submit" className="btn">
                      Add Group
                    </button>
                  </form>
                  {itemDetailQuery.data.modifierGroups.length > 0 ? (
                    <form
                      style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}
                      onSubmit={(e) => {
                        e.preventDefault();
                        if (selectedGroupId && modifierName.trim()) addModifierMutation.mutate();
                      }}
                    >
                      <select
                        value={selectedGroupId}
                        onChange={(e) => setSelectedGroupId(e.target.value)}
                        style={inputStyle}
                      >
                        <option value="">Select group...</option>
                        {itemDetailQuery.data.modifierGroups.map((g) => (
                          <option key={g.id} value={g.id}>
                            {g.name}
                          </option>
                        ))}
                      </select>
                      <input
                        placeholder="Option (e.g. Extra Cheese)"
                        value={modifierName}
                        onChange={(e) => setModifierName(e.target.value)}
                        style={inputStyle}
                      />
                      <input
                        type="number"
                        step="0.01"
                        value={modifierDelta}
                        onChange={(e) => setModifierDelta(e.target.value)}
                        style={{ ...inputStyle, maxWidth: 85 }}
                      />
                      <button type="submit" className="btn">
                        Add Option
                      </button>
                    </form>
                  ) : null}
                </div>
              ) : null}
            </div>
          </div>
        </div>
      ) : null}
        </>
      )}
    </section>
  );
}

const inputStyle: React.CSSProperties = {
  width: '100%',
  padding: '0.45rem 0.6rem',
  borderRadius: 6,
  border: '1px solid var(--color-border)',
  fontSize: '0.9rem',
};
