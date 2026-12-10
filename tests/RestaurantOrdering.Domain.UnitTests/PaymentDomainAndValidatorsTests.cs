using RestaurantOrdering.Application.Features.Payments;
using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Domain.Payments;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class PaymentDomainAndValidatorsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Payment_RejectsNonPositiveAmount()
    {
        var ex = Assert.Throws<DomainException>(() => new Payment(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            PaymentMethod.Cash,
            PaymentProviderType.Cash,
            "INR",
            0m,
            "idem-key-1234",
            "hash-1234"));

        Assert.Equal("invalid_payment_amount", ex.ErrorCode);
    }

    [Fact]
    public void MarkCaptured_And_RefundLifecycle_EnforceBalancesAndStates()
    {
        var payment = new Payment(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            PaymentMethod.OnlineRazorpay,
            PaymentProviderType.Razorpay,
            "INR",
            500.00m,
            "idem-key-5678",
            "hash-5678");

        payment.AssignProviderOrder("order_rzp_100", "created", "{}", Now);
        var changed = payment.MarkCaptured(
            "pay_rzp_100",
            Now.AddMinutes(1),
            null,
            "Razorpay Webhook",
            PaymentTransactionType.WebhookEvent,
            "evt_100",
            "{}");

        Assert.True(changed);
        Assert.Equal(PaymentState.Captured, payment.Status);
        Assert.Equal(OrderPaymentStatus.Paid, payment.ToOrderPaymentStatus());

        // Failure webhook after capture must not downgrade captured payment.
        var failChanged = payment.MarkFailed("BAD_REQ", "Late event", "pay_rzp_100", "evt_101", "{}", Now.AddMinutes(2));
        Assert.False(failChanged);
        Assert.Equal(PaymentState.Captured, payment.Status);

        // Partial refund updates status to PartiallyRefunded.
        payment.RecordRefund(
            200.00m,
            "Missing side dish",
            Guid.NewGuid(),
            "Owner",
            "rfnd_1",
            "rfnd-key-1",
            RefundStatus.Processed,
            null,
            null,
            "{}",
            Now.AddMinutes(3));

        Assert.Equal(PaymentState.PartiallyRefunded, payment.Status);
        Assert.Equal(200.00m, payment.RefundedAmount);
        Assert.Equal(OrderPaymentStatus.PartiallyRefunded, payment.ToOrderPaymentStatus());

        // Exceeding remaining 300.00 balance throws DomainException.
        var overEx = Assert.Throws<DomainException>(() => payment.RecordRefund(
            300.01m,
            "Over refund",
            Guid.NewGuid(),
            "Owner",
            "rfnd_over",
            null,
            RefundStatus.Processed,
            null,
            null,
            "{}",
            Now.AddMinutes(4)));
        Assert.Equal("refund_exceeds_balance", overEx.ErrorCode);

        // Exact remaining refund completes full refund.
        payment.RecordRefund(
            300.00m,
            "Rest of order cancelled",
            Guid.NewGuid(),
            "Owner",
            "rfnd_2",
            "rfnd-key-2",
            RefundStatus.Processed,
            null,
            null,
            "{}",
            Now.AddMinutes(5));

        Assert.Equal(PaymentState.Refunded, payment.Status);
        Assert.Equal(500.00m, payment.RefundedAmount);
        Assert.Equal(OrderPaymentStatus.Refunded, payment.ToOrderPaymentStatus());
    }

    [Fact]
    public void PaymentValidators_EnforceGuestMethodAndRefundInputs()
    {
        var createValidator = new CreateGuestPaymentIntentRequestValidator();
        Assert.True(createValidator.Validate(new CreateGuestPaymentIntentRequest(PaymentMethod.Cash)).IsValid);
        Assert.True(createValidator.Validate(new CreateGuestPaymentIntentRequest(PaymentMethod.OnlineRazorpay)).IsValid);
        Assert.False(createValidator.Validate(new CreateGuestPaymentIntentRequest(PaymentMethod.ManualCounter)).IsValid);

        var refundValidator = new RefundPaymentRequestValidator();
        Assert.False(refundValidator.Validate(new RefundPaymentRequest(0m, "Reason")).IsValid);
        Assert.False(refundValidator.Validate(new RefundPaymentRequest(10m, "")).IsValid);
        Assert.True(refundValidator.Validate(new RefundPaymentRequest(10m, "Damaged item")).IsValid);
    }
}
