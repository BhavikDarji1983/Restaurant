using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Domain.Payments;

namespace RestaurantOrdering.Domain.Reporting;

public sealed record OrderMetricInput(
    Guid OrderId,
    Guid BranchId,
    string BranchName,
    string BranchCode,
    OrderStatus Status,
    OrderPaymentStatus PaymentStatus,
    string CurrencyCode,
    decimal Subtotal,
    decimal ServiceChargeAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    DateTimeOffset PlacedAtUtc);

public sealed record PaymentMetricInput(
    Guid OrderId,
    PaymentMethod Method,
    PaymentState Status,
    decimal Amount,
    decimal RefundedAmount);

public sealed record OrderLineMetricInput(
    Guid OrderId,
    Guid MenuItemId,
    string ItemName,
    int Quantity,
    decimal LineTotal);

public sealed record DailyRevenueSummary(
    string Date,
    int OrderCount,
    decimal GrossRevenue,
    decimal ServiceChargeAmount,
    decimal TaxAmount,
    decimal CollectedAmount,
    decimal RefundedAmount,
    decimal NetCollectedAmount);

public sealed record BranchRevenueSummary(
    Guid BranchId,
    string BranchName,
    string BranchCode,
    int OrderCount,
    decimal GrossRevenue,
    decimal CollectedTotal,
    decimal RefundedTotal,
    decimal NetCollected);

public sealed record TopItemMetric(
    Guid MenuItemId,
    string ItemName,
    int QuantitySold,
    decimal ItemRevenue);

public sealed record ReportSummaryMetrics(
    string CurrencyCode,
    int TotalOrders,
    int ActiveOrders,
    int CompletedOrders,
    int CancelledOrRejectedOrders,
    decimal GrossSalesSubtotal,
    decimal ServiceChargeTotal,
    decimal TaxTotal,
    decimal GrossOrderTotal,
    decimal AverageOrderValue,
    decimal CashCollectedTotal,
    decimal OnlineCollectedTotal,
    decimal TotalCollected,
    decimal TotalRefunded,
    decimal NetCollectedRevenue,
    decimal OutstandingUnpaidTotal,
    IReadOnlyList<DailyRevenueSummary> DailyBreakdown,
    IReadOnlyList<BranchRevenueSummary> BranchBreakdown,
    IReadOnlyList<TopItemMetric> TopItems);

public static class ReportMetricsCalculator
{
    public static ReportSummaryMetrics Compute(
        IReadOnlyList<OrderMetricInput> orders,
        IReadOnlyList<PaymentMetricInput> payments,
        IReadOnlyList<OrderLineMetricInput> lines,
        TimeZoneInfo? targetTimeZone = null)
    {
        var tz = targetTimeZone ?? TimeZoneInfo.Utc;
        var currency = orders.FirstOrDefault()?.CurrencyCode ?? "INR";

        var paymentsByOrder = payments
            .Where(p => p.Status is PaymentState.Captured or PaymentState.PartiallyRefunded or PaymentState.Refunded)
            .GroupBy(p => p.OrderId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var recognizedOrders = orders
            .Where(o => o.Status is not (OrderStatus.Cancelled or OrderStatus.Rejected))
            .ToList();

        var recognizedIds = recognizedOrders.Select(o => o.OrderId).ToHashSet();

        var totalOrders = orders.Count;
        var cancelledOrRejected = orders.Count(o => o.Status is OrderStatus.Cancelled or OrderStatus.Rejected);
        var completedOrders = orders.Count(o => o.Status is OrderStatus.Served or OrderStatus.Completed);
        var activeOrders = orders.Count(o =>
            o.Status is OrderStatus.Pending or OrderStatus.Confirmed or OrderStatus.Preparing or OrderStatus.Ready);

        var subtotal = Round2(recognizedOrders.Sum(o => o.Subtotal));
        var serviceCharge = Round2(recognizedOrders.Sum(o => o.ServiceChargeAmount));
        var taxTotal = Round2(recognizedOrders.Sum(o => o.TaxAmount));
        var grossTotal = Round2(recognizedOrders.Sum(o => o.TotalAmount));
        var avgOrderValue = recognizedOrders.Count > 0
            ? Round2(grossTotal / recognizedOrders.Count)
            : 0m;

        var cashCollected = Round2(payments
            .Where(p => p.Status is PaymentState.Captured or PaymentState.PartiallyRefunded or PaymentState.Refunded)
            .Where(p => p.Method is PaymentMethod.Cash or PaymentMethod.ManualCounter)
            .Sum(p => p.Amount));

        var onlineCollected = Round2(payments
            .Where(p => p.Status is PaymentState.Captured or PaymentState.PartiallyRefunded or PaymentState.Refunded)
            .Where(p => p.Method == PaymentMethod.OnlineRazorpay)
            .Sum(p => p.Amount));

        var totalCollected = Round2(cashCollected + onlineCollected);
        var totalRefunded = Round2(payments
            .Where(p => p.Status is PaymentState.Captured or PaymentState.PartiallyRefunded or PaymentState.Refunded)
            .Sum(p => p.RefundedAmount));
        var netCollected = Round2(totalCollected - totalRefunded);

        var outstandingUnpaid = Round2(recognizedOrders
            .Where(o => o.PaymentStatus is OrderPaymentStatus.Unpaid or OrderPaymentStatus.Pending or OrderPaymentStatus.Failed)
            .Sum(o => o.TotalAmount));

        var dailyBreakdown = recognizedOrders
            .GroupBy(o =>
            {
                var local = TimeZoneInfo.ConvertTime(o.PlacedAtUtc, tz);
                return local.ToString("yyyy-MM-dd");
            })
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var dayPayments = g.SelectMany(o => paymentsByOrder.GetValueOrDefault(o.OrderId, [])).ToList();
                var dayCollected = Round2(dayPayments.Sum(p => p.Amount));
                var dayRefunded = Round2(dayPayments.Sum(p => p.RefundedAmount));

                return new DailyRevenueSummary(
                    g.Key,
                    g.Count(),
                    Round2(g.Sum(o => o.TotalAmount)),
                    Round2(g.Sum(o => o.ServiceChargeAmount)),
                    Round2(g.Sum(o => o.TaxAmount)),
                    dayCollected,
                    dayRefunded,
                    Round2(dayCollected - dayRefunded));
            })
            .ToList();

        var branchBreakdown = recognizedOrders
            .GroupBy(o => new { o.BranchId, o.BranchName, o.BranchCode })
            .OrderByDescending(g => g.Sum(o => o.TotalAmount))
            .Select(g =>
            {
                var branchPayments = g.SelectMany(o => paymentsByOrder.GetValueOrDefault(o.OrderId, [])).ToList();
                var collected = Round2(branchPayments.Sum(p => p.Amount));
                var refunded = Round2(branchPayments.Sum(p => p.RefundedAmount));

                return new BranchRevenueSummary(
                    g.Key.BranchId,
                    g.Key.BranchName,
                    g.Key.BranchCode,
                    g.Count(),
                    Round2(g.Sum(o => o.TotalAmount)),
                    collected,
                    refunded,
                    Round2(collected - refunded));
            })
            .ToList();

        var topItems = lines
            .Where(l => recognizedIds.Contains(l.OrderId))
            .GroupBy(l => new { l.MenuItemId, l.ItemName })
            .Select(g => new TopItemMetric(
                g.Key.MenuItemId,
                g.Key.ItemName,
                g.Sum(x => x.Quantity),
                Round2(g.Sum(x => x.LineTotal))))
            .OrderByDescending(x => x.ItemRevenue)
            .ThenByDescending(x => x.QuantitySold)
            .Take(10)
            .ToList();

        return new ReportSummaryMetrics(
            currency,
            totalOrders,
            activeOrders,
            completedOrders,
            cancelledOrRejected,
            subtotal,
            serviceCharge,
            taxTotal,
            grossTotal,
            avgOrderValue,
            cashCollected,
            onlineCollected,
            totalCollected,
            totalRefunded,
            netCollected,
            outstandingUnpaid,
            dailyBreakdown,
            branchBreakdown,
            topItems);
    }

    private static decimal Round2(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
