using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Menu;

public sealed class MenuItemModifier : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid ModifierGroupId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal PriceDelta { get; private set; }
    public bool IsDefault { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    private MenuItemModifier()
    {
    }

    public MenuItemModifier(
        Guid tenantId,
        Guid modifierGroupId,
        string name,
        decimal priceDelta,
        bool isDefault = false,
        int sortOrder = 0)
    {
        if (tenantId == Guid.Empty || modifierGroupId == Guid.Empty)
        {
            throw new DomainException("invalid_modifier_scope", "TenantId and ModifierGroupId are required.");
        }

        TenantId = tenantId;
        ModifierGroupId = modifierGroupId;
        Update(name, priceDelta, isDefault, sortOrder, true);
    }

    public void Update(string name, decimal priceDelta, bool isDefault, int sortOrder, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_modifier_name", "Modifier name is required.");
        }

        if (priceDelta < 0m)
        {
            throw new DomainException("invalid_price_delta", "Modifier price delta cannot be negative.");
        }

        Name = name.Trim();
        PriceDelta = decimal.Round(priceDelta, 2, MidpointRounding.AwayFromZero);
        IsDefault = isDefault;
        SortOrder = sortOrder;
        IsActive = isActive;
    }
}
