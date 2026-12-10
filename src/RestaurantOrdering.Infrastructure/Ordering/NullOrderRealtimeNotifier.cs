using RestaurantOrdering.Application.Features.Orders;

namespace RestaurantOrdering.Infrastructure.Ordering;

internal sealed class NullOrderRealtimeNotifier : IOrderRealtimeNotifier
{
    public Task NotifyOrderCreatedAsync(
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken) => Task.CompletedTask;

    public Task NotifyOrderStatusChangedAsync(
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken) => Task.CompletedTask;

    public Task NotifyOrderPaymentUpdatedAsync(
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
