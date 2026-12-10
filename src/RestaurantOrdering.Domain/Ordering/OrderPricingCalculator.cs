using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Ordering;

public sealed record PricingLineInput(
    decimal UnitBasePrice,
    decimal ModifiersUnitDelta,
    int Quantity);

public sealed record PricingSummary(
    decimal Subtotal,
    decimal ServiceChargeAmount,
    decimal TaxAmount,
    decimal TotalAmount);

public static class OrderPricingCalculator
{
    public static decimal CalculateLineTotal(decimal unitBasePrice, decimal modifiersUnitDelta, int quantity)
    {
        if (unitBasePrice < 0m || modifiersUnitDelta < 0m)
        {
            throw new DomainException("invalid_price", "Prices and modifier deltas cannot be negative.");
        }

        if (quantity <= 0)
        {
            throw new DomainException("invalid_quantity", "Line quantity must be positive.");
        }

        var unitEffective = unitBasePrice + modifiersUnitDelta;
        return decimal.Round(unitEffective * quantity, 2, MidpointRounding.AwayFromZero);
    }

    public static PricingSummary CalculateTotals(
        IEnumerable<PricingLineInput> lines,
        decimal taxRatePercent,
        decimal serviceChargePercent)
    {
        if (taxRatePercent < 0m || taxRatePercent > 100m)
        {
            throw new DomainException("invalid_tax_rate", "TaxRatePercent must be between 0 and 100.");
        }

        if (serviceChargePercent < 0m || serviceChargePercent > 100m)
        {
            throw new DomainException("invalid_service_charge", "ServiceChargePercent must be between 0 and 100.");
        }

        var subtotal = 0m;
        foreach (var line in lines)
        {
            subtotal += CalculateLineTotal(line.UnitBasePrice, line.ModifiersUnitDelta, line.Quantity);
        }

        subtotal = decimal.Round(subtotal, 2, MidpointRounding.AwayFromZero);
        var serviceChargeAmount = decimal.Round(
            subtotal * (serviceChargePercent / 100m),
            2,
            MidpointRounding.AwayFromZero);
        var taxAmount = decimal.Round(
            subtotal * (taxRatePercent / 100m),
            2,
            MidpointRounding.AwayFromZero);
        var totalAmount = decimal.Round(
            subtotal + serviceChargeAmount + taxAmount,
            2,
            MidpointRounding.AwayFromZero);

        return new PricingSummary(subtotal, serviceChargeAmount, taxAmount, totalAmount);
    }
}
