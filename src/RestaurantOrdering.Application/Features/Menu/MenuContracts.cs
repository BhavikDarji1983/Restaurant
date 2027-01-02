using RestaurantOrdering.Application.Features.Tables;

namespace RestaurantOrdering.Application.Features.Menu;

public sealed record MenuCategoryDto(
    Guid Id,
    Guid TenantId,
    Guid RestaurantId,
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive);

public sealed record CreateMenuCategoryRequest(
    string Name,
    string? Description = null,
    int SortOrder = 0);

public sealed record UpdateMenuCategoryRequest(
    string Name,
    string? Description,
    int SortOrder,
    bool IsActive);

public sealed record MenuItemVariantDto(
    Guid Id,
    string Name,
    decimal Price,
    bool IsDefault,
    int SortOrder,
    bool IsActive);

public sealed record MenuItemModifierDto(
    Guid Id,
    string Name,
    decimal PriceDelta,
    bool IsDefault,
    int SortOrder,
    bool IsActive);

public sealed record MenuItemModifierGroupDto(
    Guid Id,
    string Name,
    bool IsRequired,
    int MinSelections,
    int MaxSelections,
    int SortOrder,
    bool IsActive,
    IReadOnlyList<MenuItemModifierDto> Modifiers);

public sealed record MenuItemSummaryDto(
    Guid Id,
    Guid TenantId,
    Guid RestaurantId,
    Guid MenuCategoryId,
    string CategoryName,
    string Name,
    string? Description,
    string? Sku,
    decimal BasePrice,
    string? ImageUrl,
    bool IsVegetarian,
    bool IsVegan,
    bool IsGlutenFree,
    bool IsSpicy,
    string? AllergenInfo,
    int SortOrder,
    bool IsActive);

public sealed record MenuItemDetailDto(
    Guid Id,
    Guid TenantId,
    Guid RestaurantId,
    Guid MenuCategoryId,
    string CategoryName,
    string Name,
    string? Description,
    string? Sku,
    decimal BasePrice,
    string? ImageUrl,
    bool IsVegetarian,
    bool IsVegan,
    bool IsGlutenFree,
    bool IsSpicy,
    string? AllergenInfo,
    int SortOrder,
    bool IsActive,
    IReadOnlyList<MenuItemVariantDto> Variants,
    IReadOnlyList<MenuItemModifierGroupDto> ModifierGroups);

public sealed record CreateMenuItemRequest(
    Guid MenuCategoryId,
    string Name,
    decimal BasePrice,
    string? Description = null,
    string? Sku = null,
    bool IsVegetarian = false,
    bool IsVegan = false,
    bool IsGlutenFree = false,
    bool IsSpicy = false,
    string? AllergenInfo = null,
    int SortOrder = 0);

public sealed record UpdateMenuItemRequest(
    Guid MenuCategoryId,
    string Name,
    decimal BasePrice,
    string? Description,
    string? Sku,
    bool IsVegetarian,
    bool IsVegan,
    bool IsGlutenFree,
    bool IsSpicy,
    string? AllergenInfo,
    int SortOrder,
    bool IsActive);

public sealed record CreateMenuItemVariantRequest(
    string Name,
    decimal Price,
    bool IsDefault = false,
    int SortOrder = 0);

public sealed record UpdateMenuItemVariantRequest(
    string Name,
    decimal Price,
    bool IsDefault,
    int SortOrder,
    bool IsActive);

public sealed record CreateModifierGroupRequest(
    string Name,
    bool IsRequired,
    int MinSelections,
    int MaxSelections,
    int SortOrder = 0);

public sealed record UpdateModifierGroupRequest(
    string Name,
    bool IsRequired,
    int MinSelections,
    int MaxSelections,
    int SortOrder,
    bool IsActive);

public sealed record CreateModifierRequest(
    string Name,
    decimal PriceDelta,
    bool IsDefault = false,
    int SortOrder = 0);

public sealed record UpdateModifierRequest(
    string Name,
    decimal PriceDelta,
    bool IsDefault,
    int SortOrder,
    bool IsActive);

public sealed record BranchMenuItemAvailabilityDto(
    Guid MenuItemId,
    string ItemName,
    string CategoryName,
    decimal BasePrice,
    bool IsItemActive,
    bool IsAvailable,
    int? DailyStockLimit,
    decimal? BranchPriceOverride,
    string? UnavailableReason);

public sealed record UpdateBranchMenuItemAvailabilityRequest(
    bool IsAvailable,
    int? DailyStockLimit,
    decimal? BranchPriceOverride,
    string? UnavailableReason);

public sealed record PublicMenuItemDto(
    Guid Id,
    Guid CategoryId,
    string Name,
    string? Description,
    decimal EffectivePrice,
    string? ImageUrl,
    bool IsVegetarian,
    bool IsVegan,
    bool IsGlutenFree,
    bool IsSpicy,
    string? AllergenInfo,
    bool IsAvailable,
    string? UnavailableReason,
    IReadOnlyList<MenuItemVariantDto> Variants,
    IReadOnlyList<MenuItemModifierGroupDto> ModifierGroups);

public sealed record PublicMenuCategoryDto(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyList<PublicMenuItemDto> Items);

public sealed record PublicMenuResponseDto(
    string RestaurantName,
    string BranchName,
    string TableNumber,
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal ServiceChargePercent,
    IReadOnlyList<PublicMenuCategoryDto> Categories,
    string? BrandDisplayName = null,
    string? LogoUrl = null,
    string? PrimaryColorHex = null,
    string QrDisplayMode = "DigitalMenu",
    PublicBrochureDto? Brochure = null);

public interface IMenuManagementService
{
    Task<IReadOnlyList<MenuCategoryDto>> GetCategoriesAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken);
    Task<MenuCategoryDto> CreateCategoryAsync(Guid tenantId, Guid restaurantId, CreateMenuCategoryRequest request, CancellationToken cancellationToken);
    Task<MenuCategoryDto> UpdateCategoryAsync(Guid tenantId, Guid restaurantId, Guid categoryId, UpdateMenuCategoryRequest request, CancellationToken cancellationToken);

    Task<PagedResultDto<MenuItemSummaryDto>> GetItemsAsync(
        Guid tenantId,
        Guid restaurantId,
        string? search,
        Guid? categoryId,
        bool? isActive,
        bool? isVegetarian,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<MenuItemDetailDto> GetItemDetailAsync(Guid tenantId, Guid restaurantId, Guid itemId, CancellationToken cancellationToken);
    Task<MenuItemDetailDto> CreateItemAsync(Guid tenantId, Guid restaurantId, CreateMenuItemRequest request, CancellationToken cancellationToken);
    Task<MenuItemDetailDto> UpdateItemAsync(Guid tenantId, Guid restaurantId, Guid itemId, UpdateMenuItemRequest request, CancellationToken cancellationToken);
    Task DeactivateItemAsync(Guid tenantId, Guid restaurantId, Guid itemId, CancellationToken cancellationToken);
    Task<MenuItemDetailDto> UploadItemImageAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken);

    Task<MenuItemVariantDto> AddVariantAsync(Guid tenantId, Guid restaurantId, Guid itemId, CreateMenuItemVariantRequest request, CancellationToken cancellationToken);
    Task<MenuItemVariantDto> UpdateVariantAsync(Guid tenantId, Guid restaurantId, Guid itemId, Guid variantId, UpdateMenuItemVariantRequest request, CancellationToken cancellationToken);
    Task DeactivateVariantAsync(Guid tenantId, Guid restaurantId, Guid itemId, Guid variantId, CancellationToken cancellationToken);

    Task<MenuItemModifierGroupDto> AddModifierGroupAsync(Guid tenantId, Guid restaurantId, Guid itemId, CreateModifierGroupRequest request, CancellationToken cancellationToken);
    Task<MenuItemModifierGroupDto> UpdateModifierGroupAsync(Guid tenantId, Guid restaurantId, Guid itemId, Guid groupId, UpdateModifierGroupRequest request, CancellationToken cancellationToken);
    Task<MenuItemModifierDto> AddModifierAsync(Guid tenantId, Guid restaurantId, Guid groupId, CreateModifierRequest request, CancellationToken cancellationToken);
    Task<MenuItemModifierDto> UpdateModifierAsync(Guid tenantId, Guid restaurantId, Guid groupId, Guid modifierId, UpdateModifierRequest request, CancellationToken cancellationToken);
}

public interface IBranchMenuAvailabilityService
{
    Task<IReadOnlyList<BranchMenuItemAvailabilityDto>> GetBranchAvailabilityAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken);

    Task<BranchMenuItemAvailabilityDto> UpsertAvailabilityAsync(
        Guid tenantId,
        Guid branchId,
        Guid menuItemId,
        UpdateBranchMenuItemAvailabilityRequest request,
        CancellationToken cancellationToken);
}

public interface IPublicMenuService
{
    Task<PublicMenuResponseDto> GetPublicMenuAsync(
        string rawSessionToken,
        string? search,
        Guid? categoryId,
        bool? vegetarianOnly,
        bool? veganOnly,
        bool? glutenFreeOnly,
        CancellationToken cancellationToken);
}
