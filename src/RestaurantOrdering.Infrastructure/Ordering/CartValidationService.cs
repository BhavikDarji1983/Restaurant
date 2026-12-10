using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tables;

namespace RestaurantOrdering.Infrastructure.Ordering;

public sealed class CartValidationService : ICartValidationService
{
    private readonly AppDbContext _dbContext;
    private readonly IGuestSessionResolver _sessionResolver;

    public CartValidationService(AppDbContext dbContext, IGuestSessionResolver sessionResolver)
    {
        _dbContext = dbContext;
        _sessionResolver = sessionResolver;
    }

    public async Task<ValidatedCartResponseDto> ValidateCartAsync(
        string rawSessionToken,
        ValidateCartRequest request,
        CancellationToken cancellationToken)
    {
        var context = await _sessionResolver.ResolveActiveSessionAsync(
            rawSessionToken,
            touchSession: false,
            cancellationToken);

        var currencyCode = context.Settings?.CurrencyCode ?? "INR";
        var taxRate = context.Settings?.TaxRatePercent ?? 0m;
        var serviceChargeRate = context.Settings?.ServiceChargePercent ?? 0m;

        if (request.Items.Count == 0)
        {
            return new ValidatedCartResponseDto(
                currencyCode,
                taxRate,
                serviceChargeRate,
                0m,
                0m,
                0m,
                0m,
                IsValid: true,
                [],
                []);
        }

        var itemIds = request.Items.Select(i => i.MenuItemId).Distinct().ToArray();

        var items = await _dbContext.MenuItems
            .AsNoTracking()
            .Where(i =>
                itemIds.Contains(i.Id) &&
                i.TenantId == context.Tenant.Id &&
                i.RestaurantId == context.Restaurant.Id)
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var availabilities = await _dbContext.MenuItemAvailabilities
            .AsNoTracking()
            .Where(a => a.RestaurantBranchId == context.Branch.Id && itemIds.Contains(a.MenuItemId))
            .ToDictionaryAsync(a => a.MenuItemId, cancellationToken);

        var variants = await _dbContext.MenuItemVariants
            .AsNoTracking()
            .Where(v => itemIds.Contains(v.MenuItemId) && v.IsActive)
            .ToListAsync(cancellationToken);

        var modifierGroups = await _dbContext.MenuItemModifierGroups
            .AsNoTracking()
            .Where(g => itemIds.Contains(g.MenuItemId) && g.IsActive)
            .ToListAsync(cancellationToken);

        var groupIds = modifierGroups.Select(g => g.Id).ToArray();
        var modifiers = groupIds.Length == 0
            ? []
            : await _dbContext.MenuItemModifiers
                .AsNoTracking()
                .Where(m => groupIds.Contains(m.ModifierGroupId) && m.IsActive)
                .ToListAsync(cancellationToken);

        var variantsByItem = variants.ToLookup(v => v.MenuItemId);
        var groupsByItem = modifierGroups.ToLookup(g => g.MenuItemId);
        var modifiersByGroup = modifiers.ToLookup(m => m.ModifierGroupId);
        var modifierById = modifiers.ToDictionary(m => m.Id);

        var totalQuantityPerItem = request.Items
            .GroupBy(l => l.MenuItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        var validatedLines = new List<ValidatedCartLineDto>(request.Items.Count);
        var issues = new List<ValidatedCartIssueDto>();
        var pricingInputs = new List<PricingLineInput>();

        for (var index = 0; index < request.Items.Count; index++)
        {
            var line = request.Items[index];

            if (!items.TryGetValue(line.MenuItemId, out var menuItem) || !menuItem.IsActive)
            {
                issues.Add(new ValidatedCartIssueDto(
                    index,
                    line.MenuItemId,
                    "item_unavailable",
                    "Menu item does not exist or is no longer active."));
                continue;
            }

            availabilities.TryGetValue(menuItem.Id, out var avail);
            var isAvailable = avail is null ||
                (avail.IsAvailable && (!avail.DailyStockLimit.HasValue || avail.DailyStockLimit.Value > 0));
            var unavailableReason = avail?.UnavailableReason;

            if (!isAvailable)
            {
                issues.Add(new ValidatedCartIssueDto(
                    index,
                    menuItem.Id,
                    "item_sold_out",
                    unavailableReason ?? $"'{menuItem.Name}' is currently unavailable at this branch."));
            }
            else if (avail?.DailyStockLimit is int stockLimit &&
                     totalQuantityPerItem[menuItem.Id] > stockLimit)
            {
                isAvailable = false;
                unavailableReason = $"Only {stockLimit} remaining today.";
                issues.Add(new ValidatedCartIssueDto(
                    index,
                    menuItem.Id,
                    "insufficient_stock",
                    $"Requested quantity exceeds remaining branch stock ({stockLimit}) for '{menuItem.Name}'."));
            }

            decimal unitBasePrice;
            Guid? resolvedVariantId = null;
            string? resolvedVariantName = null;
            var itemVariants = variantsByItem[menuItem.Id].ToList();

            if (line.VariantId.HasValue)
            {
                var matchedVariant = itemVariants.FirstOrDefault(v => v.Id == line.VariantId.Value);
                if (matchedVariant is null)
                {
                    issues.Add(new ValidatedCartIssueDto(
                        index,
                        menuItem.Id,
                        "invalid_variant",
                        $"Selected variant is invalid or inactive for '{menuItem.Name}'."));
                    unitBasePrice = avail?.BranchPriceOverride ?? menuItem.BasePrice;
                }
                else
                {
                    resolvedVariantId = matchedVariant.Id;
                    resolvedVariantName = matchedVariant.Name;
                    unitBasePrice = matchedVariant.Price;
                }
            }
            else
            {
                var defaultVariant = itemVariants.FirstOrDefault(v => v.IsDefault);
                if (defaultVariant is not null)
                {
                    resolvedVariantId = defaultVariant.Id;
                    resolvedVariantName = defaultVariant.Name;
                    unitBasePrice = defaultVariant.Price;
                }
                else
                {
                    unitBasePrice = avail?.BranchPriceOverride ?? menuItem.BasePrice;
                }
            }

            var distinctModifierIds = line.ModifierIds.Distinct().ToArray();
            var itemGroups = groupsByItem[menuItem.Id].ToList();
            var validItemGroupIds = itemGroups.Select(g => g.Id).ToHashSet();

            var validatedModifiers = new List<ValidatedCartModifierDto>();
            foreach (var modId in distinctModifierIds)
            {
                if (!modifierById.TryGetValue(modId, out var mod) || !validItemGroupIds.Contains(mod.ModifierGroupId))
                {
                    issues.Add(new ValidatedCartIssueDto(
                        index,
                        menuItem.Id,
                        "invalid_modifier",
                        $"Selected modifier '{modId}' does not belong to '{menuItem.Name}'."));
                    continue;
                }

                validatedModifiers.Add(new ValidatedCartModifierDto(mod.Id, mod.Name, mod.PriceDelta));
            }

            foreach (var group in itemGroups)
            {
                var groupModifierIds = modifiersByGroup[group.Id].Select(m => m.Id).ToHashSet();
                var selectedCount = distinctModifierIds.Count(id => groupModifierIds.Contains(id));

                if ((group.IsRequired && selectedCount < Math.Max(1, group.MinSelections)) ||
                    selectedCount < group.MinSelections)
                {
                    issues.Add(new ValidatedCartIssueDto(
                        index,
                        menuItem.Id,
                        "modifier_min_not_met",
                        $"'{menuItem.Name}' requires at least {Math.Max(group.MinSelections, group.IsRequired ? 1 : 0)} selection(s) in '{group.Name}'."));
                }

                if (selectedCount > group.MaxSelections)
                {
                    issues.Add(new ValidatedCartIssueDto(
                        index,
                        menuItem.Id,
                        "modifier_max_exceeded",
                        $"'{menuItem.Name}' allows at most {group.MaxSelections} selection(s) in '{group.Name}'."));
                }
            }

            var modifiersUnitDelta = validatedModifiers.Sum(m => m.PriceDelta);
            var unitEffectivePrice = decimal.Round(unitBasePrice + modifiersUnitDelta, 2, MidpointRounding.AwayFromZero);
            var lineTotal = OrderPricingCalculator.CalculateLineTotal(unitBasePrice, modifiersUnitDelta, line.Quantity);

            if (isAvailable)
            {
                pricingInputs.Add(new PricingLineInput(unitBasePrice, modifiersUnitDelta, line.Quantity));
            }

            validatedLines.Add(new ValidatedCartLineDto(
                index,
                menuItem.Id,
                menuItem.Name,
                resolvedVariantId,
                resolvedVariantName,
                unitBasePrice,
                modifiersUnitDelta,
                unitEffectivePrice,
                line.Quantity,
                lineTotal,
                isAvailable,
                unavailableReason,
                string.IsNullOrWhiteSpace(line.SpecialInstructions) ? null : line.SpecialInstructions.Trim(),
                validatedModifiers));
        }

        var totals = OrderPricingCalculator.CalculateTotals(pricingInputs, taxRate, serviceChargeRate);

        return new ValidatedCartResponseDto(
            currencyCode,
            taxRate,
            serviceChargeRate,
            totals.Subtotal,
            totals.ServiceChargeAmount,
            totals.TaxAmount,
            totals.TotalAmount,
            IsValid: issues.Count == 0 && validatedLines.Count > 0,
            validatedLines,
            issues);
    }
}
