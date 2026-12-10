using RestaurantOrdering.Application.Features.Tenants;

namespace RestaurantOrdering.Application.Features.Restaurants;

public sealed record RestaurantDto(
    Guid Id,
    Guid TenantId,
    string Name,
    string Slug,
    bool IsActive);

public sealed record CreateRestaurantRequest(string Name, string Slug);

public sealed record RestaurantSettingsDto(
    Guid RestaurantId,
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal ServiceChargePercent,
    bool AllowGuestCancellationBeforeConfirm,
    int QrSessionExpiryMinutes);

public sealed record UpdateRestaurantSettingsRequest(
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal ServiceChargePercent,
    bool AllowGuestCancellationBeforeConfirm,
    int QrSessionExpiryMinutes);

public sealed record CreateBranchRequest(string Name, string Code, string TimeZoneId);

public sealed record UpdateBranchRequest(string Name, string Code, string TimeZoneId, bool IsActive);

public interface IRestaurantManagementService
{
    Task<IReadOnlyList<RestaurantDto>> GetRestaurantsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<RestaurantDto> CreateRestaurantAsync(Guid tenantId, CreateRestaurantRequest request, CancellationToken cancellationToken);
    Task<RestaurantSettingsDto> GetSettingsAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken);
    Task<RestaurantSettingsDto> UpdateSettingsAsync(Guid tenantId, Guid restaurantId, UpdateRestaurantSettingsRequest request, CancellationToken cancellationToken);
    Task<BranchSummaryDto> CreateBranchAsync(Guid tenantId, Guid restaurantId, CreateBranchRequest request, CancellationToken cancellationToken);
    Task<BranchSummaryDto> UpdateBranchAsync(Guid tenantId, Guid branchId, UpdateBranchRequest request, CancellationToken cancellationToken);
}
