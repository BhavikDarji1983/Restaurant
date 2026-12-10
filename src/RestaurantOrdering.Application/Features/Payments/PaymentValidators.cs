using FluentValidation;
using RestaurantOrdering.Domain.Payments;

namespace RestaurantOrdering.Application.Features.Payments;

public sealed class CreateGuestPaymentIntentRequestValidator : AbstractValidator<CreateGuestPaymentIntentRequest>
{
    public CreateGuestPaymentIntentRequestValidator()
    {
        RuleFor(x => x.Method)
            .Must(m => m is PaymentMethod.Cash or PaymentMethod.OnlineRazorpay)
            .WithMessage("Guest checkout only supports Cash or OnlineRazorpay payment methods.");
    }
}

public sealed class RecordCashPaymentRequestValidator : AbstractValidator<RecordCashPaymentRequest>
{
    public RecordCashPaymentRequestValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public sealed class RefundPaymentRequestValidator : AbstractValidator<RefundPaymentRequest>
{
    public RefundPaymentRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).MaximumLength(128);
    }
}
