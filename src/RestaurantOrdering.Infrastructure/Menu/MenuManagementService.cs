using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Menu;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure.Menu;

public sealed class MenuManagementService : IMenuManagementService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly IImageStorageService _imageStorage;

    public MenuManagementService(
        AppDbContext dbContext,
        ITenantScopeGuard scopeGuard,
        IImageStorageService imageStorage)
    {
        _dbContext = dbContext;
        _scopeGuard = scopeGuard;
        _imageStorage = imageStorage;
    }

    public async Task<IReadOnlyList<MenuCategoryDto>> GetCategoriesAsync(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: false, cancellationToken);

        return await _dbContext.MenuCategories
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.RestaurantId == restaurantId)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .Select(c => new MenuCategoryDto(c.Id, c.TenantId, c.RestaurantId, c.Name, c.Description, c.SortOrder, c.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<MenuCategoryDto> CreateCategoryAsync(
        Guid tenantId,
        Guid restaurantId,
        CreateMenuCategoryRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);

        var trimmed = request.Name.Trim();
        var duplicate = await _dbContext.MenuCategories
            .AsNoTracking()
            .AnyAsync(c => c.RestaurantId == restaurantId && c.Name.ToLower() == trimmed.ToLower(), cancellationToken);

        if (duplicate)
        {
            throw new ConflictException($"Category '{trimmed}' already exists.");
        }

        var category = new MenuCategory(tenantId, restaurantId, trimmed, request.Description, request.SortOrder);
        _dbContext.MenuCategories.Add(category);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new MenuCategoryDto(
            category.Id,
            category.TenantId,
            category.RestaurantId,
            category.Name,
            category.Description,
            category.SortOrder,
            category.IsActive);
    }

    public async Task<MenuCategoryDto> UpdateCategoryAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid categoryId,
        UpdateMenuCategoryRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);

        var category = await _dbContext.MenuCategories
            .FirstOrDefaultAsync(
                c => c.Id == categoryId && c.TenantId == tenantId && c.RestaurantId == restaurantId,
                cancellationToken)
            ?? throw new NotFoundException("MenuCategory", categoryId);

        var trimmed = request.Name.Trim();
        var duplicate = await _dbContext.MenuCategories
            .AsNoTracking()
            .AnyAsync(
                c => c.RestaurantId == restaurantId && c.Id != categoryId && c.Name.ToLower() == trimmed.ToLower(),
                cancellationToken);

        if (duplicate)
        {
            throw new ConflictException($"Category '{trimmed}' already exists.");
        }

        category.Update(trimmed, request.Description, request.SortOrder, request.IsActive);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new MenuCategoryDto(
            category.Id,
            category.TenantId,
            category.RestaurantId,
            category.Name,
            category.Description,
            category.SortOrder,
            category.IsActive);
    }

    public async Task<PagedResultDto<MenuItemSummaryDto>> GetItemsAsync(
        Guid tenantId,
        Guid restaurantId,
        string? search,
        Guid? categoryId,
        bool? isActive,
        bool? isVegetarian,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: false, cancellationToken);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = from item in _dbContext.MenuItems.AsNoTracking()
                    join cat in _dbContext.MenuCategories.AsNoTracking() on item.MenuCategoryId equals cat.Id
                    where item.TenantId == tenantId && item.RestaurantId == restaurantId
                    select new { Item = item, CategoryName = cat.Name };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(x =>
                x.Item.Name.ToLower().Contains(term) ||
                (x.Item.Description != null && x.Item.Description.ToLower().Contains(term)));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(x => x.Item.MenuCategoryId == categoryId.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(x => x.Item.IsActive == isActive.Value);
        }

        if (isVegetarian == true)
        {
            query = query.Where(x => x.Item.IsVegetarian);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.Item.SortOrder)
            .ThenBy(x => x.Item.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new MenuItemSummaryDto(
                x.Item.Id,
                x.Item.TenantId,
                x.Item.RestaurantId,
                x.Item.MenuCategoryId,
                x.CategoryName,
                x.Item.Name,
                x.Item.Description,
                x.Item.Sku,
                x.Item.BasePrice,
                x.Item.ImageUrl,
                x.Item.IsVegetarian,
                x.Item.IsVegan,
                x.Item.IsGlutenFree,
                x.Item.IsSpicy,
                x.Item.AllergenInfo,
                x.Item.SortOrder,
                x.Item.IsActive))
            .ToListAsync(cancellationToken);

        return new PagedResultDto<MenuItemSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<MenuItemDetailDto> GetItemDetailAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: false, cancellationToken);
        return await LoadItemDetailAsync(tenantId, restaurantId, itemId, cancellationToken);
    }

    public async Task<MenuItemDetailDto> CreateItemAsync(
        Guid tenantId,
        Guid restaurantId,
        CreateMenuItemRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);

        var categoryExists = await _dbContext.MenuCategories
            .AsNoTracking()
            .AnyAsync(
                c => c.Id == request.MenuCategoryId && c.TenantId == tenantId && c.RestaurantId == restaurantId,
                cancellationToken);

        if (!categoryExists)
        {
            throw new NotFoundException("MenuCategory", request.MenuCategoryId);
        }

        var item = new MenuItem(
            tenantId,
            restaurantId,
            request.MenuCategoryId,
            request.Name,
            request.BasePrice,
            request.Description,
            request.Sku,
            request.IsVegetarian,
            request.IsVegan,
            request.IsGlutenFree,
            request.IsSpicy,
            request.AllergenInfo,
            request.SortOrder);

        _dbContext.MenuItems.Add(item);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return await LoadItemDetailAsync(tenantId, restaurantId, item.Id, cancellationToken);
    }

    public async Task<MenuItemDetailDto> UpdateItemAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        UpdateMenuItemRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);

        var item = await _dbContext.MenuItems
            .FirstOrDefaultAsync(
                i => i.Id == itemId && i.TenantId == tenantId && i.RestaurantId == restaurantId,
                cancellationToken)
            ?? throw new NotFoundException("MenuItem", itemId);

        var categoryExists = await _dbContext.MenuCategories
            .AsNoTracking()
            .AnyAsync(
                c => c.Id == request.MenuCategoryId && c.TenantId == tenantId && c.RestaurantId == restaurantId,
                cancellationToken);

        if (!categoryExists)
        {
            throw new NotFoundException("MenuCategory", request.MenuCategoryId);
        }

        item.Update(
            request.MenuCategoryId,
            request.Name,
            request.BasePrice,
            request.Description,
            request.Sku,
            request.IsVegetarian,
            request.IsVegan,
            request.IsGlutenFree,
            request.IsSpicy,
            request.AllergenInfo,
            request.SortOrder,
            request.IsActive);

        await _dbContext.SaveChangesAsync(cancellationToken);
        return await LoadItemDetailAsync(tenantId, restaurantId, item.Id, cancellationToken);
    }

    public async Task DeactivateItemAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);

        var item = await _dbContext.MenuItems
            .FirstOrDefaultAsync(
                i => i.Id == itemId && i.TenantId == tenantId && i.RestaurantId == restaurantId,
                cancellationToken)
            ?? throw new NotFoundException("MenuItem", itemId);

        item.Deactivate();
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<MenuItemDetailDto> UploadItemImageAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);

        var item = await _dbContext.MenuItems
            .FirstOrDefaultAsync(
                i => i.Id == itemId && i.TenantId == tenantId && i.RestaurantId == restaurantId,
                cancellationToken)
            ?? throw new NotFoundException("MenuItem", itemId);

        var previousUrl = item.ImageUrl;
        var stored = await _imageStorage.SaveMenuItemImageAsync(
            tenantId,
            itemId,
            content,
            fileName,
            contentType,
            contentLength,
            cancellationToken);

        item.SetImageUrl(stored.Url);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await _imageStorage.DeleteImageAsync(previousUrl, cancellationToken);

        return await LoadItemDetailAsync(tenantId, restaurantId, item.Id, cancellationToken);
    }

    public async Task<MenuItemVariantDto> AddVariantAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        CreateMenuItemVariantRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);
        await EnsureItemExistsAsync(tenantId, restaurantId, itemId, cancellationToken);

        var variant = new MenuItemVariant(
            tenantId,
            itemId,
            request.Name,
            request.Price,
            request.IsDefault,
            request.SortOrder);

        _dbContext.MenuItemVariants.Add(variant);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new MenuItemVariantDto(variant.Id, variant.Name, variant.Price, variant.IsDefault, variant.SortOrder, variant.IsActive);
    }

    public async Task<MenuItemVariantDto> UpdateVariantAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        Guid variantId,
        UpdateMenuItemVariantRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);
        await EnsureItemExistsAsync(tenantId, restaurantId, itemId, cancellationToken);

        var variant = await _dbContext.MenuItemVariants
            .FirstOrDefaultAsync(v => v.Id == variantId && v.MenuItemId == itemId && v.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("MenuItemVariant", variantId);

        variant.Update(request.Name, request.Price, request.IsDefault, request.SortOrder, request.IsActive);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new MenuItemVariantDto(variant.Id, variant.Name, variant.Price, variant.IsDefault, variant.SortOrder, variant.IsActive);
    }

    public async Task DeactivateVariantAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        Guid variantId,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);
        await EnsureItemExistsAsync(tenantId, restaurantId, itemId, cancellationToken);

        var variant = await _dbContext.MenuItemVariants
            .FirstOrDefaultAsync(v => v.Id == variantId && v.MenuItemId == itemId && v.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("MenuItemVariant", variantId);

        variant.Deactivate();
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<MenuItemModifierGroupDto> AddModifierGroupAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        CreateModifierGroupRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);
        await EnsureItemExistsAsync(tenantId, restaurantId, itemId, cancellationToken);

        var group = new MenuItemModifierGroup(
            tenantId,
            itemId,
            request.Name,
            request.IsRequired,
            request.MinSelections,
            request.MaxSelections,
            request.SortOrder);

        _dbContext.MenuItemModifierGroups.Add(group);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new MenuItemModifierGroupDto(
            group.Id,
            group.Name,
            group.IsRequired,
            group.MinSelections,
            group.MaxSelections,
            group.SortOrder,
            group.IsActive,
            []);
    }

    public async Task<MenuItemModifierGroupDto> UpdateModifierGroupAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        Guid groupId,
        UpdateModifierGroupRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);
        await EnsureItemExistsAsync(tenantId, restaurantId, itemId, cancellationToken);

        var group = await _dbContext.MenuItemModifierGroups
            .FirstOrDefaultAsync(g => g.Id == groupId && g.MenuItemId == itemId && g.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("MenuItemModifierGroup", groupId);

        group.Update(request.Name, request.IsRequired, request.MinSelections, request.MaxSelections, request.SortOrder, request.IsActive);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var modifiers = await _dbContext.MenuItemModifiers
            .AsNoTracking()
            .Where(m => m.ModifierGroupId == group.Id)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Name)
            .Select(m => new MenuItemModifierDto(m.Id, m.Name, m.PriceDelta, m.IsDefault, m.SortOrder, m.IsActive))
            .ToListAsync(cancellationToken);

        return new MenuItemModifierGroupDto(
            group.Id,
            group.Name,
            group.IsRequired,
            group.MinSelections,
            group.MaxSelections,
            group.SortOrder,
            group.IsActive,
            modifiers);
    }

    public async Task<MenuItemModifierDto> AddModifierAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid groupId,
        CreateModifierRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);

        var groupExists = await (
            from g in _dbContext.MenuItemModifierGroups.AsNoTracking()
            join item in _dbContext.MenuItems.AsNoTracking() on g.MenuItemId equals item.Id
            where g.Id == groupId && g.TenantId == tenantId && item.RestaurantId == restaurantId
            select g.Id)
            .AnyAsync(cancellationToken);

        if (!groupExists)
        {
            throw new NotFoundException("MenuItemModifierGroup", groupId);
        }

        var modifier = new MenuItemModifier(
            tenantId,
            groupId,
            request.Name,
            request.PriceDelta,
            request.IsDefault,
            request.SortOrder);

        _dbContext.MenuItemModifiers.Add(modifier);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new MenuItemModifierDto(modifier.Id, modifier.Name, modifier.PriceDelta, modifier.IsDefault, modifier.SortOrder, modifier.IsActive);
    }

    public async Task<MenuItemModifierDto> UpdateModifierAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid groupId,
        Guid modifierId,
        UpdateModifierRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureRestaurantInTenantAsync(tenantId, restaurantId, requireOwner: true, cancellationToken);

        var groupExists = await (
            from g in _dbContext.MenuItemModifierGroups.AsNoTracking()
            join item in _dbContext.MenuItems.AsNoTracking() on g.MenuItemId equals item.Id
            where g.Id == groupId && g.TenantId == tenantId && item.RestaurantId == restaurantId
            select g.Id)
            .AnyAsync(cancellationToken);

        if (!groupExists)
        {
            throw new NotFoundException("MenuItemModifierGroup", groupId);
        }

        var modifier = await _dbContext.MenuItemModifiers
            .FirstOrDefaultAsync(m => m.Id == modifierId && m.ModifierGroupId == groupId && m.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("MenuItemModifier", modifierId);

        modifier.Update(request.Name, request.PriceDelta, request.IsDefault, request.SortOrder, request.IsActive);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new MenuItemModifierDto(modifier.Id, modifier.Name, modifier.PriceDelta, modifier.IsDefault, modifier.SortOrder, modifier.IsActive);
    }

    private async Task EnsureRestaurantInTenantAsync(
        Guid tenantId,
        Guid restaurantId,
        bool requireOwner,
        CancellationToken cancellationToken)
    {
        if (requireOwner)
        {
            await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);
        }
        else
        {
            await _scopeGuard.EnsureTenantAccessAsync(tenantId, cancellationToken);
        }

        var exists = await _dbContext.Restaurants
            .AsNoTracking()
            .AnyAsync(r => r.Id == restaurantId && r.TenantId == tenantId, cancellationToken);

        if (!exists)
        {
            throw new NotFoundException("Restaurant", restaurantId);
        }
    }

    private async Task EnsureItemExistsAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var exists = await _dbContext.MenuItems
            .AsNoTracking()
            .AnyAsync(i => i.Id == itemId && i.TenantId == tenantId && i.RestaurantId == restaurantId, cancellationToken);

        if (!exists)
        {
            throw new NotFoundException("MenuItem", itemId);
        }
    }

    private async Task<MenuItemDetailDto> LoadItemDetailAsync(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        var itemRow = await (
            from menuItem in _dbContext.MenuItems.AsNoTracking()
            join cat in _dbContext.MenuCategories.AsNoTracking() on menuItem.MenuCategoryId equals cat.Id
            where menuItem.Id == itemId && menuItem.TenantId == tenantId && menuItem.RestaurantId == restaurantId
            select new { Item = menuItem, CategoryName = cat.Name })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("MenuItem", itemId);

        var variants = await _dbContext.MenuItemVariants
            .AsNoTracking()
            .Where(v => v.MenuItemId == itemId && v.TenantId == tenantId)
            .OrderBy(v => v.SortOrder)
            .ThenBy(v => v.Name)
            .Select(v => new MenuItemVariantDto(v.Id, v.Name, v.Price, v.IsDefault, v.SortOrder, v.IsActive))
            .ToListAsync(cancellationToken);

        var groups = await _dbContext.MenuItemModifierGroups
            .AsNoTracking()
            .Where(g => g.MenuItemId == itemId && g.TenantId == tenantId)
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.Name)
            .ToListAsync(cancellationToken);

        var groupIds = groups.Select(g => g.Id).ToArray();
        var modifiers = groupIds.Length == 0
            ? []
            : await _dbContext.MenuItemModifiers
                .AsNoTracking()
                .Where(m => groupIds.Contains(m.ModifierGroupId) && m.TenantId == tenantId)
                .OrderBy(m => m.SortOrder)
                .ThenBy(m => m.Name)
                .ToListAsync(cancellationToken);

        var modifierLookup = modifiers.ToLookup(m => m.ModifierGroupId);
        var groupDtos = groups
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

        var item = itemRow.Item;
        return new MenuItemDetailDto(
            item.Id,
            item.TenantId,
            item.RestaurantId,
            item.MenuCategoryId,
            itemRow.CategoryName,
            item.Name,
            item.Description,
            item.Sku,
            item.BasePrice,
            item.ImageUrl,
            item.IsVegetarian,
            item.IsVegan,
            item.IsGlutenFree,
            item.IsSpicy,
            item.AllergenInfo,
            item.SortOrder,
            item.IsActive,
            variants,
            groupDtos);
    }
}
