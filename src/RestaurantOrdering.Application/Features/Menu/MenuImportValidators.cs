using FluentValidation;

namespace RestaurantOrdering.Application.Features.Menu;

public sealed class ConfirmMenuImportRequestValidator : AbstractValidator<ConfirmMenuImportRequest>
{
    private static readonly string[] AllowedStrategies = ["skip", "update", "create"];

    public ConfirmMenuImportRequestValidator()
    {
        RuleFor(x => x.Items)
            .NotNull()
            .NotEmpty()
            .WithMessage("Provide at least one menu item to import.")
            .Must(items => items.Count <= 500)
            .WithMessage("Cannot import more than 500 menu items at once.");

        RuleFor(x => x.DuplicateStrategy)
            .NotEmpty()
            .Must(s => AllowedStrategies.Contains(s.Trim().ToLowerInvariant(), StringComparer.Ordinal))
            .WithMessage("DuplicateStrategy must be one of: skip, update, create.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.CategoryName)
                .NotEmpty()
                .Must(v => !string.IsNullOrWhiteSpace(v))
                .WithMessage("Category name is required.")
                .MaximumLength(120);

            item.RuleFor(i => i.ItemName)
                .NotEmpty()
                .Must(v => !string.IsNullOrWhiteSpace(v))
                .WithMessage("Item name is required.")
                .MaximumLength(160);

            item.RuleFor(i => i.Price)
                .GreaterThanOrEqualTo(0m)
                .WithMessage("Price cannot be negative.");

            item.RuleFor(i => i.Description).MaximumLength(1000);
            item.RuleFor(i => i.Sku).MaximumLength(64);
            item.RuleFor(i => i.AllergenInfo).MaximumLength(500);
        });
    }
}
