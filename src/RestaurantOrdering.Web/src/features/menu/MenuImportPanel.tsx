import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { apiFetch } from '../../shared/api/client';
import type {
  ConfirmMenuImportResultDto,
  MenuImportPreviewResponseDto,
} from '../../shared/types/api';

const ACCEPTED_EXTENSIONS = ['.xlsx', '.xls', '.csv', '.pdf', '.jpg', '.jpeg', '.png', '.webp'];
const MAX_BYTES = 10 * 1024 * 1024;

interface EditableRow {
  localId: string;
  categoryName: string;
  itemName: string;
  description: string;
  price: string;
  sku: string;
  isVegetarian: boolean;
  isVegan: boolean;
  isGlutenFree: boolean;
  isSpicy: boolean;
  allergenInfo: string;
  isAvailable: boolean;
  isDuplicate: boolean;
  sourceErrors: string[];
}

interface MenuImportPanelProps {
  tenantId: string;
  restaurantId: string;
  canEdit: boolean;
}

export function MenuImportPanel({ tenantId, restaurantId, canEdit }: MenuImportPanelProps) {
  const queryClient = useQueryClient();
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [previewMeta, setPreviewMeta] = useState<Omit<MenuImportPreviewResponseDto, 'rows'> | null>(null);
  const [rows, setRows] = useState<EditableRow[]>([]);
  const [duplicateStrategy, setDuplicateStrategy] = useState<'skip' | 'update' | 'create'>('skip');
  const [autoCreateCategories, setAutoCreateCategories] = useState(true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [confirmResult, setConfirmResult] = useState<ConfirmMenuImportResultDto | null>(null);

  const previewMutation = useMutation({
    mutationFn: (file: File) => {
      const formData = new FormData();
      formData.append('file', file);
      return apiFetch<MenuImportPreviewResponseDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/import/preview`,
        {
          method: 'POST',
          body: formData,
        },
      );
    },
    onSuccess: (data) => {
      setErrorMessage(null);
      setConfirmResult(null);
      setPreviewMeta({
        fileName: data.fileName,
        sourceType: data.sourceType,
        extractorUsed: data.extractorUsed,
        requiresManualReview: data.requiresManualReview,
        warnings: data.warnings,
      });
      setRows(
        data.rows.map((row, idx) => ({
          localId: `${row.rowNumber}-${idx}-${Date.now()}`,
          categoryName: row.categoryName,
          itemName: row.itemName,
          description: row.description ?? '',
          price: row.price !== null && row.price !== undefined ? String(row.price) : '',
          sku: row.sku ?? '',
          isVegetarian: row.isVegetarian,
          isVegan: row.isVegan,
          isGlutenFree: row.isGlutenFree,
          isSpicy: row.isSpicy,
          allergenInfo: row.allergenInfo ?? '',
          isAvailable: row.isAvailable,
          isDuplicate: row.isDuplicate,
          sourceErrors: row.validationErrors,
        })),
      );
    },
    onError: (err) => {
      setErrorMessage(err.message);
    },
  });

  const confirmMutation = useMutation({
    mutationFn: () =>
      apiFetch<ConfirmMenuImportResultDto>(
        `/api/v1/tenants/${tenantId}/restaurants/${restaurantId}/menu/import/confirm`,
        {
          method: 'POST',
          body: JSON.stringify({
            duplicateStrategy,
            autoCreateCategories,
            items: rows.map((row) => ({
              categoryName: row.categoryName.trim(),
              itemName: row.itemName.trim(),
              price: Number(row.price),
              description: row.description.trim() || null,
              sku: row.sku.trim() || null,
              isVegetarian: row.isVegetarian,
              isVegan: row.isVegan,
              isGlutenFree: row.isGlutenFree,
              isSpicy: row.isSpicy,
              allergenInfo: row.allergenInfo.trim() || null,
              isAvailable: row.isAvailable,
            })),
          }),
        },
      ),
    onSuccess: (result) => {
      setErrorMessage(null);
      setConfirmResult(result);
      void queryClient.invalidateQueries({ queryKey: ['restaurant', restaurantId, 'menu'] });
    },
    onError: (err) => {
      setErrorMessage(err.message);
    },
  });

  const validateAndPickFile = (file: File | null) => {
    setErrorMessage(null);
    setConfirmResult(null);
    if (!file) {
      setSelectedFile(null);
      return;
    }

    const lower = file.name.toLowerCase();
    const hasAllowedExt = ACCEPTED_EXTENSIONS.some((ext) => lower.endsWith(ext));
    if (!hasAllowedExt) {
      setSelectedFile(null);
      setErrorMessage(
        `Unsupported format for "${file.name}". Allowed formats: ${ACCEPTED_EXTENSIONS.join(', ')}.`,
      );
      return;
    }

    if (file.size <= 0 || file.size > MAX_BYTES) {
      setSelectedFile(null);
      setErrorMessage('File size must be between 1 byte and 10 MB.');
      return;
    }

    setSelectedFile(file);
  };

  const getRowErrors = (row: EditableRow): string[] => {
    const errors: string[] = [];
    if (!row.categoryName.trim()) errors.push('Category required');
    if (!row.itemName.trim()) errors.push('Name required');
    const parsedPrice = Number(row.price);
    if (row.price.trim() === '' || Number.isNaN(parsedPrice)) {
      errors.push('Valid price required');
    } else if (parsedPrice < 0) {
      errors.push('Price cannot be negative');
    }
    return errors;
  };

  const invalidCount = rows.filter((r) => getRowErrors(r).length > 0).length;

  const updateRow = <K extends keyof EditableRow>(id: string, key: K, value: EditableRow[K]) => {
    setRows((prev) => prev.map((r) => (r.localId === id ? { ...r, [key]: value } : r)));
  };

  const addBlankRow = () => {
    setRows((prev) => [
      ...prev,
      {
        localId: `manual-${Date.now()}-${Math.random()}`,
        categoryName: prev[prev.length - 1]?.categoryName || 'General',
        itemName: '',
        description: '',
        price: '',
        sku: '',
        isVegetarian: false,
        isVegan: false,
        isGlutenFree: false,
        isSpicy: false,
        allergenInfo: '',
        isAvailable: true,
        isDuplicate: false,
        sourceErrors: [],
      },
    ]);
  };

  return (
    <div style={{ display: 'grid', gap: '1rem' }}>
      <div className="card">
        <h2 style={{ marginTop: 0, fontSize: '1.15rem' }}>Import Menu from File</h2>
        <p style={{ margin: '0.25rem 0 0.9rem', color: 'var(--color-text-muted)', fontSize: '0.9rem' }}>
          Upload an Excel spreadsheet (<code>.xlsx</code>, <code>.xls</code>), CSV (<code>.csv</code>),
          PDF (<code>.pdf</code>), or menu photo (<code>.jpg</code>, <code>.jpeg</code>,{' '}
          <code>.png</code>, <code>.webp</code>) up to <strong>10 MB</strong>. Review and edit every
          extracted item before saving to your Menu Catalog.
        </p>

        {!canEdit ? (
          <div className="badge badge-warning">Only Tenant Owners can import menu items.</div>
        ) : (
          <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap', alignItems: 'center' }}>
            <input
              aria-label="Menu import file"
              type="file"
              accept=".xlsx,.xls,.csv,.pdf,.jpg,.jpeg,.png,.webp"
              onChange={(e) => validateAndPickFile(e.target.files?.[0] ?? null)}
              style={{ flex: 1, minWidth: 220 }}
            />
            <button
              type="button"
              className="btn"
              disabled={!selectedFile || previewMutation.isPending}
              onClick={() => selectedFile && previewMutation.mutate(selectedFile)}
            >
              {previewMutation.isPending ? 'Extracting Menu...' : 'Extract & Preview'}
            </button>
          </div>
        )}
      </div>

      {errorMessage ? (
        <div className="card" role="alert" style={{ background: 'var(--color-error-bg)', color: 'var(--color-error-text)' }}>
          <strong>Import Error:</strong> {errorMessage}
        </div>
      ) : null}

      {confirmResult ? (
        <div className="card" role="status" style={{ background: 'var(--color-success-bg)', color: 'var(--color-success-text)' }}>
          <strong>Import Completed:</strong> {confirmResult.categoriesCreated} categories created,{' '}
          {confirmResult.itemsCreated} items created, {confirmResult.itemsUpdated} updated,{' '}
          {confirmResult.itemsSkipped} skipped.
          {confirmResult.warnings.length > 0 ? (
            <ul style={{ margin: '0.5rem 0 0', paddingLeft: '1.25rem' }}>
              {confirmResult.warnings.map((w, idx) => (
                <li key={idx}>{w}</li>
              ))}
            </ul>
          ) : null}
        </div>
      ) : null}

      {previewMeta ? (
        <div className="card">
          <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8, marginBottom: 10 }}>
            <div>
              <strong>{previewMeta.fileName}</strong>{' '}
              <span className="badge badge-warning">
                {previewMeta.sourceType.toUpperCase()} · {previewMeta.extractorUsed}
              </span>
            </div>
            <button type="button" className="btn" style={{ background: '#52525b', fontSize: '0.85rem' }} onClick={addBlankRow}>
              + Add Row
            </button>
          </div>

          {previewMeta.warnings.length > 0 ? (
            <div
              role="status"
              style={{
                marginBottom: 12,
                padding: '0.65rem 0.85rem',
                borderRadius: 8,
                background: 'var(--color-warning-bg)',
                color: 'var(--color-warning-text)',
                fontSize: '0.875rem',
              }}
            >
              {previewMeta.warnings.map((w, idx) => (
                <div key={idx}>• {w}</div>
              ))}
            </div>
          ) : null}

          {rows.length === 0 ? (
            <p style={{ color: 'var(--color-text-muted)' }}>
              No rows extracted yet. You can add rows manually using <strong>+ Add Row</strong> or upload a different file.
            </p>
          ) : (
            <>
              <div style={{ overflowX: 'auto' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '0.85rem' }}>
                  <thead>
                    <tr style={{ borderBottom: '2px solid var(--color-border)', textAlign: 'left' }}>
                      <th style={thStyle}>Category</th>
                      <th style={thStyle}>Item Name</th>
                      <th style={thStyle}>Price</th>
                      <th style={thStyle}>Description</th>
                      <th style={thStyle}>Tags</th>
                      <th style={thStyle}>Avail.</th>
                      <th style={thStyle}>Status</th>
                      <th style={thStyle} />
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((row) => {
                      const errs = getRowErrors(row);
                      return (
                        <tr
                          key={row.localId}
                          style={{
                            borderBottom: '1px solid var(--color-border)',
                            background: errs.length > 0 ? '#fef2f2' : 'transparent',
                            verticalAlign: 'top',
                          }}
                        >
                          <td style={tdStyle}>
                            <input
                              value={row.categoryName}
                              onChange={(e) => updateRow(row.localId, 'categoryName', e.target.value)}
                              style={{ ...cellInputStyle, minWidth: 110 }}
                            />
                          </td>
                          <td style={tdStyle}>
                            <input
                              value={row.itemName}
                              onChange={(e) => updateRow(row.localId, 'itemName', e.target.value)}
                              style={{ ...cellInputStyle, minWidth: 140 }}
                            />
                          </td>
                          <td style={tdStyle}>
                            <input
                              type="number"
                              step="0.01"
                              min="0"
                              value={row.price}
                              onChange={(e) => updateRow(row.localId, 'price', e.target.value)}
                              style={{ ...cellInputStyle, width: 82 }}
                            />
                          </td>
                          <td style={tdStyle}>
                            <input
                              value={row.description}
                              onChange={(e) => updateRow(row.localId, 'description', e.target.value)}
                              style={{ ...cellInputStyle, minWidth: 160 }}
                            />
                          </td>
                          <td style={tdStyle}>
                            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', minWidth: 130 }}>
                              <label><input type="checkbox" checked={row.isVegetarian} onChange={(e) => updateRow(row.localId, 'isVegetarian', e.target.checked)} /> Veg</label>
                              <label><input type="checkbox" checked={row.isVegan} onChange={(e) => updateRow(row.localId, 'isVegan', e.target.checked)} /> Vegan</label>
                              <label><input type="checkbox" checked={row.isGlutenFree} onChange={(e) => updateRow(row.localId, 'isGlutenFree', e.target.checked)} /> GF</label>
                              <label><input type="checkbox" checked={row.isSpicy} onChange={(e) => updateRow(row.localId, 'isSpicy', e.target.checked)} /> Spicy</label>
                            </div>
                          </td>
                          <td style={tdStyle}>
                            <input
                              type="checkbox"
                              checked={row.isAvailable}
                              onChange={(e) => updateRow(row.localId, 'isAvailable', e.target.checked)}
                            />
                          </td>
                          <td style={tdStyle}>
                            <div style={{ display: 'grid', gap: 4 }}>
                              {errs.length > 0 ? (
                                <span className="badge badge-error">{errs.join(', ')}</span>
                              ) : row.isDuplicate ? (
                                <span className="badge badge-warning">Duplicate</span>
                              ) : (
                                <span className="badge badge-success">Ready</span>
                              )}
                            </div>
                          </td>
                          <td style={tdStyle}>
                            <button
                              type="button"
                              className="btn"
                              style={{ background: '#991b1b', padding: '0.25rem 0.55rem', fontSize: '0.78rem' }}
                              onClick={() => setRows((prev) => prev.filter((r) => r.localId !== row.localId))}
                            >
                              Remove
                            </button>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>

              <div
                style={{
                  display: 'flex',
                  gap: 16,
                  flexWrap: 'wrap',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  marginTop: 14,
                  paddingTop: 12,
                  borderTop: '1px solid var(--color-border)',
                }}
              >
                <div style={{ display: 'flex', gap: 14, flexWrap: 'wrap', alignItems: 'center', fontSize: '0.88rem' }}>
                  <label style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                    Duplicates:
                    <select
                      value={duplicateStrategy}
                      onChange={(e) => setDuplicateStrategy(e.target.value as 'skip' | 'update' | 'create')}
                      style={{ ...cellInputStyle, width: 'auto' }}
                    >
                      <option value="skip">Skip existing</option>
                      <option value="update">Update existing</option>
                      <option value="create">Create copy</option>
                    </select>
                  </label>
                  <label style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                    <input
                      type="checkbox"
                      checked={autoCreateCategories}
                      onChange={(e) => setAutoCreateCategories(e.target.checked)}
                    />
                    Auto-create missing categories
                  </label>
                </div>
                <button
                  type="button"
                  className="btn"
                  disabled={!canEdit || invalidCount > 0 || confirmMutation.isPending}
                  onClick={() => confirmMutation.mutate()}
                >
                  {confirmMutation.isPending
                    ? 'Saving to Catalog...'
                    : `Confirm & Import (${rows.length} items)`}
                </button>
              </div>
              {invalidCount > 0 ? (
                <p style={{ margin: '0.5rem 0 0', color: 'var(--color-error-text)', fontSize: '0.85rem' }}>
                  Fix {invalidCount} row(s) with missing or invalid required fields (or remove them) before importing.
                </p>
              ) : null}
            </>
          )}
        </div>
      ) : null}
    </div>
  );
}

const thStyle: React.CSSProperties = {
  padding: '0.5rem 0.4rem',
  whiteSpace: 'nowrap',
};

const tdStyle: React.CSSProperties = {
  padding: '0.45rem 0.4rem',
};

const cellInputStyle: React.CSSProperties = {
  padding: '0.35rem 0.45rem',
  borderRadius: 6,
  border: '1px solid var(--color-border)',
  fontSize: '0.84rem',
  width: '100%',
};
