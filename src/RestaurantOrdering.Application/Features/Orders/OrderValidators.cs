using FluentValidation;
using RestaurantOrdering.Application.Features.PublicOrdering;

namespace RestaurantOrdering.Application.Features.Orders;

public sealed class SubmitOrderRequestValidator : AbstractValidator<SubmitOrderRequest>
{
    public SubmitOrderRequestValidator()
    {
        RuleFor(x => x.Items)
            .NotNull()
            .NotEmpty()
            .WithMessage("Order must contain at least one item.")
            .Must(items => items.Count <= 100)
            .WithMessage("Order cannot contain more than 100 line items.");

        RuleFor(x => x.CustomerNotes).MaximumLength(500);

        RuleForEach(x => x.Items).ChildRules(line =>
        {
            line.RuleFor(l => l.MenuItemId).NotEmpty();
            line.RuleFor(l => l.Quantity).InclusiveBetween(1, 50);
            line.RuleFor(l => l.SpecialInstructions).MaximumLength(250);
            line.RuleFor(l => l.ModifierIds).NotNull();
        });
    }
}

public sealed class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
{
    public CancelOrderRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class TransitionOrderStatusRequestValidator : AbstractValidator<TransitionOrderStatusRequest>
{
    public TransitionOrderStatusRequestValidator()
    {
        RuleFor(x => x.TargetStatus).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
