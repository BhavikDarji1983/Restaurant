using FluentValidation;

namespace RestaurantOrdering.Application.Features.Menu;

public sealed class CreateMenuCategoryRequestValidator : AbstractValidator<CreateMenuCategoryRequest>
{
    public CreateMenuCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class UpdateMenuCategoryRequestValidator : AbstractValidator<UpdateMenuCategoryRequest>
{
    public UpdateMenuCategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class CreateMenuItemRequestValidator : AbstractValidator<CreateMenuItemRequest>
{
    public CreateMenuItemRequestValidator()
    {
        RuleFor(x => x.MenuCategoryId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(1_000_000m);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Sku).MaximumLength(64);
        RuleFor(x => x.AllergenInfo).MaximumLength(500);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class UpdateMenuItemRequestValidator : AbstractValidator<UpdateMenuItemRequest>
{
    public UpdateMenuItemRequestValidator()
    {
        RuleFor(x => x.MenuCategoryId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(1_000_000m);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.Sku).MaximumLength(64);
        RuleFor(x => x.AllergenInfo).MaximumLength(500);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class CreateMenuItemVariantRequestValidator : AbstractValidator<CreateMenuItemVariantRequest>
{
    public CreateMenuItemVariantRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(1_000_000m);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class UpdateMenuItemVariantRequestValidator : AbstractValidator<UpdateMenuItemVariantRequest>
{
    public UpdateMenuItemVariantRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(1_000_000m);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class CreateModifierGroupRequestValidator : AbstractValidator<CreateModifierGroupRequest>
{
    public CreateModifierGroupRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.MinSelections).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxSelections).GreaterThanOrEqualTo(1);
        RuleFor(x => x).Must(x => x.MinSelections <= x.MaxSelections)
            .WithMessage("MinSelections cannot exceed MaxSelections.");
        RuleFor(x => x).Must(x => !x.IsRequired || x.MinSelections >= 1)
            .WithMessage("Required modifier groups must have MinSelections >= 1.");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class UpdateModifierGroupRequestValidator : AbstractValidator<UpdateModifierGroupRequest>
{
    public UpdateModifierGroupRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.MinSelections).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxSelections).GreaterThanOrEqualTo(1);
        RuleFor(x => x).Must(x => x.MinSelections <= x.MaxSelections)
            .WithMessage("MinSelections cannot exceed MaxSelections.");
        RuleFor(x => x).Must(x => !x.IsRequired || x.MinSelections >= 1)
            .WithMessage("Required modifier groups must have MinSelections >= 1.");
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class CreateModifierRequestValidator : AbstractValidator<CreateModifierRequest>
{
    public CreateModifierRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.PriceDelta).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(1_000_000m);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class UpdateModifierRequestValidator : AbstractValidator<UpdateModifierRequest>
{
    public UpdateModifierRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.PriceDelta).GreaterThanOrEqualTo(0m).LessThanOrEqualTo(1_000_000m);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10000);
    }
}

public sealed class UpdateBranchMenuItemAvailabilityRequestValidator : AbstractValidator<UpdateBranchMenuItemAvailabilityRequest>
{
    public UpdateBranchMenuItemAvailabilityRequestValidator()
    {
        RuleFor(x => x.DailyStockLimit).GreaterThanOrEqualTo(0).When(x => x.DailyStockLimit.HasValue);
        RuleFor(x => x.BranchPriceOverride)
            .GreaterThanOrEqualTo(0m)
            .LessThanOrEqualTo(1_000_000m)
            .When(x => x.BranchPriceOverride.HasValue);
        RuleFor(x => x.UnavailableReason).MaximumLength(200);
    }
}
