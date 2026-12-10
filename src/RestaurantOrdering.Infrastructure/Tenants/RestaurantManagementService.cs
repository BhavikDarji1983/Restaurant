using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Tenants;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.Infrastructure.Tenants;

public sealed class RestaurantManagementService : IRestaurantManagementService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantScopeGuard _scopeGuard;

    public RestaurantManagementService(AppDbContext dbContext, ITenantScopeGuard scopeGuard)
    {
        _dbContext = dbContext;
        _scopeGuard = scopeGuard;
    }

    public async Task<IReadOnlyList<RestaurantDto>> GetRestaurantsAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantAccessAsync(tenantId, cancellationToken);

        return await _dbContext.Restaurants
            .AsNoTracking()
            .Where(r => r.TenantId == tenantId)
            .OrderBy(r => r.Name)
            .Select(r => new RestaurantDto(r.Id, r.TenantId, r.Name, r.Slug, r.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<RestaurantDto> CreateRestaurantAsync(
        Guid tenantId,
        CreateRestaurantRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);

        var normalizedSlug = request.Slug.Trim().ToLowerInvariant();
        var exists = await _dbContext.Restaurants
            .AsNoTracking()
            .AnyAsync(r => r.TenantId == tenantId && r.Slug == normalizedSlug, cancellationToken);

        if (exists)
        {
            throw new ConflictException($"Restaurant slug '{normalizedSlug}' already exists in this tenant.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var restaurant = new Restaurant(tenantId, request.Name, normalizedSlug);
        _dbContext.Restaurants.Add(restaurant);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _dbContext.RestaurantSettings.Add(new RestaurantSettings(tenantId, restaurant.Id));
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new RestaurantDto(
            restaurant.Id,
            restaurant.TenantId,
            restaurant.Name,
            restaurant.Slug,
            restaurant.IsActive);
    }

    public async Task<RestaurantSettingsDto> GetSettingsAsync(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantAccessAsync(tenantId, cancellationToken);

        var settings = await _dbContext.RestaurantSettings
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && s.RestaurantId == restaurantId)
            .Select(s => new RestaurantSettingsDto(
                s.RestaurantId,
                s.CurrencyCode,
                s.TaxRatePercent,
                s.ServiceChargePercent,
                s.AllowGuestCancellationBeforeConfirm,
                s.QrSessionExpiryMinutes))
            .FirstOrDefaultAsync(cancellationToken);

        return settings ?? throw new NotFoundException("RestaurantSettings", restaurantId);
    }

    public async Task<RestaurantSettingsDto> UpdateSettingsAsync(
        Guid tenantId,
        Guid restaurantId,
        UpdateRestaurantSettingsRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);

        var restaurantExists = await _dbContext.Restaurants
            .AsNoTracking()
            .AnyAsync(r => r.Id == restaurantId && r.TenantId == tenantId, cancellationToken);

        if (!restaurantExists)
        {
            throw new NotFoundException("Restaurant", restaurantId);
        }

        var settings = await _dbContext.RestaurantSettings
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.RestaurantId == restaurantId, cancellationToken);

        if (settings is null)
        {
            settings = new RestaurantSettings(
                tenantId,
                restaurantId,
                request.CurrencyCode,
                request.TaxRatePercent,
                request.ServiceChargePercent,
                request.AllowGuestCancellationBeforeConfirm,
                request.QrSessionExpiryMinutes);
            _dbContext.RestaurantSettings.Add(settings);
        }
        else
        {
            settings.Update(
                request.CurrencyCode,
                request.TaxRatePercent,
                request.ServiceChargePercent,
                request.AllowGuestCancellationBeforeConfirm,
                request.QrSessionExpiryMinutes);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RestaurantSettingsDto(
            settings.RestaurantId,
            settings.CurrencyCode,
            settings.TaxRatePercent,
            settings.ServiceChargePercent,
            settings.AllowGuestCancellationBeforeConfirm,
            settings.QrSessionExpiryMinutes);
    }

    public async Task<BranchSummaryDto> CreateBranchAsync(
        Guid tenantId,
        Guid restaurantId,
        CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);

        var restaurantExists = await _dbContext.Restaurants
            .AsNoTracking()
            .AnyAsync(r => r.Id == restaurantId && r.TenantId == tenantId && r.IsActive, cancellationToken);

        if (!restaurantExists)
        {
            throw new NotFoundException("Restaurant", restaurantId);
        }

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var codeExists = await _dbContext.RestaurantBranches
            .AsNoTracking()
            .AnyAsync(b => b.RestaurantId == restaurantId && b.Code == normalizedCode, cancellationToken);

        if (codeExists)
        {
            throw new ConflictException($"Branch code '{normalizedCode}' already exists for this restaurant.");
        }

        var branch = new RestaurantBranch(tenantId, restaurantId, request.Name, normalizedCode, request.TimeZoneId);
        _dbContext.RestaurantBranches.Add(branch);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new BranchSummaryDto(
            branch.Id,
            branch.TenantId,
            branch.RestaurantId,
            branch.Name,
            branch.Code,
            branch.TimeZoneId,
            branch.IsActive);
    }

    public async Task<BranchSummaryDto> UpdateBranchAsync(
        Guid tenantId,
        Guid branchId,
        UpdateBranchRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var branch = await _dbContext.RestaurantBranches
            .FirstOrDefaultAsync(b => b.Id == branchId && b.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("RestaurantBranch", branchId);

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var duplicateCode = await _dbContext.RestaurantBranches
            .AsNoTracking()
            .AnyAsync(
                b => b.RestaurantId == branch.RestaurantId && b.Code == normalizedCode && b.Id != branchId,
                cancellationToken);

        if (duplicateCode)
        {
            throw new ConflictException($"Branch code '{normalizedCode}' already exists for this restaurant.");
        }

        branch.UpdateDetails(request.Name, normalizedCode, request.TimeZoneId, request.IsActive);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new BranchSummaryDto(
            branch.Id,
            branch.TenantId,
            branch.RestaurantId,
            branch.Name,
            branch.Code,
            branch.TimeZoneId,
            branch.IsActive);
    }
}
