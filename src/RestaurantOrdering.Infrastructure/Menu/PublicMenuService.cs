using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Domain.Tenants;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tables;

namespace RestaurantOrdering.Infrastructure.Menu;

public sealed class PublicMenuService : IPublicMenuService
{
    private readonly AppDbContext _dbContext;
    private readonly IGuestSessionResolver _sessionResolver;
    private readonly IMenuBrochureService _brochureService;

    public PublicMenuService(
        AppDbContext dbContext,
        IGuestSessionResolver sessionResolver,
        IMenuBrochureService brochureService)
    {
        _dbContext = dbContext;
        _sessionResolver = sessionResolver;
        _brochureService = brochureService;
    }

    public async Task<PublicMenuResponseDto> GetPublicMenuAsync(
        string rawSessionToken,
        string? search,
        Guid? categoryId,
        bool? vegetarianOnly,
        bool? veganOnly,
        bool? glutenFreeOnly,
        CancellationToken cancellationToken)
    {
        var sessionContext = await _sessionResolver.ResolveActiveSessionAsync(
            rawSessionToken,
            touchSession: false,
            cancellationToken);

        var tenantId = sessionContext.Tenant.Id;
        var restaurantId = sessionContext.Restaurant.Id;
        var branchId = sessionContext.Branch.Id;

        var categoryQuery = _dbContext.MenuCategories
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.RestaurantId == restaurantId && c.IsActive);

        if (categoryId.HasValue)
        {
            categoryQuery = categoryQuery.Where(c => c.Id == categoryId.Value);
        }

        var categories = await categoryQuery
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        var qrDisplayMode = sessionContext.Settings?.QrDisplayMode ?? QrDisplayMode.DigitalMenu;
        PublicBrochureDto? publicBrochure = null;
        if (qrDisplayMode == QrDisplayMode.Brochure)
        {
            publicBrochure = await _brochureService.GetPublicBrochureAsync(rawSessionToken, cancellationToken);
        }

        var activeCategoryIds = categories.Select(c => c.Id).ToArray();
        if (activeCategoryIds.Length == 0)
        {
            return new PublicMenuResponseDto(
                sessionContext.Restaurant.Name,
                sessionContext.Branch.Name,
                sessionContext.Table.TableNumber,
                sessionContext.Settings?.CurrencyCode ?? "INR",
                sessionContext.Settings?.TaxRatePercent ?? 0m,
                sessionContext.Settings?.ServiceChargePercent ?? 0m,
                [],
                sessionContext.Tenant.BrandDisplayName,
                sessionContext.Tenant.LogoUrl,
                sessionContext.Tenant.PrimaryColorHex,
                qrDisplayMode.ToString(),
                publicBrochure);
        }

        var itemsQuery = _dbContext.MenuItems
            .AsNoTracking()
            .Where(i =>
                i.TenantId == tenantId &&
                i.RestaurantId == restaurantId &&
                i.IsActive &&
                activeCategoryIds.Contains(i.MenuCategoryId));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            itemsQuery = itemsQuery.Where(i =>
                i.Name.ToLower().Contains(term) ||
                (i.Description != null && i.Description.ToLower().Contains(term)));
        }

        if (vegetarianOnly == true)
        {
            itemsQuery = itemsQuery.Where(i => i.IsVegetarian);
        }

        if (veganOnly == true)
        {
            itemsQuery = itemsQuery.Where(i => i.IsVegan);
        }

        if (glutenFreeOnly == true)
        {
            itemsQuery = itemsQuery.Where(i => i.IsGlutenFree);
        }

        var items = await itemsQuery
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Name)
            .ToListAsync(cancellationToken);

        var itemIds = items.Select(i => i.Id).ToArray();

        var availabilities = itemIds.Length == 0
            ? []
            : await _dbContext.MenuItemAvailabilities
                .AsNoTracking()
                .Where(a => a.RestaurantBranchId == branchId && itemIds.Contains(a.MenuItemId))
                .ToListAsync(cancellationToken);

        var variants = itemIds.Length == 0
            ? []
            : await _dbContext.MenuItemVariants
                .AsNoTracking()
                .Where(v => itemIds.Contains(v.MenuItemId) && v.IsActive)
                .OrderBy(v => v.SortOrder)
                .ThenBy(v => v.Name)
                .ToListAsync(cancellationToken);

        var modifierGroups = itemIds.Length == 0
            ? []
            : await _dbContext.MenuItemModifierGroups
                .AsNoTracking()
                .Where(g => itemIds.Contains(g.MenuItemId) && g.IsActive)
                .OrderBy(g => g.SortOrder)
                .ThenBy(g => g.Name)
                .ToListAsync(cancellationToken);

        var groupIds = modifierGroups.Select(g => g.Id).ToArray();
        var modifiers = groupIds.Length == 0
            ? []
            : await _dbContext.MenuItemModifiers
                .AsNoTracking()
                .Where(m => groupIds.Contains(m.ModifierGroupId) && m.IsActive)
                .OrderBy(m => m.SortOrder)
                .ThenBy(m => m.Name)
                .ToListAsync(cancellationToken);

        var availabilityMap = availabilities.ToDictionary(a => a.MenuItemId);
        var variantLookup = variants.ToLookup(v => v.MenuItemId);
        var modifierLookup = modifiers.ToLookup(m => m.ModifierGroupId);
        var groupLookup = modifierGroups.ToLookup(g => g.MenuItemId);

        var itemsByCategory = items
            .Select(item =>
            {
                availabilityMap.TryGetValue(item.Id, out var avail);
                var isAvailable = avail is null || (avail.IsAvailable && (!avail.DailyStockLimit.HasValue || avail.DailyStockLimit.Value > 0));
                var effectivePrice = avail?.BranchPriceOverride ?? item.BasePrice;

                var itemVariants = variantLookup[item.Id]
                    .Select(v => new MenuItemVariantDto(v.Id, v.Name, v.Price, v.IsDefault, v.SortOrder, v.IsActive))
                    .ToList();

                var itemGroups = groupLookup[item.Id]
                    .Select(g => new MenuItemModifierGroupDto(
                        g.Id,
                        g.Name,
                        g.IsRequired,
                        g.MinSelections,
                        g.MaxSelections,
                        g.SortOrder,
                        g.IsActive,
                        modifierLookup[g.Id]
                            .Select(m => new MenuItemModifierDto(m.Id, m.Name, m.PriceDelta, m.IsDefault, m.SortOrder, m.IsActive))
                            .ToList()))
                    .ToList();

                return new PublicMenuItemDto(
                    item.Id,
                    item.MenuCategoryId,
                    item.Name,
                    item.Description,
                    effectivePrice,
                    item.ImageUrl,
                    item.IsVegetarian,
                    item.IsVegan,
                    item.IsGlutenFree,
                    item.IsSpicy,
                    item.AllergenInfo,
                    isAvailable,
                    avail?.UnavailableReason,
                    itemVariants,
                    itemGroups);
            })
            .ToLookup(i => i.CategoryId);

        var publicCategories = categories
            .Where(c => itemsByCategory[c.Id].Any())
            .Select(c => new PublicMenuCategoryDto(
                c.Id,
                c.Name,
                c.Description,
                itemsByCategory[c.Id].ToList()))
            .ToList();

        return new PublicMenuResponseDto(
            sessionContext.Restaurant.Name,
            sessionContext.Branch.Name,
            sessionContext.Table.TableNumber,
            sessionContext.Settings?.CurrencyCode ?? "INR",
            sessionContext.Settings?.TaxRatePercent ?? 0m,
            sessionContext.Settings?.ServiceChargePercent ?? 0m,
            publicCategories,
            sessionContext.Tenant.BrandDisplayName,
            sessionContext.Tenant.LogoUrl,
            sessionContext.Tenant.PrimaryColorHex,
            qrDisplayMode.ToString(),
            publicBrochure);
    }
}
