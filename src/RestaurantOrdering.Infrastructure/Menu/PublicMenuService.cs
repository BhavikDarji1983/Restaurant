using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tables;

namespace RestaurantOrdering.Infrastructure.Menu;

public sealed class PublicMenuService : IPublicMenuService
{
    private readonly AppDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public PublicMenuService(AppDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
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
        if (string.IsNullOrWhiteSpace(rawSessionToken))
        {
            throw new UnauthorizedAccessException("Guest session token is required.");
        }

        var sessionHash = OpaqueTokenGenerator.ComputeSha256Hex(rawSessionToken.Trim());
        var utcNow = _timeProvider.GetUtcNow();

        var sessionContext = await (
            from session in _dbContext.CustomerSessions.AsNoTracking()
            join qr in _dbContext.QrCodeTokens.AsNoTracking() on session.QrCodeTokenId equals qr.Id
            join table in _dbContext.RestaurantTables.AsNoTracking() on session.RestaurantTableId equals table.Id
            join branch in _dbContext.RestaurantBranches.AsNoTracking() on session.RestaurantBranchId equals branch.Id
            join restaurant in _dbContext.Restaurants.AsNoTracking() on session.RestaurantId equals restaurant.Id
            join tenant in _dbContext.Tenants.AsNoTracking() on session.TenantId equals tenant.Id
            join settings in _dbContext.RestaurantSettings.AsNoTracking() on restaurant.Id equals settings.RestaurantId into settingsJoin
            from settings in settingsJoin.DefaultIfEmpty()
            where session.SessionTokenHash == sessionHash
            select new
            {
                Session = session,
                Qr = qr,
                Table = table,
                Branch = branch,
                Restaurant = restaurant,
                Tenant = tenant,
                Settings = settings
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (sessionContext is null ||
            !sessionContext.Session.IsActive(utcNow) ||
            !sessionContext.Qr.IsActive(utcNow) ||
            !sessionContext.Table.IsActive ||
            !sessionContext.Branch.IsActive ||
            !sessionContext.Restaurant.IsActive ||
            !sessionContext.Tenant.IsActive)
        {
            throw new UnauthorizedAccessException("Guest session is invalid, expired, or no longer active.");
        }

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
                []);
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
            publicCategories);
    }
}
