using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Domain.Menu;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure.Menu.Import;

public sealed class MenuImportService : IMenuImportService
{
    private static readonly string[] AllowedExtensions =
        [".xlsx", ".xls", ".csv", ".pdf", ".jpg", ".jpeg", ".png", ".webp"];

    private readonly AppDbContext _dbContext;
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly IEnumerable<IMenuImportFileParser> _parsers;
    private readonly MenuImportOptions _options;
    private readonly ILogger<MenuImportService> _logger;

    public MenuImportService(
        AppDbContext dbContext,
        ITenantScopeGuard scopeGuard,
        IEnumerable<IMenuImportFileParser> parsers,
        IOptions<MenuImportOptions> options,
        ILogger<MenuImportService> logger)
    {
        _dbContext = dbContext;
        _scopeGuard = scopeGuard;
        _parsers = parsers;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<MenuImportPreviewResponseDto> PreviewImportAsync(
        Guid tenantId,
        Guid restaurantId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);
        await EnsureRestaurantExistsAsync(tenantId, restaurantId, cancellationToken);

        if (contentLength <= 0 || contentLength > _options.MaxFileSizeBytes)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = [$"File size must be between 1 byte and {_options.MaxFileSizeBytes / (1024 * 1024)} MB."]
            });
        }

        var safeFileName = Path.GetFileName(fileName ?? string.Empty);
        var extension = Path.GetExtension(safeFileName);
        if (!AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = [$"Unsupported file format '{extension}'. Allowed formats: {string.Join(", ", AllowedExtensions)}."]
            });
        }

        var parser = _parsers.FirstOrDefault(p => p.CanHandle(extension, contentType ?? string.Empty))
            ?? throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["File"] = ["No parser is available for the uploaded file format."]
            });

        var preview = await parser.ParseAsync(content, safeFileName, contentType ?? string.Empty, contentLength, cancellationToken);

        // Annotate rows matching existing catalog items so owners can review duplicates before confirming.
        var existingCategories = await _dbContext.MenuCategories
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.RestaurantId == restaurantId)
            .Select(c => new { c.Id, c.Name })
            .ToListAsync(cancellationToken);

        var categoryNameById = existingCategories.ToDictionary(c => c.Id, c => c.Name.ToLowerInvariant());

        var existingItems = await _dbContext.MenuItems
            .AsNoTracking()
            .Where(i => i.TenantId == tenantId && i.RestaurantId == restaurantId)
            .Select(i => new { i.MenuCategoryId, i.Name, i.Sku })
            .ToListAsync(cancellationToken);

        var existingNameKeys = new HashSet<string>(
            existingItems.Select(i =>
                $"{(categoryNameById.TryGetValue(i.MenuCategoryId, out var catName) ? catName : string.Empty)}::{i.Name.ToLowerInvariant()}"),
            StringComparer.Ordinal);

        var existingSkus = new HashSet<string>(
            existingItems.Where(i => !string.IsNullOrWhiteSpace(i.Sku)).Select(i => i.Sku!.ToUpperInvariant()),
            StringComparer.Ordinal);

        var annotatedRows = preview.Rows.Select(row =>
        {
            var nameKey = $"{row.CategoryName.Trim().ToLowerInvariant()}::{row.ItemName.Trim().ToLowerInvariant()}";
            var isDup = (!string.IsNullOrWhiteSpace(row.ItemName) && existingNameKeys.Contains(nameKey)) ||
                        (!string.IsNullOrWhiteSpace(row.Sku) && existingSkus.Contains(row.Sku.Trim().ToUpperInvariant()));
            return row with { IsDuplicate = isDup };
        }).ToList();

        return preview with { Rows = annotatedRows };
    }

    public async Task<ConfirmMenuImportResultDto> ConfirmImportAsync(
        Guid tenantId,
        Guid restaurantId,
        ConfirmMenuImportRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantOwnerAsync(tenantId, cancellationToken);
        await EnsureRestaurantExistsAsync(tenantId, restaurantId, cancellationToken);

        var strategy = request.DuplicateStrategy.Trim().ToLowerInvariant();
        var warnings = new List<string>();
        var categoriesCreated = 0;
        var itemsCreated = 0;
        var itemsUpdated = 0;
        var itemsSkipped = 0;

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var categories = await _dbContext.MenuCategories
            .Where(c => c.TenantId == tenantId && c.RestaurantId == restaurantId)
            .ToListAsync(cancellationToken);

        var categoryByLowerName = categories.ToDictionary(c => c.Name.Trim().ToLowerInvariant());
        var nextCategorySort = categories.Count > 0 ? categories.Max(c => c.SortOrder) + 1 : 1;

        var existingItems = await _dbContext.MenuItems
            .Where(i => i.TenantId == tenantId && i.RestaurantId == restaurantId)
            .ToListAsync(cancellationToken);

        var itemByCatAndName = existingItems
            .GroupBy(i => (i.MenuCategoryId, Name: i.Name.Trim().ToLowerInvariant()))
            .ToDictionary(g => g.Key, g => g.First());

        var itemBySku = existingItems
            .Where(i => !string.IsNullOrWhiteSpace(i.Sku))
            .GroupBy(i => i.Sku!.Trim().ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.First());

        var nextItemSort = existingItems.Count > 0 ? existingItems.Max(i => i.SortOrder) + 1 : 1;

        foreach (var row in request.Items)
        {
            var catKey = row.CategoryName.Trim().ToLowerInvariant();
            if (!categoryByLowerName.TryGetValue(catKey, out var category))
            {
                if (!request.AutoCreateCategories)
                {
                    itemsSkipped++;
                    warnings.Add($"Skipped '{row.ItemName}' because category '{row.CategoryName}' does not exist.");
                    continue;
                }

                category = new MenuCategory(tenantId, restaurantId, row.CategoryName.Trim(), sortOrder: nextCategorySort++);
                _dbContext.MenuCategories.Add(category);
                await _dbContext.SaveChangesAsync(cancellationToken);
                categoryByLowerName[catKey] = category;
                categoriesCreated++;
            }

            var normalizedItemName = row.ItemName.Trim().ToLowerInvariant();
            var normalizedSku = string.IsNullOrWhiteSpace(row.Sku) ? null : row.Sku.Trim().ToUpperInvariant();

            MenuItem? existing = null;
            if (normalizedSku is not null && itemBySku.TryGetValue(normalizedSku, out var bySku))
            {
                existing = bySku;
            }
            else if (itemByCatAndName.TryGetValue((category.Id, normalizedItemName), out var byName))
            {
                existing = byName;
            }

            if (existing is not null && strategy != "create")
            {
                if (strategy == "skip")
                {
                    itemsSkipped++;
                    continue;
                }

                existing.Update(
                    category.Id,
                    row.ItemName,
                    row.Price,
                    row.Description,
                    normalizedSku ?? existing.Sku,
                    row.IsVegetarian,
                    row.IsVegan,
                    row.IsGlutenFree,
                    row.IsSpicy,
                    row.AllergenInfo,
                    existing.SortOrder,
                    row.IsAvailable);

                if (normalizedSku is not null)
                {
                    itemBySku[normalizedSku] = existing;
                }

                itemByCatAndName[(category.Id, normalizedItemName)] = existing;
                itemsUpdated++;
                continue;
            }

            var newItem = new MenuItem(
                tenantId,
                restaurantId,
                category.Id,
                row.ItemName,
                row.Price,
                row.Description,
                normalizedSku,
                row.IsVegetarian,
                row.IsVegan,
                row.IsGlutenFree,
                row.IsSpicy,
                row.AllergenInfo,
                nextItemSort++);

            if (!row.IsAvailable)
            {
                newItem.Update(
                    category.Id,
                    newItem.Name,
                    newItem.BasePrice,
                    newItem.Description,
                    newItem.Sku,
                    newItem.IsVegetarian,
                    newItem.IsVegan,
                    newItem.IsGlutenFree,
                    newItem.IsSpicy,
                    newItem.AllergenInfo,
                    newItem.SortOrder,
                    isActive: false);
            }

            _dbContext.MenuItems.Add(newItem);
            itemByCatAndName[(category.Id, normalizedItemName)] = newItem;
            if (normalizedSku is not null)
            {
                itemBySku[normalizedSku] = newItem;
            }

            itemsCreated++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Menu import confirmed for restaurant {RestaurantId}: {CategoriesCreated} categories created, {ItemsCreated} created, {ItemsUpdated} updated, {ItemsSkipped} skipped",
            restaurantId,
            categoriesCreated,
            itemsCreated,
            itemsUpdated,
            itemsSkipped);

        return new ConfirmMenuImportResultDto(
            categoriesCreated,
            itemsCreated,
            itemsUpdated,
            itemsSkipped,
            warnings);
    }

    private async Task EnsureRestaurantExistsAsync(Guid tenantId, Guid restaurantId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Restaurants
            .AsNoTracking()
            .AnyAsync(r => r.Id == restaurantId && r.TenantId == tenantId && r.IsActive, cancellationToken);

        if (!exists)
        {
            throw new NotFoundException("Restaurant", restaurantId);
        }
    }
}
