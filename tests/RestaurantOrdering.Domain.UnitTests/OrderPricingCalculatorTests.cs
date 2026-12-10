using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Ordering;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class OrderPricingCalculatorTests
{
    [Fact]
    public void CalculateTotals_ComputesSubtotalServiceChargeTaxAndTotalWithAwayFromZeroRounding()
    {
        var lines = new[]
        {
            new PricingLineInput(UnitBasePrice: 12.50m, ModifiersUnitDelta: 2.25m, Quantity: 2), // 29.50
            new PricingLineInput(UnitBasePrice: 8.00m, ModifiersUnitDelta: 0.00m, Quantity: 1)   // 8.00
        };

        var totals = OrderPricingCalculator.CalculateTotals(lines, taxRatePercent: 5.00m, serviceChargePercent: 10.00m);

        Assert.Equal(37.50m, totals.Subtotal);
        Assert.Equal(3.75m, totals.ServiceChargeAmount);
        Assert.Equal(1.88m, totals.TaxAmount); // 37.50 * 0.05 = 1.875 -> 1.88
        Assert.Equal(43.13m, totals.TotalAmount);
    }

    [Fact]
    public void CalculateLineTotal_RejectsNegativePricesOrNonPositiveQuantity()
    {
        Assert.Throws<DomainException>(() => OrderPricingCalculator.CalculateLineTotal(-1m, 0m, 1));
        Assert.Throws<DomainException>(() => OrderPricingCalculator.CalculateLineTotal(10m, 0m, 0));
    }

    [Fact]
    public void ValidateCartRequestValidator_EnforcesLineBounds()
    {
        var validator = new ValidateCartRequestValidator();

        var invalid = validator.Validate(new ValidateCartRequest(
            [new CartLineRequest(Guid.NewGuid(), null, [], 0)]));
        var valid = validator.Validate(new ValidateCartRequest(
            [new CartLineRequest(Guid.NewGuid(), null, [], 2, "No onions")]));

        Assert.False(invalid.IsValid);
        Assert.True(valid.IsValid);
    }
}
