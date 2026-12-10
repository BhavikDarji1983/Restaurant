using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Menu;

public sealed class MenuItemModifierGroup : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid MenuItemId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public bool IsRequired { get; private set; }
    public int MinSelections { get; private set; }
    public int MaxSelections { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    private MenuItemModifierGroup()
    {
    }

    public MenuItemModifierGroup(
        Guid tenantId,
        Guid menuItemId,
        string name,
        bool isRequired,
        int minSelections,
        int maxSelections,
        int sortOrder = 0)
    {
        if (tenantId == Guid.Empty || menuItemId == Guid.Empty)
        {
            throw new DomainException("invalid_modifier_group_scope", "TenantId and MenuItemId are required.");
        }

        TenantId = tenantId;
        MenuItemId = menuItemId;
        Update(name, isRequired, minSelections, maxSelections, sortOrder, true);
    }

    public void Update(
        string name,
        bool isRequired,
        int minSelections,
        int maxSelections,
        int sortOrder,
        bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_modifier_group_name", "Modifier group name is required.");
        }

        if (minSelections < 0 || maxSelections < 1 || minSelections > maxSelections)
        {
            throw new DomainException(
                "invalid_selection_bounds",
                "Modifier group selection bounds must satisfy 0 <= MinSelections <= MaxSelections and MaxSelections >= 1.");
        }

        if (isRequired && minSelections < 1)
        {
            throw new DomainException(
                "invalid_required_min_selections",
                "Required modifier groups must have MinSelections >= 1.");
        }

        Name = name.Trim();
        IsRequired = isRequired;
        MinSelections = minSelections;
        MaxSelections = maxSelections;
        SortOrder = sortOrder;
        IsActive = isActive;
    }
}
