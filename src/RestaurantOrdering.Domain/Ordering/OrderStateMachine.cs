using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Identity;

namespace RestaurantOrdering.Domain.Ordering;

public static class OrderStateMachine
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> AllowedTransitions = new()
    {
        [OrderStatus.Pending] = [OrderStatus.Confirmed, OrderStatus.Rejected, OrderStatus.Cancelled],
        [OrderStatus.Confirmed] = [OrderStatus.Preparing, OrderStatus.Cancelled],
        [OrderStatus.Preparing] = [OrderStatus.Ready],
        [OrderStatus.Ready] = [OrderStatus.Served],
        [OrderStatus.Served] = [OrderStatus.Completed],
        [OrderStatus.Completed] = [],
        [OrderStatus.Rejected] = [],
        [OrderStatus.Cancelled] = []
    };

    public static bool IsValidTransition(OrderStatus from, OrderStatus to) =>
        AllowedTransitions.TryGetValue(from, out var next) && next.Contains(to);

    public static void EnsureGuestCanCancel(OrderStatus currentStatus, bool allowGuestCancellationBeforeConfirm)
    {
        if (!allowGuestCancellationBeforeConfirm)
        {
            throw new DomainException(
                "guest_cancellation_disabled",
                "Guest order cancellation is disabled for this restaurant.");
        }

        if (currentStatus != OrderStatus.Pending)
        {
            throw new DomainException(
                "invalid_order_transition",
                $"Orders in '{currentStatus}' status can no longer be cancelled by a guest.");
        }
    }

    public static void EnsureStaffCanTransition(
        OrderStatus from,
        OrderStatus to,
        IReadOnlyCollection<string> actorRoles)
    {
        if (!IsValidTransition(from, to))
        {
            throw new DomainException(
                "invalid_order_transition",
                $"Order transition from '{from}' to '{to}' is not allowed.");
        }

        var isElevated = actorRoles.Any(r =>
            r is AppRoles.PlatformAdmin or AppRoles.TenantOwner or AppRoles.BranchManager);

        if (isElevated)
        {
            return;
        }

        var isKitchen = actorRoles.Contains(AppRoles.KitchenStaff);
        var isStaff = actorRoles.Contains(AppRoles.Staff);

        var allowedForKitchen = isKitchen &&
            ((from == OrderStatus.Confirmed && to == OrderStatus.Preparing) ||
             (from == OrderStatus.Preparing && to == OrderStatus.Ready));

        var allowedForStaff = isStaff &&
            ((from == OrderStatus.Pending && to is OrderStatus.Confirmed or OrderStatus.Rejected or OrderStatus.Cancelled) ||
             (from == OrderStatus.Confirmed && to == OrderStatus.Cancelled) ||
             (from == OrderStatus.Ready && to == OrderStatus.Served) ||
             (from == OrderStatus.Served && to == OrderStatus.Completed));

        if (!allowedForKitchen && !allowedForStaff)
        {
            throw new DomainException(
                "transition_role_forbidden",
                $"Your assigned role cannot transition an order from '{from}' to '{to}'.");
        }
    }
}
