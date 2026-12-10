using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tables;

public sealed class RestaurantTable : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid? DiningAreaId { get; private set; }
    public string TableNumber { get; private set; } = string.Empty;
    public int Capacity { get; private set; }
    public bool IsActive { get; private set; } = true;

    private RestaurantTable()
    {
    }

    public RestaurantTable(
        Guid tenantId,
        Guid restaurantBranchId,
        string tableNumber,
        int capacity,
        Guid? diningAreaId = null)
    {
        if (tenantId == Guid.Empty || restaurantBranchId == Guid.Empty)
        {
            throw new DomainException("invalid_table_scope", "TenantId and RestaurantBranchId are required.");
        }

        TenantId = tenantId;
        RestaurantBranchId = restaurantBranchId;
        Update(tableNumber, capacity, diningAreaId, true);
    }

    public void Update(string tableNumber, int capacity, Guid? diningAreaId, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(tableNumber))
        {
            throw new DomainException("invalid_table_number", "Table number is required.");
        }

        if (capacity < 1 || capacity > 50)
        {
            throw new DomainException("invalid_table_capacity", "Table capacity must be between 1 and 50.");
        }

        TableNumber = tableNumber.Trim();
        Capacity = capacity;
        DiningAreaId = diningAreaId;
        IsActive = isActive;
    }

    public void Deactivate() => IsActive = false;
}
