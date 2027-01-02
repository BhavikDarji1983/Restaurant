using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Application.Features.Menu;

public sealed record BrochureSectionItemDto(
    Guid? MenuItemId,
    string Name,
    string? Description,
    decimal Price,
    string? ImageUrl,
    bool IsVegetarian,
    bool IsVegan,
    bool IsGlutenFree,
    bool IsSpicy,
    string? AllergenInfo,
    bool IsAvailable);

public sealed record BrochureSectionDto(
    string Id,
    string Title,
    string? Subtitle,
    Guid? MenuCategoryId,
    int SortOrder,
    IReadOnlyList<BrochureSectionItemDto> Items);

public sealed record MenuBrochureDto(
    Guid RestaurantId,
    string Title,
    string? Subtitle,
    string? FooterText,
    string ThemeKey,
    string? PrimaryColorHex,
    string? AccentColorHex,
    string LayoutStyle,
    bool ShowLogo,
    bool ShowPrices,
    bool ShowDescriptions,
    bool ShowDietaryBadges,
    bool ShowItemImages,
    bool UseUploadedAsset,
    string? UploadedAssetUrl,
    string? UploadedAssetContentType,
    string? UploadedAssetFileName,
    IReadOnlyList<BrochureSectionDto> Sections,
    bool IsPublished,
    DateTimeOffset? PublishedAtUtc,
    string QrDisplayMode,
    DateTimeOffset UpdatedAtUtc);

public sealed record PublicBrochureDto(
    string Title,
    string? Subtitle,
    string? FooterText,
    string ThemeKey,
    string? PrimaryColorHex,
    string? AccentColorHex,
    string LayoutStyle,
    bool ShowLogo,
    bool ShowPrices,
    bool ShowDescriptions,
    bool ShowDietaryBadges,
    bool ShowItemImages,
    bool UseUploadedAsset,
    string? UploadedAssetUrl,
    string? UploadedAssetContentType,
    string? UploadedAssetFileName,
    string CurrencyCode,
    string? BrandDisplayName,
    string? LogoUrl,
    string RestaurantName,
    string BranchName,
    string TableNumber,
    IReadOnlyList<BrochureSectionDto> Sections,
    DateTimeOffset? PublishedAtUtc);

public sealed record SaveMenuBrochureRequest(
    string Title,
    string? Subtitle,
    string? FooterText,
    string ThemeKey,
    string? PrimaryColorHex,
    string? AccentColorHex,
    string LayoutStyle,
    bool ShowLogo,
    bool ShowPrices,
    bool ShowDescriptions,
    bool ShowDietaryBadges,
    bool ShowItemImages,
    bool UseUploadedAsset,
    IReadOnlyList<BrochureSectionDto> Sections);

public sealed record UpdateQrDisplayModeRequest(string QrDisplayMode);

public interface IMenuBrochureService
{
    Task<MenuBrochureDto> GetBrochureAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken);
    Task<MenuBrochureDto> SaveDraftAsync(Guid tenantId, Guid restaurantId, SaveMenuBrochureRequest request, CancellationToken cancellationToken);
    Task<MenuBrochureDto> PublishAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken);
    Task<MenuBrochureDto> UploadAssetAsync(
        Guid tenantId,
        Guid restaurantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken);
    Task<MenuBrochureDto> DeleteAssetAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken);
    Task<MenuBrochureDto> UpdateQrDisplayModeAsync(
        Guid tenantId,
        Guid restaurantId,
        QrDisplayMode mode,
        CancellationToken cancellationToken);
    Task<PublicBrochureDto?> GetPublicBrochureAsync(string rawSessionToken, CancellationToken cancellationToken);
}
