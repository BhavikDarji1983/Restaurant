using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Ordering;

namespace RestaurantOrdering.Domain.Payments;

public sealed class Payment : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid OrderId { get; private set; }

    public PaymentMethod Method { get; private set; }
    public PaymentProviderType Provider { get; private set; }
    public PaymentState Status { get; private set; } = PaymentState.Pending;

    public string CurrencyCode { get; private set; } = "INR";
    public decimal Amount { get; private set; }
    public decimal RefundedAmount { get; private set; }

    public string IdempotencyKey { get; private set; } = string.Empty;
    public string RequestPayloadHash { get; private set; } = string.Empty;

    public string? ProviderOrderId { get; private set; }
    public string? ProviderPaymentId { get; private set; }
    public string? FailureCode { get; private set; }
    public string? FailureReason { get; private set; }
    public string? Notes { get; private set; }

    public DateTimeOffset? PaidAtUtc { get; private set; }
    public Guid? RecordedByUserId { get; private set; }
    public string? RecordedByDisplayName { get; private set; }

    public ICollection<PaymentTransaction> Transactions { get; private set; } = new List<PaymentTransaction>();
    public ICollection<Refund> Refunds { get; private set; } = new List<Refund>();

    private Payment()
    {
    }

    public Payment(
        Guid tenantId,
        Guid restaurantId,
        Guid restaurantBranchId,
        Guid orderId,
        PaymentMethod method,
        PaymentProviderType provider,
        string currencyCode,
        decimal amount,
        string idempotencyKey,
        string requestPayloadHash,
        string? notes = null)
    {
        if (tenantId == Guid.Empty || restaurantId == Guid.Empty || restaurantBranchId == Guid.Empty || orderId == Guid.Empty)
        {
            throw new DomainException("invalid_payment_scope", "Tenant, restaurant, branch, and order IDs are required.");
        }

        if (amount <= 0m)
        {
            throw new DomainException("invalid_payment_amount", "Payment amount must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
        {
            throw new DomainException("invalid_currency_code", "Currency code must be a 3-letter ISO code.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey) || string.IsNullOrWhiteSpace(requestPayloadHash))
        {
            throw new DomainException("invalid_payment_idempotency", "IdempotencyKey and RequestPayloadHash are required.");
        }

        TenantId = tenantId;
        RestaurantId = restaurantId;
        RestaurantBranchId = restaurantBranchId;
        OrderId = orderId;
        Method = method;
        Provider = provider;
        Status = PaymentState.Pending;
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        RefundedAmount = 0m;
        IdempotencyKey = idempotencyKey.Trim();
        RequestPayloadHash = requestPayloadHash;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void AssignProviderOrder(
        string providerOrderId,
        string? providerStatus,
        string? rawPayloadJson,
        DateTimeOffset utcNow)
    {
        if (string.IsNullOrWhiteSpace(providerOrderId))
        {
            throw new DomainException("invalid_provider_order", "Provider order identifier cannot be empty.");
        }

        ProviderOrderId = providerOrderId.Trim();
        SetUpdated(utcNow);

        Transactions.Add(new PaymentTransaction(
            TenantId,
            Id,
            OrderId,
            Provider,
            PaymentTransactionType.CreateOrder,
            null,
            ProviderOrderId,
            Amount,
            CurrencyCode,
            string.IsNullOrWhiteSpace(providerStatus) ? "created" : providerStatus.Trim(),
            rawPayloadJson,
            utcNow));
    }

    public PaymentTransaction RecordIntentPending(string statusLabel, string? rawPayloadJson, DateTimeOffset utcNow)
    {
        var tx = new PaymentTransaction(
            TenantId,
            Id,
            OrderId,
            Provider,
            PaymentTransactionType.CreateOrder,
            null,
            ProviderOrderId,
            Amount,
            CurrencyCode,
            statusLabel,
            rawPayloadJson,
            utcNow);

        Transactions.Add(tx);
        return tx;
    }

    public bool MarkCaptured(
        string? providerPaymentId,
        DateTimeOffset paidAtUtc,
        Guid? actorUserId,
        string? actorDisplayName,
        PaymentTransactionType transactionType,
        string? providerEventId,
        string? rawPayloadJson)
    {
        if (Status is PaymentState.Refunded or PaymentState.Cancelled)
        {
            throw new DomainException(
                "invalid_payment_transition",
                $"Cannot mark payment in '{Status}' status as captured.");
        }

        var normalizedPaymentId = string.IsNullOrWhiteSpace(providerPaymentId) ? null : providerPaymentId.Trim();
        var stateChanged = Status is PaymentState.Pending or PaymentState.Authorized or PaymentState.Failed;

        if (stateChanged)
        {
            Status = PaymentState.Captured;
            PaidAtUtc ??= paidAtUtc;
            FailureCode = null;
            FailureReason = null;
        }

        if (normalizedPaymentId is not null)
        {
            ProviderPaymentId ??= normalizedPaymentId;
        }

        if (actorUserId.HasValue)
        {
            RecordedByUserId ??= actorUserId;
        }

        if (!string.IsNullOrWhiteSpace(actorDisplayName))
        {
            RecordedByDisplayName ??= actorDisplayName.Trim();
        }

        SetUpdated(paidAtUtc);

        Transactions.Add(new PaymentTransaction(
            TenantId,
            Id,
            OrderId,
            Provider,
            transactionType,
            providerEventId,
            normalizedPaymentId ?? ProviderOrderId,
            Amount,
            CurrencyCode,
            "captured",
            rawPayloadJson,
            paidAtUtc));

        return stateChanged;
    }

    public bool MarkFailed(
        string? failureCode,
        string? failureReason,
        string? providerPaymentId,
        string? providerEventId,
        string? rawPayloadJson,
        DateTimeOffset utcNow)
    {
        var normalizedPaymentId = string.IsNullOrWhiteSpace(providerPaymentId) ? null : providerPaymentId.Trim();
        var isAlreadyCaptured = Status is PaymentState.Captured or PaymentState.PartiallyRefunded or PaymentState.Refunded;

        if (!isAlreadyCaptured)
        {
            Status = PaymentState.Failed;
            FailureCode = string.IsNullOrWhiteSpace(failureCode) ? "payment_failed" : failureCode.Trim();
            FailureReason = string.IsNullOrWhiteSpace(failureReason) ? "Payment failed." : failureReason.Trim();
            ProviderPaymentId ??= normalizedPaymentId;
            SetUpdated(utcNow);
        }

        Transactions.Add(new PaymentTransaction(
            TenantId,
            Id,
            OrderId,
            Provider,
            PaymentTransactionType.Failure,
            providerEventId,
            normalizedPaymentId ?? ProviderOrderId,
            Amount,
            CurrencyCode,
            "failed",
            rawPayloadJson,
            utcNow));

        return !isAlreadyCaptured;
    }

    public Refund RecordRefund(
        decimal amount,
        string reason,
        Guid? actorUserId,
        string? actorDisplayName,
        string? providerRefundId,
        string? idempotencyKey,
        RefundStatus refundStatus,
        string? failureReason,
        string? providerEventId,
        string? rawPayloadJson,
        DateTimeOffset utcNow)
    {
        if (Status is not (PaymentState.Captured or PaymentState.PartiallyRefunded))
        {
            throw new DomainException(
                "payment_not_refundable",
                $"Cannot refund payment in '{Status}' state. Only captured or partially refunded payments can be refunded.");
        }

        var normalizedAmount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (normalizedAmount <= 0m)
        {
            throw new DomainException("invalid_refund_amount", "Refund amount must be greater than zero.");
        }

        var remaining = decimal.Round(Amount - RefundedAmount, 2, MidpointRounding.AwayFromZero);
        if (normalizedAmount > remaining)
        {
            throw new DomainException(
                "refund_exceeds_balance",
                $"Refund amount {normalizedAmount:0.00} exceeds remaining captured balance {remaining:0.00}.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("invalid_refund_reason", "Refund reason is required.");
        }

        var refund = new Refund(
            TenantId,
            Id,
            OrderId,
            Provider,
            providerRefundId,
            idempotencyKey,
            normalizedAmount,
            CurrencyCode,
            refundStatus,
            reason,
            failureReason,
            actorUserId,
            actorDisplayName,
            refundStatus == RefundStatus.Processed ? utcNow : null);

        Refunds.Add(refund);

        if (refundStatus == RefundStatus.Processed)
        {
            RefundedAmount = decimal.Round(RefundedAmount + normalizedAmount, 2, MidpointRounding.AwayFromZero);
            Status = RefundedAmount >= Amount ? PaymentState.Refunded : PaymentState.PartiallyRefunded;
        }

        SetUpdated(utcNow);

        Transactions.Add(new PaymentTransaction(
            TenantId,
            Id,
            OrderId,
            Provider,
            PaymentTransactionType.Refund,
            providerEventId,
            string.IsNullOrWhiteSpace(providerRefundId) ? ProviderPaymentId : providerRefundId.Trim(),
            normalizedAmount,
            CurrencyCode,
            refundStatus.ToString().ToLowerInvariant(),
            rawPayloadJson,
            utcNow));

        return refund;
    }

    public OrderPaymentStatus ToOrderPaymentStatus() =>
        Status switch
        {
            PaymentState.Pending or PaymentState.Authorized => OrderPaymentStatus.Pending,
            PaymentState.Captured => OrderPaymentStatus.Paid,
            PaymentState.PartiallyRefunded => OrderPaymentStatus.PartiallyRefunded,
            PaymentState.Refunded => OrderPaymentStatus.Refunded,
            PaymentState.Failed => OrderPaymentStatus.Failed,
            PaymentState.Cancelled => OrderPaymentStatus.Unpaid,
            _ => OrderPaymentStatus.Unpaid
        };
}

public sealed class PaymentTransaction : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid PaymentId { get; private set; }
    public Guid OrderId { get; private set; }
    public PaymentProviderType Provider { get; private set; }
    public PaymentTransactionType Type { get; private set; }
    public string? ProviderEventId { get; private set; }
    public string? ProviderReferenceId { get; private set; }
    public decimal Amount { get; private set; }
    public string CurrencyCode { get; private set; } = "INR";
    public string Status { get; private set; } = string.Empty;
    public string? RawPayloadJson { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }

    private PaymentTransaction()
    {
    }

    public PaymentTransaction(
        Guid tenantId,
        Guid paymentId,
        Guid orderId,
        PaymentProviderType provider,
        PaymentTransactionType type,
        string? providerEventId,
        string? providerReferenceId,
        decimal amount,
        string currencyCode,
        string status,
        string? rawPayloadJson,
        DateTimeOffset occurredAtUtc)
    {
        TenantId = tenantId;
        PaymentId = paymentId;
        OrderId = orderId;
        Provider = provider;
        Type = type;
        ProviderEventId = string.IsNullOrWhiteSpace(providerEventId) ? null : providerEventId.Trim();
        ProviderReferenceId = string.IsNullOrWhiteSpace(providerReferenceId) ? null : providerReferenceId.Trim();
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        Status = status.Trim();
        RawPayloadJson = string.IsNullOrWhiteSpace(rawPayloadJson) ? null : rawPayloadJson;
        OccurredAtUtc = occurredAtUtc;
    }
}

public sealed class Refund : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid PaymentId { get; private set; }
    public Guid OrderId { get; private set; }
    public PaymentProviderType Provider { get; private set; }
    public string? ProviderRefundId { get; private set; }
    public string? IdempotencyKey { get; private set; }
    public decimal Amount { get; private set; }
    public string CurrencyCode { get; private set; } = "INR";
    public RefundStatus Status { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string? FailureReason { get; private set; }
    public Guid? RequestedByUserId { get; private set; }
    public string? RequestedByDisplayName { get; private set; }
    public DateTimeOffset? ProcessedAtUtc { get; private set; }

    private Refund()
    {
    }

    public Refund(
        Guid tenantId,
        Guid paymentId,
        Guid orderId,
        PaymentProviderType provider,
        string? providerRefundId,
        string? idempotencyKey,
        decimal amount,
        string currencyCode,
        RefundStatus status,
        string reason,
        string? failureReason,
        Guid? requestedByUserId,
        string? requestedByDisplayName,
        DateTimeOffset? processedAtUtc)
    {
        TenantId = tenantId;
        PaymentId = paymentId;
        OrderId = orderId;
        Provider = provider;
        ProviderRefundId = string.IsNullOrWhiteSpace(providerRefundId) ? null : providerRefundId.Trim();
        IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        Status = status;
        Reason = reason.Trim();
        FailureReason = string.IsNullOrWhiteSpace(failureReason) ? null : failureReason.Trim();
        RequestedByUserId = requestedByUserId;
        RequestedByDisplayName = string.IsNullOrWhiteSpace(requestedByDisplayName) ? null : requestedByDisplayName.Trim();
        ProcessedAtUtc = processedAtUtc;
    }
}
