using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Menu;

public sealed class MenuCategory : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    private MenuCategory()
    {
    }

    public MenuCategory(
        Guid tenantId,
        Guid restaurantId,
        string name,
        string? description = null,
        int sortOrder = 0)
    {
        if (tenantId == Guid.Empty || restaurantId == Guid.Empty)
        {
            throw new DomainException("invalid_menu_scope", "TenantId and RestaurantId are required.");
        }

        TenantId = tenantId;
        RestaurantId = restaurantId;
        Update(name, description, sortOrder, true);
    }

    public void Update(string name, string? description, int sortOrder, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_category_name", "Category name is required.");
        }

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = sortOrder;
        IsActive = isActive;
    }
}
