using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Domain.Menu;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure.Menu;

public sealed class BranchMenuAvailabilityService : IBranchMenuAvailabilityService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantScopeGuard _scopeGuard;

    public BranchMenuAvailabilityService(AppDbContext dbContext, ITenantScopeGuard scopeGuard)
    {
        _dbContext = dbContext;
        _scopeGuard = scopeGuard;
    }

    public async Task<IReadOnlyList<BranchMenuItemAvailabilityDto>> GetBranchAvailabilityAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        var branch = await _dbContext.RestaurantBranches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId && b.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("RestaurantBranch", branchId);

        var rows = await (
            from item in _dbContext.MenuItems.AsNoTracking()
            join cat in _dbContext.MenuCategories.AsNoTracking() on item.MenuCategoryId equals cat.Id
            join avail in _dbContext.MenuItemAvailabilities.AsNoTracking()
                .Where(a => a.RestaurantBranchId == branchId)
                on item.Id equals avail.MenuItemId into availJoin
            from avail in availJoin.DefaultIfEmpty()
            where item.TenantId == tenantId && item.RestaurantId == branch.RestaurantId
            orderby cat.SortOrder, item.SortOrder, item.Name
            select new BranchMenuItemAvailabilityDto(
                item.Id,
                item.Name,
                cat.Name,
                item.BasePrice,
                item.IsActive,
                avail == null || avail.IsAvailable,
                avail != null ? avail.DailyStockLimit : null,
                avail != null ? avail.BranchPriceOverride : null,
                avail != null ? avail.UnavailableReason : null))
            .ToListAsync(cancellationToken);

        return rows;
    }

    public async Task<BranchMenuItemAvailabilityDto> UpsertAvailabilityAsync(
        Guid tenantId,
        Guid branchId,
        Guid menuItemId,
        UpdateBranchMenuItemAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var branch = await _dbContext.RestaurantBranches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId && b.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("RestaurantBranch", branchId);

        var itemRow = await (
            from item in _dbContext.MenuItems.AsNoTracking()
            join cat in _dbContext.MenuCategories.AsNoTracking() on item.MenuCategoryId equals cat.Id
            where item.Id == menuItemId && item.TenantId == tenantId && item.RestaurantId == branch.RestaurantId
            select new { Item = item, CategoryName = cat.Name })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("MenuItem", menuItemId);

        var availability = await _dbContext.MenuItemAvailabilities
            .FirstOrDefaultAsync(
                a => a.RestaurantBranchId == branchId && a.MenuItemId == menuItemId && a.TenantId == tenantId,
                cancellationToken);

        if (availability is null)
        {
            availability = new MenuItemAvailability(
                tenantId,
                branchId,
                menuItemId,
                request.IsAvailable,
                request.DailyStockLimit,
                request.BranchPriceOverride,
                request.UnavailableReason);
            _dbContext.MenuItemAvailabilities.Add(availability);
        }
        else
        {
            availability.Update(
                request.IsAvailable,
                request.DailyStockLimit,
                request.BranchPriceOverride,
                request.UnavailableReason);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new BranchMenuItemAvailabilityDto(
            itemRow.Item.Id,
            itemRow.Item.Name,
            itemRow.CategoryName,
            itemRow.Item.BasePrice,
            itemRow.Item.IsActive,
            availability.IsAvailable,
            availability.DailyStockLimit,
            availability.BranchPriceOverride,
            availability.UnavailableReason);
    }
}
