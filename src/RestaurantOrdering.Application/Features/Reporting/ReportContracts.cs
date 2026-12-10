using RestaurantOrdering.Domain.Reporting;

namespace RestaurantOrdering.Application.Features.Reporting;

public sealed record OrderRevenueReportDto(
    Guid TenantId,
    Guid? BranchId,
    string TimeZoneId,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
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

public sealed record CsvExportResult(
    byte[] Content,
    string FileName,
    string ContentType);

public interface IReportingService
{
    Task<OrderRevenueReportDto> GetOrderRevenueReportAsync(
        Guid tenantId,
        Guid? branchId,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        CancellationToken cancellationToken);

    Task<CsvExportResult> ExportOrdersCsvAsync(
        Guid tenantId,
        Guid? branchId,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        CancellationToken cancellationToken);
}
