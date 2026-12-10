using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tenants;
using RestaurantOrdering.Domain.Tenants;
using RestaurantOrdering.Infrastructure.Persistence;

namespace RestaurantOrdering.Infrastructure.Tenants;

public sealed class RestaurantManagementService : IRestaurantManagementService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _dbContext;
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly IImageStorageService _imageStorage;

    public RestaurantManagementService(
        AppDbContext dbContext,
        ITenantScopeGuard scopeGuard,
        IImageStorageService imageStorage)
    {
        _dbContext = dbContext;
        _scopeGuard = scopeGuard;
        _imageStorage = imageStorage;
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

    public async Task<IReadOnlyList<BranchOperatingHoursDto>> GetBranchHoursAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        var branch = await _dbContext.RestaurantBranches
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == branchId && b.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("RestaurantBranch", branchId);

        return DeserializeHours(branch.OperatingHoursJson);
    }

    public async Task<IReadOnlyList<BranchOperatingHoursDto>> UpdateBranchHoursAsync(
        Guid tenantId,
        Guid branchId,
        UpdateBranchHoursRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var branch = await _dbContext.RestaurantBranches
            .FirstOrDefaultAsync(b => b.Id == branchId && b.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException("RestaurantBranch", branchId);

        var ordered = request.Days
            .OrderBy(d => d.Day)
            .Select(d => new BranchOperatingHoursDto(
                d.Day,
                d.IsClosed,
                d.IsClosed ? "00:00" : d.OpenTime.Trim(),
                d.IsClosed ? "00:00" : d.CloseTime.Trim()))
            .ToList();

        branch.SetOperatingHoursJson(JsonSerializer.Serialize(ordered, JsonOptions));
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ordered;
    }

    public async Task<TenantBrandingDto> GetBrandingAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantAccessAsync(tenantId, cancellationToken);

        var tenant = await _dbContext.Tenants
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new NotFoundException("Tenant", tenantId);

        return MapBranding(tenant);
    }

    public async Task<TenantBrandingDto> UpdateBrandingAsync(
        Guid tenantId,
        UpdateTenantBrandingRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);

        var tenant = await _dbContext.Tenants
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new NotFoundException("Tenant", tenantId);

        tenant.UpdateBranding(
            request.BrandDisplayName,
            request.PrimaryColorHex,
            tenant.LogoUrl,
            request.SupportEmail,
            request.SupportPhone);

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapBranding(tenant);
    }

    public async Task<TenantBrandingDto> UploadBrandingLogoAsync(
        Guid tenantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);

        var tenant = await _dbContext.Tenants
            .FirstOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw new NotFoundException("Tenant", tenantId);

        var oldLogoUrl = tenant.LogoUrl;
        var stored = await _imageStorage.SaveTenantLogoAsync(
            tenantId,
            content,
            fileName,
            contentType,
            contentLength,
            cancellationToken);

        tenant.UpdateBranding(
            tenant.BrandDisplayName,
            tenant.PrimaryColorHex,
            stored.Url,
            tenant.SupportEmail,
            tenant.SupportPhone);

        await _dbContext.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(oldLogoUrl))
        {
            await _imageStorage.DeleteImageAsync(oldLogoUrl, cancellationToken);
        }

        return MapBranding(tenant);
    }

    private static IReadOnlyList<BranchOperatingHoursDto> DeserializeHours(string? json)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<List<BranchOperatingHoursDto>>(json, JsonOptions);
                if (parsed is { Count: 7 })
                {
                    return parsed.OrderBy(d => d.Day).ToList();
                }
            }
            catch (JsonException)
            {
                // Fall back to default operating schedule if malformed.
            }
        }

        return Enum.GetValues<DayOfWeek>()
            .OrderBy(d => d)
            .Select(d => new BranchOperatingHoursDto(d, false, "09:00", "22:00"))
            .ToList();
    }

    private static TenantBrandingDto MapBranding(Tenant tenant) =>
        new(
            tenant.Id,
            tenant.Name,
            tenant.Slug,
            tenant.BrandDisplayName,
            tenant.PrimaryColorHex,
            tenant.LogoUrl,
            tenant.SupportEmail,
            tenant.SupportPhone);
}
