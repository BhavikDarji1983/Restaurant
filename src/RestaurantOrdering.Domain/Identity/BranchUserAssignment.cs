using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Identity;

public sealed class BranchUserAssignment : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid UserId { get; private set; }
    public bool IsActive { get; private set; } = true;

    private BranchUserAssignment()
    {
    }

    public BranchUserAssignment(Guid tenantId, Guid restaurantBranchId, Guid userId)
    {
        if (tenantId == Guid.Empty || restaurantBranchId == Guid.Empty || userId == Guid.Empty)
        {
            throw new DomainException(
                "invalid_branch_assignment",
                "TenantId, RestaurantBranchId, and UserId are required.");
        }

        TenantId = tenantId;
        RestaurantBranchId = restaurantBranchId;
        UserId = userId;
        IsActive = true;
    }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
}
