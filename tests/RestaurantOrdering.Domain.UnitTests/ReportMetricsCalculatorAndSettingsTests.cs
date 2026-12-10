using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Domain.Payments;
using RestaurantOrdering.Domain.Reporting;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class ReportMetricsCalculatorAndSettingsTests
{
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ReportMetricsCalculator_ComputesTotals_Tax_Refunds_And_TopItems_Accurately()
    {
        var branchId = Guid.NewGuid();
        var itemBurger = Guid.NewGuid();
        var itemPasta = Guid.NewGuid();

        var order1 = Guid.NewGuid();
        var order2 = Guid.NewGuid();
        var orderCancelled = Guid.NewGuid();

        var orders = new List<OrderMetricInput>
        {
            new(order1, branchId, "Main", "MAIN", OrderStatus.Completed, OrderPaymentStatus.Paid, "INR",
                200.00m, 10.00m, 10.00m, 220.00m, BaseTime),
            new(order2, branchId, "Main", "MAIN", OrderStatus.Preparing, OrderPaymentStatus.Unpaid, "INR",
                150.00m, 7.50m, 7.50m, 165.00m, BaseTime.AddHours(2)),
            new(orderCancelled, branchId, "Main", "MAIN", OrderStatus.Cancelled, OrderPaymentStatus.Unpaid, "INR",
                500.00m, 25.00m, 25.00m, 550.00m, BaseTime.AddHours(3))
        };

        var payments = new List<PaymentMetricInput>
        {
            new(order1, PaymentMethod.OnlineRazorpay, PaymentState.PartiallyRefunded, 220.00m, 50.00m)
        };

        var lines = new List<OrderLineMetricInput>
        {
            new(order1, itemBurger, "Smash Burger", 2, 200.00m),
            new(order2, itemPasta, "Truffle Pasta", 1, 150.00m),
            new(orderCancelled, itemBurger, "Smash Burger", 5, 500.00m)
        };

        var summary = ReportMetricsCalculator.Compute(orders, payments, lines, TimeZoneInfo.Utc);

        Assert.Equal(3, summary.TotalOrders);
        Assert.Equal(1, summary.ActiveOrders);
        Assert.Equal(1, summary.CompletedOrders);
        Assert.Equal(1, summary.CancelledOrRejectedOrders);
        Assert.Equal(350.00m, summary.GrossSalesSubtotal);
        Assert.Equal(17.50m, summary.ServiceChargeTotal);
        Assert.Equal(17.50m, summary.TaxTotal);
        Assert.Equal(385.00m, summary.GrossOrderTotal);
        Assert.Equal(192.50m, summary.AverageOrderValue);
        Assert.Equal(0m, summary.CashCollectedTotal);
        Assert.Equal(220.00m, summary.OnlineCollectedTotal);
        Assert.Equal(220.00m, summary.TotalCollected);
        Assert.Equal(50.00m, summary.TotalRefunded);
        Assert.Equal(170.00m, summary.NetCollectedRevenue);
        Assert.Equal(165.00m, summary.OutstandingUnpaidTotal);

        Assert.Single(summary.DailyBreakdown);
        Assert.Equal(2, summary.DailyBreakdown[0].OrderCount);
        Assert.Equal(170.00m, summary.DailyBreakdown[0].NetCollectedAmount);

        Assert.Equal(2, summary.TopItems.Count);
        Assert.Equal("Smash Burger", summary.TopItems[0].ItemName);
        Assert.Equal(2, summary.TopItems[0].QuantitySold);
    }

    [Fact]
    public void TenantBranding_And_OperatingHoursValidator_EnforceRules()
    {
        var tenant = new Tenant("Bistro", "bistro");
        Assert.Throws<DomainException>(() => tenant.UpdateBranding("Bistro Co", "not-hex", null, null, null));
        tenant.UpdateBranding("Bistro Co", "#1e3a8a", "/uploads/logo.png", "help@bistro.test", "+91-9999999999");
        Assert.Equal("#1E3A8A", tenant.PrimaryColorHex);
        Assert.Equal("Bistro Co", tenant.BrandDisplayName);

        var validator = new UpdateBranchHoursRequestValidator();
        var invalidDays = Enum.GetValues<DayOfWeek>()
            .Select(d => new BranchOperatingHoursDto(d, false, "18:00", "09:00"))
            .ToList();
        Assert.False(validator.Validate(new UpdateBranchHoursRequest(invalidDays)).IsValid);

        var validDays = Enum.GetValues<DayOfWeek>()
            .Select(d => new BranchOperatingHoursDto(d, d == DayOfWeek.Sunday, "09:00", "22:00"))
            .ToList();
        Assert.True(validator.Validate(new UpdateBranchHoursRequest(validDays)).IsValid);
    }
}
