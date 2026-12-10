using FluentValidation;

namespace RestaurantOrdering.Application.Features.PublicOrdering;

public sealed class ValidateCartRequestValidator : AbstractValidator<ValidateCartRequest>
{
    public ValidateCartRequestValidator()
    {
        RuleFor(x => x.Items)
            .NotNull()
            .Must(items => items.Count <= 100)
            .WithMessage("Cart cannot contain more than 100 line items.");

        RuleForEach(x => x.Items).ChildRules(line =>
        {
            line.RuleFor(l => l.MenuItemId).NotEmpty();
            line.RuleFor(l => l.Quantity).InclusiveBetween(1, 50);
            line.RuleFor(l => l.SpecialInstructions).MaximumLength(250);
            line.RuleFor(l => l.ModifierIds).NotNull();
        });
    }
}
