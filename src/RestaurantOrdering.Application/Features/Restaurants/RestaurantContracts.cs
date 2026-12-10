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

public sealed record BranchOperatingHoursDto(
    DayOfWeek Day,
    bool IsClosed,
    string OpenTime,
    string CloseTime);

public sealed record UpdateBranchHoursRequest(IReadOnlyList<BranchOperatingHoursDto> Days);

public sealed record TenantBrandingDto(
    Guid TenantId,
    string TenantName,
    string Slug,
    string? BrandDisplayName,
    string? PrimaryColorHex,
    string? LogoUrl,
    string? SupportEmail,
    string? SupportPhone);

public sealed record UpdateTenantBrandingRequest(
    string? BrandDisplayName,
    string? PrimaryColorHex,
    string? SupportEmail,
    string? SupportPhone);

public interface IRestaurantManagementService
{
    Task<IReadOnlyList<RestaurantDto>> GetRestaurantsAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<RestaurantDto> CreateRestaurantAsync(Guid tenantId, CreateRestaurantRequest request, CancellationToken cancellationToken);
    Task<RestaurantSettingsDto> GetSettingsAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken);
    Task<RestaurantSettingsDto> UpdateSettingsAsync(Guid tenantId, Guid restaurantId, UpdateRestaurantSettingsRequest request, CancellationToken cancellationToken);
    Task<BranchSummaryDto> CreateBranchAsync(Guid tenantId, Guid restaurantId, CreateBranchRequest request, CancellationToken cancellationToken);
    Task<BranchSummaryDto> UpdateBranchAsync(Guid tenantId, Guid branchId, UpdateBranchRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<BranchOperatingHoursDto>> GetBranchHoursAsync(Guid tenantId, Guid branchId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BranchOperatingHoursDto>> UpdateBranchHoursAsync(Guid tenantId, Guid branchId, UpdateBranchHoursRequest request, CancellationToken cancellationToken);
    Task<TenantBrandingDto> GetBrandingAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<TenantBrandingDto> UpdateBrandingAsync(Guid tenantId, UpdateTenantBrandingRequest request, CancellationToken cancellationToken);
    Task<TenantBrandingDto> UploadBrandingLogoAsync(
        Guid tenantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken);
}
