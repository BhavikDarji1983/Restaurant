using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Payments;

namespace RestaurantOrdering.Application.Features.Payments;

public sealed record CreateGuestPaymentIntentRequest(PaymentMethod Method);

public sealed record RecordCashPaymentRequest(string? Notes = null);

public sealed record RefundPaymentRequest(
    decimal Amount,
    string Reason,
    string? IdempotencyKey = null);

public sealed record PaymentCheckoutPayloadDto(
    string Provider,
    string? ProviderOrderId,
    string? KeyId,
    long AmountSubunits,
    string CurrencyCode,
    string OrderNumber,
    string Description);

public sealed record PaymentTransactionDto(
    Guid Id,
    PaymentProviderType Provider,
    PaymentTransactionType Type,
    string? ProviderEventId,
    string? ProviderReferenceId,
    decimal Amount,
    string CurrencyCode,
    string Status,
    DateTimeOffset OccurredAtUtc);

public sealed record RefundDto(
    Guid Id,
    PaymentProviderType Provider,
    string? ProviderRefundId,
    decimal Amount,
    string CurrencyCode,
    RefundStatus Status,
    string Reason,
    string? FailureReason,
    string? RequestedByDisplayName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ProcessedAtUtc);

public sealed record PaymentDto(
    Guid Id,
    Guid OrderId,
    string OrderNumber,
    PaymentMethod Method,
    PaymentProviderType Provider,
    PaymentState Status,
    string CurrencyCode,
    decimal Amount,
    decimal RefundedAmount,
    string? ProviderOrderId,
    string? ProviderPaymentId,
    string? FailureCode,
    string? FailureReason,
    string? Notes,
    string? RecordedByDisplayName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? PaidAtUtc,
    PaymentCheckoutPayloadDto? Checkout,
    IReadOnlyList<PaymentTransactionDto> Transactions,
    IReadOnlyList<RefundDto> Refunds);

public sealed record CreatePaymentResult(PaymentDto Payment, bool IsIdempotentReplay);

public sealed record WebhookProcessingResult(
    bool Accepted,
    bool AlreadyProcessed,
    string EventName,
    string? ProviderOrderId,
    string? ProviderPaymentId,
    Guid? PaymentId);

public sealed record GatewayCreateOrderRequest(
    Guid OrderId,
    Guid TenantId,
    Guid BranchId,
    string OrderNumber,
    decimal Amount,
    string CurrencyCode,
    string Receipt);

public sealed record GatewayCreateOrderResult(
    string ProviderOrderId,
    string? PublicKeyId,
    long AmountSubunits,
    string Status,
    string RawPayloadJson);

public sealed record GatewayRefundRequest(
    string ProviderPaymentId,
    decimal Amount,
    string CurrencyCode,
    string Reason,
    string? IdempotencyKey);

public sealed record GatewayRefundResult(
    string ProviderRefundId,
    RefundStatus Status,
    string RawPayloadJson,
    string? FailureReason = null);

public sealed record ParsedWebhookEvent(
    string EventId,
    string EventName,
    string? ProviderOrderId,
    string? ProviderPaymentId,
    string? ProviderRefundId,
    decimal? Amount,
    string? CurrencyCode,
    string? ErrorCode,
    string? ErrorDescription,
    string? RefundReason,
    string SanitizedPayloadJson);

public interface IPaymentGateway
{
    PaymentProviderType ProviderType { get; }
    bool IsConfigured { get; }
    string? PublicKeyId { get; }

    Task<GatewayCreateOrderResult> CreateOrderAsync(
        GatewayCreateOrderRequest request,
        CancellationToken cancellationToken);

    Task<GatewayRefundResult> CreateRefundAsync(
        GatewayRefundRequest request,
        CancellationToken cancellationToken);

    ParsedWebhookEvent VerifyAndParseWebhook(
        string rawBody,
        IReadOnlyDictionary<string, string> headers);
}

public interface IGuestPaymentService
{
    Task<CreatePaymentResult> CreatePaymentIntentAsync(
        string rawSessionToken,
        Guid orderId,
        string idempotencyKey,
        CreateGuestPaymentIntentRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PaymentDto>> GetSessionOrderPaymentsAsync(
        string rawSessionToken,
        Guid orderId,
        CancellationToken cancellationToken);
}

public interface IBranchPaymentService
{
    Task<PagedResultDto<PaymentDto>> GetBranchPaymentsAsync(
        Guid tenantId,
        Guid branchId,
        PaymentState? status,
        PaymentMethod? method,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PaymentDto>> GetOrderPaymentsAsync(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        CancellationToken cancellationToken);

    Task<CreatePaymentResult> RecordCashPaymentAsync(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        string? idempotencyKey,
        RecordCashPaymentRequest request,
        CancellationToken cancellationToken);

    Task<PaymentDto> RefundPaymentAsync(
        Guid tenantId,
        Guid branchId,
        Guid paymentId,
        RefundPaymentRequest request,
        CancellationToken cancellationToken);
}

public interface IPaymentWebhookService
{
    Task<WebhookProcessingResult> ProcessWebhookAsync(
        PaymentProviderType provider,
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken);
}
