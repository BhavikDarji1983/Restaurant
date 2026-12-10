using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Domain.Ordering;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class OrderStateMachineTests
{
    [Fact]
    public void EnsureStaffCanTransition_EnforcesRoleAndLifecycleRules()
    {
        // Kitchen can advance Confirmed -> Preparing -> Ready
        OrderStateMachine.EnsureStaffCanTransition(
            OrderStatus.Confirmed,
            OrderStatus.Preparing,
            [AppRoles.KitchenStaff]);

        OrderStateMachine.EnsureStaffCanTransition(
            OrderStatus.Preparing,
            OrderStatus.Ready,
            [AppRoles.KitchenStaff]);

        // Kitchen cannot confirm or serve
        Assert.Throws<DomainException>(() =>
            OrderStateMachine.EnsureStaffCanTransition(
                OrderStatus.Pending,
                OrderStatus.Confirmed,
                [AppRoles.KitchenStaff]));

        // Staff cannot mark Preparing, nor skip Confirmed
        Assert.Throws<DomainException>(() =>
            OrderStateMachine.EnsureStaffCanTransition(
                OrderStatus.Confirmed,
                OrderStatus.Preparing,
                [AppRoles.Staff]));

        Assert.Throws<DomainException>(() =>
            OrderStateMachine.EnsureStaffCanTransition(
                OrderStatus.Pending,
                OrderStatus.Ready,
                [AppRoles.TenantOwner]));
    }

    [Fact]
    public void EnsureGuestCanCancel_RespectsPendingStatusAndSetting()
    {
        OrderStateMachine.EnsureGuestCanCancel(OrderStatus.Pending, allowGuestCancellationBeforeConfirm: true);

        Assert.Throws<DomainException>(() =>
            OrderStateMachine.EnsureGuestCanCancel(OrderStatus.Pending, allowGuestCancellationBeforeConfirm: false));

        Assert.Throws<DomainException>(() =>
            OrderStateMachine.EnsureGuestCanCancel(OrderStatus.Confirmed, allowGuestCancellationBeforeConfirm: true));
    }
}
