using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Menu;

public sealed class MenuItemVariant : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid MenuItemId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal Price { get; private set; }
    public bool IsDefault { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    private MenuItemVariant()
    {
    }

    public MenuItemVariant(
        Guid tenantId,
        Guid menuItemId,
        string name,
        decimal price,
        bool isDefault = false,
        int sortOrder = 0)
    {
        if (tenantId == Guid.Empty || menuItemId == Guid.Empty)
        {
            throw new DomainException("invalid_variant_scope", "TenantId and MenuItemId are required.");
        }

        TenantId = tenantId;
        MenuItemId = menuItemId;
        Update(name, price, isDefault, sortOrder, true);
    }

    public void Update(string name, decimal price, bool isDefault, int sortOrder, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_variant_name", "Variant name is required.");
        }

        if (price < 0m)
        {
            throw new DomainException("invalid_price", "Variant price cannot be negative.");
        }

        Name = name.Trim();
        Price = decimal.Round(price, 2, MidpointRounding.AwayFromZero);
        IsDefault = isDefault;
        SortOrder = sortOrder;
        IsActive = isActive;
    }

    public void Deactivate() => IsActive = false;
}
