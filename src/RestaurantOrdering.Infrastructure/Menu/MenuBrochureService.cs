using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Domain.Menu;
using RestaurantOrdering.Domain.Tenants;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tables;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure.Menu;

public sealed class MenuBrochureService : IMenuBrochureService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _dbContext;
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly IBrochureAssetStorageService _assetStorage;
    private readonly IGuestSessionResolver _sessionResolver;
    private readonly TimeProvider _timeProvider;

    public MenuBrochureService(
        AppDbContext dbContext,
        ITenantScopeGuard scopeGuard,
        IBrochureAssetStorageService assetStorage,
        IGuestSessionResolver sessionResolver,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _scopeGuard = scopeGuard;
        _assetStorage = assetStorage;
        _sessionResolver = sessionResolver;
        _timeProvider = timeProvider;
    }

    public async Task<MenuBrochureDto> GetBrochureAsync(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantAccessAsync(tenantId, cancellationToken);
        var restaurant = await EnsureRestaurantAsync(tenantId, restaurantId, cancellationToken);
        var settings = await GetOrCreateSettingsAsync(tenantId, restaurantId, cancellationToken);
        var brochure = await _dbContext.MenuBrochures
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.RestaurantId == restaurantId, cancellationToken);

        if (brochure is null)
        {
            var tenant = await _dbContext.Tenants
                .AsNoTracking()
                .FirstAsync(t => t.Id == tenantId, cancellationToken);
            var defaultSections = await BuildSectionsFromCatalogAsync(tenantId, restaurantId, cancellationToken);

            return new MenuBrochureDto(
                restaurantId,
                tenant.BrandDisplayName ?? restaurant.Name,
                "Crafted fresh daily — scan, browse & enjoy",
                tenant.SupportPhone ?? tenant.SupportEmail,
                "classic",
                tenant.PrimaryColorHex ?? "#B45309",
                "#1E40AF",
                "cards",
                ShowLogo: true,
                ShowPrices: true,
                ShowDescriptions: true,
                ShowDietaryBadges: true,
                ShowItemImages: true,
                UseUploadedAsset: false,
                UploadedAssetUrl: null,
                UploadedAssetContentType: null,
                UploadedAssetFileName: null,
                defaultSections,
                IsPublished: false,
                PublishedAtUtc: null,
                settings.QrDisplayMode.ToString(),
                _timeProvider.GetUtcNow());
        }

        return MapDto(brochure, settings.QrDisplayMode);
    }

    public async Task<MenuBrochureDto> SaveDraftAsync(
        Guid tenantId,
        Guid restaurantId,
        SaveMenuBrochureRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);
        await EnsureRestaurantAsync(tenantId, restaurantId, cancellationToken);
        var settings = await GetOrCreateSettingsAsync(tenantId, restaurantId, cancellationToken);

        var brochure = await GetOrCreateBrochureEntityAsync(tenantId, restaurantId, request.Title, cancellationToken);
        var sectionsJson = JsonSerializer.Serialize(request.Sections, JsonOptions);

        brochure.UpdateDraft(
            request.Title,
            request.Subtitle,
            request.FooterText,
            request.ThemeKey,
            request.PrimaryColorHex,
            request.AccentColorHex,
            request.LayoutStyle,
            request.ShowLogo,
            request.ShowPrices,
            request.ShowDescriptions,
            request.ShowDietaryBadges,
            request.ShowItemImages,
            request.UseUploadedAsset,
            sectionsJson);

        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapDto(brochure, settings.QrDisplayMode);
    }

    public async Task<MenuBrochureDto> PublishAsync(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);
        var restaurant = await EnsureRestaurantAsync(tenantId, restaurantId, cancellationToken);
        var settings = await GetOrCreateSettingsAsync(tenantId, restaurantId, cancellationToken);

        var brochure = await GetOrCreateBrochureEntityAsync(tenantId, restaurantId, restaurant.Name, cancellationToken);
        if (string.IsNullOrWhiteSpace(brochure.DraftSectionsJson) || brochure.DraftSectionsJson == "[]")
        {
            var sections = await BuildSectionsFromCatalogAsync(tenantId, restaurantId, cancellationToken);
            brochure.UpdateDraft(
                brochure.Title,
                brochure.Subtitle,
                brochure.FooterText,
                brochure.ThemeKey,
                brochure.PrimaryColorHex,
                brochure.AccentColorHex,
                brochure.LayoutStyle,
                brochure.ShowLogo,
                brochure.ShowPrices,
                brochure.ShowDescriptions,
                brochure.ShowDietaryBadges,
                brochure.ShowItemImages,
                brochure.UseUploadedAsset,
                JsonSerializer.Serialize(sections, JsonOptions));
        }

        brochure.Publish(_timeProvider.GetUtcNow());
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MapDto(brochure, settings.QrDisplayMode);
    }

    public async Task<MenuBrochureDto> UploadAssetAsync(
        Guid tenantId,
        Guid restaurantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);
        var restaurant = await EnsureRestaurantAsync(tenantId, restaurantId, cancellationToken);
        var settings = await GetOrCreateSettingsAsync(tenantId, restaurantId, cancellationToken);

        var brochure = await GetOrCreateBrochureEntityAsync(tenantId, restaurantId, restaurant.Name, cancellationToken);
        var oldAssetUrl = brochure.UploadedAssetUrl;

        var saved = await _assetStorage.SaveBrochureAssetAsync(
            tenantId,
            restaurantId,
            content,
            fileName,
            contentType,
            contentLength,
            cancellationToken);

        brochure.SetUploadedAsset(saved.Url, saved.ContentType, Path.GetFileName(fileName));
        await _dbContext.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(oldAssetUrl))
        {
            await _assetStorage.DeleteAssetAsync(oldAssetUrl, cancellationToken);
        }

        return MapDto(brochure, settings.QrDisplayMode);
    }

    public async Task<MenuBrochureDto> DeleteAssetAsync(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);
        await EnsureRestaurantAsync(tenantId, restaurantId, cancellationToken);
        var settings = await GetOrCreateSettingsAsync(tenantId, restaurantId, cancellationToken);

        var brochure = await _dbContext.MenuBrochures
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.RestaurantId == restaurantId, cancellationToken)
            ?? throw new NotFoundException("MenuBrochure", restaurantId);

        var oldAssetUrl = brochure.UploadedAssetUrl;
        brochure.ClearUploadedAsset();
        await _dbContext.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(oldAssetUrl))
        {
            await _assetStorage.DeleteAssetAsync(oldAssetUrl, cancellationToken);
        }

        return MapDto(brochure, settings.QrDisplayMode);
    }

    public async Task<MenuBrochureDto> UpdateQrDisplayModeAsync(
        Guid tenantId,
        Guid restaurantId,
        QrDisplayMode mode,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);
        var restaurant = await EnsureRestaurantAsync(tenantId, restaurantId, cancellationToken);
        var settings = await GetOrCreateSettingsAsync(tenantId, restaurantId, cancellationToken);

        settings.SetQrDisplayMode(mode);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var brochure = await _dbContext.MenuBrochures
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.RestaurantId == restaurantId, cancellationToken);

        if (brochure is null)
        {
            return await GetBrochureAsync(tenantId, restaurant.Id, cancellationToken);
        }

        return MapDto(brochure, settings.QrDisplayMode);
    }

    public async Task<PublicBrochureDto?> GetPublicBrochureAsync(
        string rawSessionToken,
        CancellationToken cancellationToken)
    {
        var sessionContext = await _sessionResolver.ResolveActiveSessionAsync(
            rawSessionToken,
            touchSession: false,
            cancellationToken);

        var brochure = await _dbContext.MenuBrochures
            .AsNoTracking()
            .FirstOrDefaultAsync(
                b => b.TenantId == sessionContext.Tenant.Id &&
                     b.RestaurantId == sessionContext.Restaurant.Id &&
                     b.IsPublished,
                cancellationToken);

        if (brochure is null)
        {
            return null;
        }

        var sections = DeserializeSections(brochure.PublishedSectionsJson ?? brochure.DraftSectionsJson);
        return new PublicBrochureDto(
            brochure.Title,
            brochure.Subtitle,
            brochure.FooterText,
            brochure.ThemeKey,
            brochure.PrimaryColorHex ?? sessionContext.Tenant.PrimaryColorHex,
            brochure.AccentColorHex,
            brochure.LayoutStyle,
            brochure.ShowLogo,
            brochure.ShowPrices,
            brochure.ShowDescriptions,
            brochure.ShowDietaryBadges,
            brochure.ShowItemImages,
            brochure.UseUploadedAsset,
            brochure.UploadedAssetUrl,
            brochure.UploadedAssetContentType,
            brochure.UploadedAssetFileName,
            sessionContext.Settings?.CurrencyCode ?? "INR",
            sessionContext.Tenant.BrandDisplayName,
            sessionContext.Tenant.LogoUrl,
            sessionContext.Restaurant.Name,
            sessionContext.Branch.Name,
            sessionContext.Table.TableNumber,
            sections,
            brochure.PublishedAtUtc);
    }

    private async Task<Restaurant> EnsureRestaurantAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken) =>
        await _dbContext.Restaurants
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == restaurantId && r.TenantId == tenantId && r.IsActive, cancellationToken)
        ?? throw new NotFoundException("Restaurant", restaurantId);

    private async Task<RestaurantSettings> GetOrCreateSettingsAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken)
    {
        var settings = await _dbContext.RestaurantSettings
            .FirstOrDefaultAsync(s => s.TenantId == tenantId && s.RestaurantId == restaurantId, cancellationToken);

        if (settings is not null)
        {
            return settings;
        }

        settings = new RestaurantSettings(tenantId, restaurantId);
        _dbContext.RestaurantSettings.Add(settings);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return settings;
    }

    private async Task<MenuBrochure> GetOrCreateBrochureEntityAsync(
        Guid tenantId,
        Guid restaurantId,
        string defaultTitle,
        CancellationToken cancellationToken)
    {
        var existing = await _dbContext.MenuBrochures
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && b.RestaurantId == restaurantId, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var brochure = new MenuBrochure(tenantId, restaurantId, defaultTitle);
        _dbContext.MenuBrochures.Add(brochure);
        return brochure;
    }

    private async Task<IReadOnlyList<BrochureSectionDto>> BuildSectionsFromCatalogAsync(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        var categories = await _dbContext.MenuCategories
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.RestaurantId == restaurantId && c.IsActive)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        var items = await _dbContext.MenuItems
            .AsNoTracking()
            .Where(i => i.TenantId == tenantId && i.RestaurantId == restaurantId && i.IsActive)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Name)
            .ToListAsync(cancellationToken);

        var itemsByCategory = items.ToLookup(i => i.MenuCategoryId);

        return categories.Select((cat, idx) => new BrochureSectionDto(
            cat.Id.ToString("N"),
            cat.Name,
            cat.Description,
            cat.Id,
            idx + 1,
            itemsByCategory[cat.Id]
                .Select(i => new BrochureSectionItemDto(
                    i.Id,
                    i.Name,
                    i.Description,
                    i.BasePrice,
                    i.ImageUrl,
                    i.IsVegetarian,
                    i.IsVegan,
                    i.IsGlutenFree,
                    i.IsSpicy,
                    i.AllergenInfo,
                    i.IsActive))
                .ToList()))
            .ToList();
    }

    private static MenuBrochureDto MapDto(MenuBrochure brochure, QrDisplayMode mode) =>
        new(
            brochure.RestaurantId,
            brochure.Title,
            brochure.Subtitle,
            brochure.FooterText,
            brochure.ThemeKey,
            brochure.PrimaryColorHex,
            brochure.AccentColorHex,
            brochure.LayoutStyle,
            brochure.ShowLogo,
            brochure.ShowPrices,
            brochure.ShowDescriptions,
            brochure.ShowDietaryBadges,
            brochure.ShowItemImages,
            brochure.UseUploadedAsset,
            brochure.UploadedAssetUrl,
            brochure.UploadedAssetContentType,
            brochure.UploadedAssetFileName,
            DeserializeSections(brochure.DraftSectionsJson),
            brochure.IsPublished,
            brochure.PublishedAtUtc,
            mode.ToString(),
            brochure.UpdatedAtUtc);

    private static IReadOnlyList<BrochureSectionDto> DeserializeSections(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<BrochureSectionDto>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
