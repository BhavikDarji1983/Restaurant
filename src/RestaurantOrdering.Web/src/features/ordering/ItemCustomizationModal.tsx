import { useState } from 'react';
import type { PublicMenuItemDto } from '../../shared/types/api';

interface Props {
  item: PublicMenuItemDto;
  currencyCode: string;
  onClose: () => void;
  onConfirm: (selection: {
    menuItemId: string;
    variantId: string | null;
    modifierIds: string[];
    quantity: number;
    specialInstructions: string | null;
    displayName: string;
  }) => void;
}

export function ItemCustomizationModal({ item, currencyCode, onClose, onConfirm }: Props) {
  const defaultVariant = item.variants.find((v) => v.isDefault) ?? item.variants[0] ?? null;
  const [selectedVariantId, setSelectedVariantId] = useState<string | null>(
    defaultVariant ? defaultVariant.id : null,
  );

  const initialModifiers = item.modifierGroups.flatMap((g) =>
    g.modifiers.filter((m) => m.isDefault).map((m) => m.id),
  );
  const [selectedModifierIds, setSelectedModifierIds] = useState<string[]>(initialModifiers);
  const [quantity, setQuantity] = useState(1);
  const [notes, setNotes] = useState('');
  const [validationError, setValidationError] = useState<string | null>(null);

  const toggleModifier = (groupId: string, modifierId: string, maxSelections: number) => {
    setValidationError(null);
    setSelectedModifierIds((prev) => {
      if (prev.includes(modifierId)) {
        return prev.filter((id) => id !== modifierId);
      }

      const group = item.modifierGroups.find((g) => g.id === groupId);
      if (!group) {
        return prev;
      }

      const groupModIds = new Set(group.modifiers.map((m) => m.id));
      const selectedInGroup = prev.filter((id) => groupModIds.has(id));

      if (maxSelections === 1) {
        return [...prev.filter((id) => !groupModIds.has(id)), modifierId];
      }

      if (selectedInGroup.length >= maxSelections) {
        setValidationError(`You can select at most ${maxSelections} options for ${group.name}.`);
        return prev;
      }

      return [...prev, modifierId];
    });
  };

  const handleAdd = () => {
    for (const group of item.modifierGroups) {
      const groupModIds = new Set(group.modifiers.map((m) => m.id));
      const count = selectedModifierIds.filter((id) => groupModIds.has(id)).length;
      const requiredMin = group.isRequired ? Math.max(1, group.minSelections) : group.minSelections;
      if (count < requiredMin) {
        setValidationError(`Please select at least ${requiredMin} option(s) for ${group.name}.`);
        return;
      }
    }

    onConfirm({
      menuItemId: item.id,
      variantId: selectedVariantId,
      modifierIds: selectedModifierIds,
      quantity,
      specialInstructions: notes.trim() ? notes.trim() : null,
      displayName: item.name,
    });
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-labelledby="customize-title"
      style={{
        position: 'fixed',
        inset: 0,
        background: 'rgba(24, 24, 27, 0.5)',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        padding: 16,
        zIndex: 50,
      }}
    >
      <div className="card" style={{ maxWidth: 520, width: '100%', maxHeight: '90vh', overflowY: 'auto' }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
          <h2 id="customize-title" style={{ margin: 0, fontSize: '1.2rem' }}>
            {item.name}
          </h2>
          <button
            type="button"
            className="btn"
            style={{ background: '#52525b', padding: '0.3rem 0.65rem' }}
            onClick={onClose}
          >
            Close
          </button>
        </div>

        {item.description ? (
          <p style={{ color: 'var(--color-text-muted)', marginTop: 6 }}>{item.description}</p>
        ) : null}

        {item.variants.length > 0 ? (
          <fieldset style={{ border: '1px solid var(--color-border)', borderRadius: 8, padding: 10, marginTop: 12 }}>
            <legend style={{ fontWeight: 600, fontSize: '0.9rem' }}>Choose Size / Variant</legend>
            {item.variants.map((variant) => (
              <label key={variant.id} style={{ display: 'flex', justifyContent: 'space-between', padding: '4px 0' }}>
                <span>
                  <input
                    type="radio"
                    name="variant"
                    checked={selectedVariantId === variant.id}
                    onChange={() => setSelectedVariantId(variant.id)}
                    style={{ marginRight: 8 }}
                  />
                  {variant.name}
                </span>
                <span>
                  {currencyCode} {variant.price.toFixed(2)}
                </span>
              </label>
            ))}
          </fieldset>
        ) : null}

        {item.modifierGroups.map((group) => (
          <fieldset
            key={group.id}
            style={{ border: '1px solid var(--color-border)', borderRadius: 8, padding: 10, marginTop: 12 }}
          >
            <legend style={{ fontWeight: 600, fontSize: '0.9rem' }}>
              {group.name} {group.isRequired ? '(Required)' : `(Up to ${group.maxSelections})`}
            </legend>
            {group.modifiers.map((mod) => (
              <label key={mod.id} style={{ display: 'flex', justifyContent: 'space-between', padding: '4px 0' }}>
                <span>
                  <input
                    type="checkbox"
                    checked={selectedModifierIds.includes(mod.id)}
                    onChange={() => toggleModifier(group.id, mod.id, group.maxSelections)}
                    style={{ marginRight: 8 }}
                  />
                  {mod.name}
                </span>
                <span>
                  +{currencyCode} {mod.priceDelta.toFixed(2)}
                </span>
              </label>
            ))}
          </fieldset>
        ))}

        <div style={{ marginTop: 12 }}>
          <label htmlFor="special-notes" style={{ display: 'block', fontWeight: 600, fontSize: '0.9rem', marginBottom: 4 }}>
            Special Instructions
          </label>
          <textarea
            id="special-notes"
            rows={2}
            maxLength={250}
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
            placeholder="Allergies, spice preference, etc."
            style={{ width: '100%', padding: 8, borderRadius: 6, border: '1px solid var(--color-border)' }}
          />
        </div>

        {validationError ? (
          <p role="alert" style={{ color: 'var(--color-error-text)', marginTop: 8 }}>
            {validationError}
          </p>
        ) : null}

        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginTop: 14, gap: 12 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
            <button
              type="button"
              className="btn"
              style={{ padding: '0.35rem 0.75rem' }}
              onClick={() => setQuantity((q) => Math.max(1, q - 1))}
            >
              -
            </button>
            <span style={{ fontWeight: 700 }}>{quantity}</span>
            <button
              type="button"
              className="btn"
              style={{ padding: '0.35rem 0.75rem' }}
              onClick={() => setQuantity((q) => Math.min(50, q + 1))}
            >
              +
            </button>
          </div>
          <button type="button" className="btn" onClick={handleAdd}>
            Add to Cart
          </button>
        </div>
      </div>
    </div>
  );
}
