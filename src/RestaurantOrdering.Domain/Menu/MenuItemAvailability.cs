using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Menu;

public sealed class MenuItemAvailability : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid MenuItemId { get; private set; }
    public bool IsAvailable { get; private set; } = true;
    public int? DailyStockLimit { get; private set; }
    public decimal? BranchPriceOverride { get; private set; }
    public string? UnavailableReason { get; private set; }

    private MenuItemAvailability()
    {
    }

    public MenuItemAvailability(
        Guid tenantId,
        Guid restaurantBranchId,
        Guid menuItemId,
        bool isAvailable = true,
        int? dailyStockLimit = null,
        decimal? branchPriceOverride = null,
        string? unavailableReason = null)
    {
        if (tenantId == Guid.Empty || restaurantBranchId == Guid.Empty || menuItemId == Guid.Empty)
        {
            throw new DomainException("invalid_availability_scope", "TenantId, BranchId, and MenuItemId are required.");
        }

        TenantId = tenantId;
        RestaurantBranchId = restaurantBranchId;
        MenuItemId = menuItemId;
        Update(isAvailable, dailyStockLimit, branchPriceOverride, unavailableReason);
    }

    public void Update(
        bool isAvailable,
        int? dailyStockLimit,
        decimal? branchPriceOverride,
        string? unavailableReason)
    {
        if (dailyStockLimit.HasValue && dailyStockLimit.Value < 0)
        {
            throw new DomainException("invalid_stock_limit", "DailyStockLimit cannot be negative.");
        }

        if (branchPriceOverride.HasValue && branchPriceOverride.Value < 0m)
        {
            throw new DomainException("invalid_price_override", "BranchPriceOverride cannot be negative.");
        }

        IsAvailable = isAvailable;
        DailyStockLimit = dailyStockLimit;
        BranchPriceOverride = branchPriceOverride.HasValue
            ? decimal.Round(branchPriceOverride.Value, 2, MidpointRounding.AwayFromZero)
            : null;
        UnavailableReason = string.IsNullOrWhiteSpace(unavailableReason) ? null : unavailableReason.Trim();
    }

    public void DecrementStock(int quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainException("invalid_quantity", "Quantity must be positive.");
        }

        if (!DailyStockLimit.HasValue)
        {
            return;
        }

        if (DailyStockLimit.Value < quantity)
        {
            throw new DomainException(
                "insufficient_stock",
                $"Only {DailyStockLimit.Value} remaining in branch stock.");
        }

        DailyStockLimit -= quantity;
    }
}
