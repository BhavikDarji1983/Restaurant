using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Ordering;

namespace RestaurantOrdering.Application.Features.Orders;

public sealed record SubmitOrderRequest(
    IReadOnlyList<CartLineRequest> Items,
    string? CustomerNotes = null);

public sealed record CancelOrderRequest(string? Reason = null);

public sealed record TransitionOrderStatusRequest(
    OrderStatus TargetStatus,
    string? Reason = null);

public sealed record OrderItemModifierDto(
    Guid Id,
    Guid ModifierId,
    string ModifierName,
    decimal PriceDelta);

public sealed record OrderItemDto(
    Guid Id,
    Guid MenuItemId,
    Guid? VariantId,
    string ItemName,
    string? VariantName,
    decimal UnitBasePrice,
    decimal ModifiersUnitDelta,
    decimal UnitEffectivePrice,
    int Quantity,
    decimal LineTaxAmount,
    decimal LineTotal,
    string? SpecialInstructions,
    IReadOnlyList<OrderItemModifierDto> Modifiers);

public sealed record OrderStatusHistoryDto(
    Guid Id,
    OrderStatus? FromStatus,
    OrderStatus ToStatus,
    string ActorType,
    string? ActorDisplayName,
    string? Reason,
    DateTimeOffset ChangedAtUtc);

public sealed record OrderSummaryDto(
    Guid Id,
    Guid TenantId,
    Guid BranchId,
    string OrderNumber,
    string TableNumber,
    OrderStatus Status,
    OrderPaymentStatus PaymentStatus,
    string CurrencyCode,
    decimal TotalAmount,
    int ItemCount,
    DateTimeOffset PlacedAtUtc);

public sealed record OrderDetailDto(
    Guid Id,
    Guid TenantId,
    Guid RestaurantId,
    Guid BranchId,
    Guid TableId,
    string OrderNumber,
    string TableNumber,
    OrderStatus Status,
    OrderPaymentStatus PaymentStatus,
    string CurrencyCode,
    decimal TaxRatePercent,
    decimal ServiceChargePercent,
    decimal Subtotal,
    decimal DiscountAmount,
    decimal ServiceChargeAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    string? CustomerNotes,
    DateTimeOffset PlacedAtUtc,
    DateTimeOffset? ConfirmedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? CancelledAtUtc,
    IReadOnlyList<OrderItemDto> Items,
    IReadOnlyList<OrderStatusHistoryDto> StatusHistory);

public sealed record SubmitOrderResult(OrderDetailDto Order, bool IsIdempotentReplay);

public interface IGuestOrderService
{
    Task<SubmitOrderResult> SubmitOrderAsync(
        string rawSessionToken,
        string idempotencyKey,
        SubmitOrderRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<OrderSummaryDto>> GetSessionOrdersAsync(
        string rawSessionToken,
        CancellationToken cancellationToken);

    Task<OrderDetailDto> GetSessionOrderDetailAsync(
        string rawSessionToken,
        Guid orderId,
        CancellationToken cancellationToken);

    Task<OrderDetailDto> CancelSessionOrderAsync(
        string rawSessionToken,
        Guid orderId,
        CancelOrderRequest request,
        CancellationToken cancellationToken);
}

public interface IBranchOrderService
{
    Task<PagedResultDto<OrderSummaryDto>> GetBranchOrdersAsync(
        Guid tenantId,
        Guid branchId,
        OrderStatus? status,
        string? search,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<OrderDetailDto> GetBranchOrderDetailAsync(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<OrderDetailDto>> GetKitchenQueueAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken);

    Task<OrderDetailDto> TransitionOrderStatusAsync(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        TransitionOrderStatusRequest request,
        CancellationToken cancellationToken);
}
