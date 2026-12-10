using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Application.Features.Reporting;
using RestaurantOrdering.Domain.Identity;
using RestaurantOrdering.Domain.Payments;
using RestaurantOrdering.Domain.Reporting;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure.Reporting;

public sealed class ReportingService : IReportingService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;

    public ReportingService(
        AppDbContext dbContext,
        ITenantScopeGuard scopeGuard,
        ICurrentUserService currentUser,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _scopeGuard = scopeGuard;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<OrderRevenueReportDto> GetOrderRevenueReportAsync(
        Guid tenantId,
        Guid? branchId,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        CancellationToken cancellationToken)
    {
        var (startUtc, endUtc) = NormalizeRange(fromUtc, toUtc);
        var (scopedBranchIds, branchMeta, timeZoneId, tzInfo) = await ResolveScopeAsync(
            tenantId,
            branchId,
            cancellationToken);

        var rawOrders = await _dbContext.Orders
            .AsNoTracking()
            .Where(o =>
                o.TenantId == tenantId &&
                scopedBranchIds.Contains(o.RestaurantBranchId) &&
                o.PlacedAtUtc >= startUtc &&
                o.PlacedAtUtc <= endUtc)
            .OrderByDescending(o => o.PlacedAtUtc)
            .Select(o => new
            {
                o.Id,
                o.RestaurantBranchId,
                o.Status,
                o.PaymentStatus,
                o.CurrencyCode,
                o.Subtotal,
                o.ServiceChargeAmount,
                o.TaxAmount,
                o.TotalAmount,
                o.PlacedAtUtc
            })
            .ToListAsync(cancellationToken);

        var orderIds = rawOrders.Select(o => o.Id).ToList();

        var payments = orderIds.Count == 0
            ? []
            : await _dbContext.Payments
                .AsNoTracking()
                .Where(p => p.TenantId == tenantId && orderIds.Contains(p.OrderId))
                .Select(p => new PaymentMetricInput(
                    p.OrderId,
                    p.Method,
                    p.Status,
                    p.Amount,
                    p.RefundedAmount))
                .ToListAsync(cancellationToken);

        var orderLines = orderIds.Count == 0
            ? []
            : await _dbContext.OrderItems
                .AsNoTracking()
                .Where(i => i.TenantId == tenantId && orderIds.Contains(i.OrderId))
                .Select(i => new OrderLineMetricInput(
                    i.OrderId,
                    i.MenuItemId,
                    i.ItemNameSnapshot,
                    i.Quantity,
                    i.LineTotal))
                .ToListAsync(cancellationToken);

        var orderInputs = rawOrders
            .Select(o =>
            {
                var meta = branchMeta.GetValueOrDefault(o.RestaurantBranchId);
                return new OrderMetricInput(
                    o.Id,
                    o.RestaurantBranchId,
                    meta?.Name ?? "Branch",
                    meta?.Code ?? "BR",
                    o.Status,
                    o.PaymentStatus,
                    o.CurrencyCode,
                    o.Subtotal,
                    o.ServiceChargeAmount,
                    o.TaxAmount,
                    o.TotalAmount,
                    o.PlacedAtUtc);
            })
            .ToList();

        var metrics = ReportMetricsCalculator.Compute(orderInputs, payments, orderLines, tzInfo);

        return new OrderRevenueReportDto(
            tenantId,
            branchId,
            timeZoneId,
            startUtc,
            endUtc,
            metrics.CurrencyCode,
            metrics.TotalOrders,
            metrics.ActiveOrders,
            metrics.CompletedOrders,
            metrics.CancelledOrRejectedOrders,
            metrics.GrossSalesSubtotal,
            metrics.ServiceChargeTotal,
            metrics.TaxTotal,
            metrics.GrossOrderTotal,
            metrics.AverageOrderValue,
            metrics.CashCollectedTotal,
            metrics.OnlineCollectedTotal,
            metrics.TotalCollected,
            metrics.TotalRefunded,
            metrics.NetCollectedRevenue,
            metrics.OutstandingUnpaidTotal,
            metrics.DailyBreakdown,
            metrics.BranchBreakdown,
            metrics.TopItems);
    }

    public async Task<CsvExportResult> ExportOrdersCsvAsync(
        Guid tenantId,
        Guid? branchId,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        CancellationToken cancellationToken)
    {
        var (startUtc, endUtc) = NormalizeRange(fromUtc, toUtc);
        var (scopedBranchIds, branchMeta, _, _) = await ResolveScopeAsync(
            tenantId,
            branchId,
            cancellationToken);

        var orders = await _dbContext.Orders
            .AsNoTracking()
            .Where(o =>
                o.TenantId == tenantId &&
                scopedBranchIds.Contains(o.RestaurantBranchId) &&
                o.PlacedAtUtc >= startUtc &&
                o.PlacedAtUtc <= endUtc)
            .OrderByDescending(o => o.PlacedAtUtc)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.PlacedAtUtc,
                o.RestaurantBranchId,
                o.TableNumberSnapshot,
                o.Status,
                o.PaymentStatus,
                o.CurrencyCode,
                o.Subtotal,
                o.ServiceChargeAmount,
                o.TaxAmount,
                o.TotalAmount
            })
            .ToListAsync(cancellationToken);

        var orderIds = orders.Select(o => o.Id).ToList();
        var paymentAggregates = orderIds.Count == 0
            ? new Dictionary<Guid, (decimal Collected, decimal Refunded)>()
            : (await _dbContext.Payments
                .AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId &&
                    orderIds.Contains(p.OrderId) &&
                    (p.Status == PaymentState.Captured ||
                     p.Status == PaymentState.PartiallyRefunded ||
                     p.Status == PaymentState.Refunded))
                .Select(p => new { p.OrderId, p.Amount, p.RefundedAmount })
                .ToListAsync(cancellationToken))
                .GroupBy(p => p.OrderId)
                .ToDictionary(
                    g => g.Key,
                    g => (
                        Collected: decimal.Round(g.Sum(x => x.Amount), 2, MidpointRounding.AwayFromZero),
                        Refunded: decimal.Round(g.Sum(x => x.RefundedAmount), 2, MidpointRounding.AwayFromZero)));

        var sb = new StringBuilder();
        sb.AppendLine("OrderNumber,PlacedAtUtc,BranchName,TableNumber,Status,PaymentStatus,CurrencyCode,Subtotal,ServiceChargeAmount,TaxAmount,TotalAmount,CollectedAmount,RefundedAmount,NetCollectedAmount");

        foreach (var order in orders)
        {
            var branchName = branchMeta.GetValueOrDefault(order.RestaurantBranchId)?.Name ?? "Branch";
            var agg = paymentAggregates.GetValueOrDefault(order.Id);
            var netCollected = decimal.Round(agg.Collected - agg.Refunded, 2, MidpointRounding.AwayFromZero);

            sb.AppendJoin(',', [
                CsvCell(order.OrderNumber),
                CsvCell(order.PlacedAtUtc.ToString("O", CultureInfo.InvariantCulture)),
                CsvCell(branchName),
                CsvCell(order.TableNumberSnapshot),
                CsvCell(order.Status.ToString()),
                CsvCell(order.PaymentStatus.ToString()),
                CsvCell(order.CurrencyCode),
                order.Subtotal.ToString("0.00", CultureInfo.InvariantCulture),
                order.ServiceChargeAmount.ToString("0.00", CultureInfo.InvariantCulture),
                order.TaxAmount.ToString("0.00", CultureInfo.InvariantCulture),
                order.TotalAmount.ToString("0.00", CultureInfo.InvariantCulture),
                agg.Collected.ToString("0.00", CultureInfo.InvariantCulture),
                agg.Refunded.ToString("0.00", CultureInfo.InvariantCulture),
                netCollected.ToString("0.00", CultureInfo.InvariantCulture)
            ]);
            sb.AppendLine();
        }

        var fileName = $"orders-report-{startUtc:yyyyMMdd}-{endUtc:yyyyMMdd}.csv";
        return new CsvExportResult(
            Encoding.UTF8.GetBytes(sb.ToString()),
            fileName,
            "text/csv; charset=utf-8");
    }

    private async Task<(
        List<Guid> BranchIds,
        Dictionary<Guid, BranchMeta> Meta,
        string TimeZoneId,
        TimeZoneInfo TzInfo)> ResolveScopeAsync(
        Guid tenantId,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureTenantAccessAsync(tenantId, cancellationToken);

        var isOwnerOrAdmin = _currentUser.IsPlatformAdmin ||
                             _currentUser.IsTenantOwner ||
                             _currentUser.Roles.Contains(AppRoles.TenantOwner, StringComparer.OrdinalIgnoreCase);

        if (!isOwnerOrAdmin &&
            !_currentUser.Roles.Contains(AppRoles.BranchManager, StringComparer.OrdinalIgnoreCase))
        {
            throw new ForbiddenException("Reports require BranchManager or TenantOwner permissions.");
        }

        if (branchId.HasValue)
        {
            await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId.Value, requireManagerOrAbove: true, cancellationToken);

            var branch = await _dbContext.RestaurantBranches
                .AsNoTracking()
                .Where(b => b.Id == branchId.Value && b.TenantId == tenantId)
                .Select(b => new BranchMeta(b.Id, b.Name, b.Code, b.TimeZoneId))
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException("RestaurantBranch", branchId.Value);

            return (
                [branch.Id],
                new Dictionary<Guid, BranchMeta> { [branch.Id] = branch },
                branch.TimeZoneId,
                ResolveTimeZone(branch.TimeZoneId));
        }

        List<BranchMeta> allowedBranches;
        if (isOwnerOrAdmin)
        {
            allowedBranches = await _dbContext.RestaurantBranches
                .AsNoTracking()
                .Where(b => b.TenantId == tenantId)
                .Select(b => new BranchMeta(b.Id, b.Name, b.Code, b.TimeZoneId))
                .ToListAsync(cancellationToken);
        }
        else
        {
            var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
            var assignedIds = await _dbContext.BranchUserAssignments
                .AsNoTracking()
                .Where(a => a.TenantId == tenantId && a.UserId == userId && a.IsActive)
                .Select(a => a.RestaurantBranchId)
                .ToListAsync(cancellationToken);

            allowedBranches = await _dbContext.RestaurantBranches
                .AsNoTracking()
                .Where(b => b.TenantId == tenantId && assignedIds.Contains(b.Id))
                .Select(b => new BranchMeta(b.Id, b.Name, b.Code, b.TimeZoneId))
                .ToListAsync(cancellationToken);
        }

        var defaultTz = allowedBranches.Count == 1 ? allowedBranches[0].TimeZoneId : "UTC";
        return (
            allowedBranches.Select(b => b.Id).ToList(),
            allowedBranches.ToDictionary(b => b.Id),
            defaultTz,
            ResolveTimeZone(defaultTz));
    }

    private (DateTimeOffset StartUtc, DateTimeOffset EndUtc) NormalizeRange(
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc)
    {
        var utcNow = _timeProvider.GetUtcNow();
        var end = toUtc ?? utcNow;
        var start = fromUtc ?? end.AddDays(-30);

        if (start > end)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["DateRange"] = ["fromUtc must be earlier than or equal to toUtc."]
            });
        }

        return (start, end);
    }

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId) ||
            string.Equals(timeZoneId, "UTC", StringComparison.OrdinalIgnoreCase))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    private static string CsvCell(string? raw)
    {
        var value = raw ?? string.Empty;
        if (value.Length > 0 && (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'))
        {
            value = "'" + value;
        }

        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }

    private sealed record BranchMeta(Guid Id, string Name, string Code, string TimeZoneId);
}
