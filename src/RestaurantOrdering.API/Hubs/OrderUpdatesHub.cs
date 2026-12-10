using Microsoft.AspNetCore.SignalR;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Infrastructure.Tables;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.API.Hubs;

public sealed class OrderUpdatesHub : Hub
{
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly IGuestSessionResolver _sessionResolver;

    public OrderUpdatesHub(ITenantScopeGuard scopeGuard, IGuestSessionResolver sessionResolver)
    {
        _scopeGuard = scopeGuard;
        _sessionResolver = sessionResolver;
    }

    public static string BranchGroupName(Guid tenantId, Guid branchId) =>
        $"branch:{tenantId:N}:{branchId:N}";

    public static string SessionGroupName(Guid sessionId) =>
        $"session:{sessionId:N}";

    public async Task JoinBranchGroup(Guid tenantId, Guid branchId)
    {
        if (!(Context.User?.Identity?.IsAuthenticated ?? false))
        {
            throw new HubException("Authentication is required to subscribe to branch order updates.");
        }

        try
        {
            await _scopeGuard.EnsureBranchAccessAsync(
                tenantId,
                branchId,
                requireManagerOrAbove: false,
                Context.ConnectionAborted);
        }
        catch (Exception ex) when (ex is ForbiddenException or UnauthorizedAccessException)
        {
            throw new HubException(ex.Message);
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            BranchGroupName(tenantId, branchId),
            Context.ConnectionAborted);
    }

    public Task LeaveBranchGroup(Guid tenantId, Guid branchId)
    {
        return Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            BranchGroupName(tenantId, branchId),
            Context.ConnectionAborted);
    }

    public async Task JoinGuestSessionGroup(string rawSessionToken)
    {
        try
        {
            var context = await _sessionResolver.ResolveActiveSessionAsync(
                rawSessionToken,
                touchSession: false,
                Context.ConnectionAborted);

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                SessionGroupName(context.Session.Id),
                Context.ConnectionAborted);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new HubException(ex.Message);
        }
    }
}

public sealed class SignalROrderRealtimeNotifier : IOrderRealtimeNotifier
{
    private readonly IHubContext<OrderUpdatesHub> _hubContext;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SignalROrderRealtimeNotifier> _logger;

    public SignalROrderRealtimeNotifier(
        IHubContext<OrderUpdatesHub> hubContext,
        TimeProvider timeProvider,
        ILogger<SignalROrderRealtimeNotifier> logger)
    {
        _hubContext = hubContext;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task NotifyOrderCreatedAsync(
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken)
    {
        return BroadcastAsync("OrderCreated", order, customerSessionId, cancellationToken);
    }

    public Task NotifyOrderStatusChangedAsync(
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken)
    {
        return BroadcastAsync("OrderStatusChanged", order, customerSessionId, cancellationToken);
    }

    public Task NotifyOrderPaymentUpdatedAsync(
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken)
    {
        return BroadcastAsync("OrderPaymentUpdated", order, customerSessionId, cancellationToken);
    }

    private async Task BroadcastAsync(
        string eventName,
        OrderDetailDto order,
        Guid customerSessionId,
        CancellationToken cancellationToken)
    {
        var payload = new OrderRealtimeEventDto(
            order.Id,
            order.TenantId,
            order.BranchId,
            order.OrderNumber,
            order.TableNumber,
            order.Status,
            order.PaymentStatus,
            order.TotalAmount,
            order.PlacedAtUtc,
            _timeProvider.GetUtcNow());

        var branchGroup = OrderUpdatesHub.BranchGroupName(order.TenantId, order.BranchId);
        var sessionGroup = OrderUpdatesHub.SessionGroupName(customerSessionId);

        try
        {
            await Task.WhenAll(
                _hubContext.Clients.Group(branchGroup).SendAsync(eventName, payload, cancellationToken),
                _hubContext.Clients.Group(sessionGroup).SendAsync(eventName, payload, cancellationToken));
        }
        catch (Exception ex)
        {
            // Delivery channels must not roll back or fail already persisted DB state (ADR-005).
            _logger.LogWarning(ex, "Failed broadcasting SignalR event {EventName} for order {OrderId}", eventName, order.Id);
        }
    }
}
