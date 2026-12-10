using RestaurantOrdering.Domain.Ordering;

namespace RestaurantOrdering.Application.Features.Orders;

public sealed record OrderRealtimeEventDto(
    Guid OrderId,
    Guid TenantId,
    Guid BranchId,
    string OrderNumber,
    string TableNumber,
    OrderStatus Status,
    decimal TotalAmount,
    DateTimeOffset PlacedAtUtc,
    DateTimeOffset ChangedAtUtc);

public interface IOrderRealtimeNotifier
{
    Task NotifyOrderCreatedAsync(
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken);

    Task NotifyOrderStatusChangedAsync(
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken);
}
