using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tables;

public sealed class DiningArea : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    private DiningArea()
    {
    }

    public DiningArea(Guid tenantId, Guid restaurantBranchId, string name, int sortOrder = 0)
    {
        if (tenantId == Guid.Empty || restaurantBranchId == Guid.Empty)
        {
            throw new DomainException("invalid_area_scope", "TenantId and RestaurantBranchId are required.");
        }

        TenantId = tenantId;
        RestaurantBranchId = restaurantBranchId;
        Update(name, sortOrder, true);
    }

    public void Update(string name, int sortOrder, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_area_name", "Dining area name is required.");
        }

        Name = name.Trim();
        SortOrder = sortOrder;
        IsActive = isActive;
    }
}
