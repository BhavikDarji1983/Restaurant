using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Application.Features.PublicOrdering;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tables;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure.Ordering;

public sealed class OrderService : IGuestOrderService, IBranchOrderService
{
    private const string OrderCodeAlphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    private readonly AppDbContext _dbContext;
    private readonly IGuestSessionResolver _sessionResolver;
    private readonly ICartValidationService _cartValidationService;
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly ICurrentUserService _currentUser;
    private readonly IOrderRealtimeNotifier _realtimeNotifier;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        AppDbContext dbContext,
        IGuestSessionResolver sessionResolver,
        ICartValidationService cartValidationService,
        ITenantScopeGuard scopeGuard,
        ICurrentUserService currentUser,
        IOrderRealtimeNotifier realtimeNotifier,
        TimeProvider timeProvider,
        ILogger<OrderService> logger)
    {
        _dbContext = dbContext;
        _sessionResolver = sessionResolver;
        _cartValidationService = cartValidationService;
        _scopeGuard = scopeGuard;
        _currentUser = currentUser;
        _realtimeNotifier = realtimeNotifier;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<SubmitOrderResult> SubmitOrderAsync(
        string rawSessionToken,
        string idempotencyKey,
        SubmitOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Trim().Length < 8 || idempotencyKey.Trim().Length > 128)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["IdempotencyKey"] = ["Idempotency-Key header is required and must be 8 to 128 characters."]
            });
        }

        var normalizedKey = idempotencyKey.Trim();
        var context = await _sessionResolver.ResolveActiveSessionAsync(
            rawSessionToken,
            touchSession: false,
            cancellationToken);

        var payloadHash = ComputeRequestHash(request);

        var existingOrder = await LoadOrderDetailQuery()
            .FirstOrDefaultAsync(
                o => o.CustomerSessionId == context.Session.Id && o.IdempotencyKey == normalizedKey,
                cancellationToken);

        if (existingOrder is not null)
        {
            if (!string.Equals(existingOrder.RequestPayloadHash, payloadHash, StringComparison.Ordinal))
            {
                throw new ConflictException("Idempotency key was already used with a different order payload.");
            }

            return new SubmitOrderResult(MapToDetailDto(existingOrder), IsIdempotentReplay: true);
        }

        var validated = await _cartValidationService.ValidateCartAsync(
            rawSessionToken,
            new ValidateCartRequest(request.Items),
            cancellationToken);

        if (!validated.IsValid)
        {
            var issueMessages = validated.Issues.Select(i => i.Message).Distinct().ToArray();
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["Items"] = issueMessages.Length > 0 ? issueMessages : ["Cart validation failed."]
            });
        }

        var utcNow = _timeProvider.GetUtcNow();
        var pricing = new PricingSummary(
            validated.Subtotal,
            validated.ServiceChargeAmount,
            validated.TaxAmount,
            validated.TotalAmount);

        var orderNumber = GenerateOrderNumber(utcNow);
        var order = new Order(
            context.Tenant.Id,
            context.Restaurant.Id,
            context.Branch.Id,
            context.Table.Id,
            context.Session.Id,
            orderNumber,
            normalizedKey,
            payloadHash,
            validated.CurrencyCode,
            validated.TaxRatePercent,
            validated.ServiceChargePercent,
            pricing,
            context.Table.TableNumber,
            request.CustomerNotes,
            utcNow);

        foreach (var line in validated.Lines)
        {
            var orderItem = new OrderItem(
                context.Tenant.Id,
                order.Id,
                line.MenuItemId,
                line.VariantId,
                line.ItemName,
                line.VariantName,
                line.UnitBasePrice,
                line.ModifiersUnitDelta,
                line.Quantity,
                validated.TaxRatePercent,
                line.SpecialInstructions);

            foreach (var mod in line.Modifiers)
            {
                orderItem.AddModifier(new OrderItemModifier(
                    context.Tenant.Id,
                    orderItem.Id,
                    mod.ModifierId,
                    mod.Name,
                    mod.PriceDelta));
            }

            order.AddItem(orderItem);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var qtyByItem = validated.Lines
                .GroupBy(l => l.MenuItemId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

            var itemIds = qtyByItem.Keys.ToArray();
            var availabilities = await _dbContext.MenuItemAvailabilities
                .Where(a => a.RestaurantBranchId == context.Branch.Id && itemIds.Contains(a.MenuItemId))
                .ToListAsync(cancellationToken);

            foreach (var avail in availabilities)
            {
                if (avail.DailyStockLimit.HasValue)
                {
                    avail.DecrementStock(qtyByItem[avail.MenuItemId]);
                }
            }

            _dbContext.Orders.Add(order);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            _dbContext.ChangeTracker.Clear();

            var racedOrder = await LoadOrderDetailQuery()
                .FirstOrDefaultAsync(
                    o => o.CustomerSessionId == context.Session.Id && o.IdempotencyKey == normalizedKey,
                    cancellationToken);

            if (racedOrder is null)
            {
                throw;
            }

            if (!string.Equals(racedOrder.RequestPayloadHash, payloadHash, StringComparison.Ordinal))
            {
                throw new ConflictException("Idempotency key was already used with a different order payload.");
            }

            return new SubmitOrderResult(MapToDetailDto(racedOrder), IsIdempotentReplay: true);
        }

        _logger.LogInformation(
            "Order {OrderId} ({OrderNumber}) placed for branch {BranchId}, table {TableId}, total {TotalAmount} {Currency}",
            order.Id,
            order.OrderNumber,
            order.RestaurantBranchId,
            order.RestaurantTableId,
            order.TotalAmount,
            order.CurrencyCode);

        var dto = MapToDetailDto(order);
        await _realtimeNotifier.NotifyOrderCreatedAsync(dto, context.Session.Id, cancellationToken);
        return new SubmitOrderResult(dto, IsIdempotentReplay: false);
    }

    public async Task<IReadOnlyList<OrderSummaryDto>> GetSessionOrdersAsync(
        string rawSessionToken,
        CancellationToken cancellationToken)
    {
        var context = await _sessionResolver.ResolveActiveSessionAsync(
            rawSessionToken,
            touchSession: false,
            cancellationToken);

        return await _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.CustomerSessionId == context.Session.Id)
            .OrderByDescending(o => o.PlacedAtUtc)
            .Select(o => new OrderSummaryDto(
                o.Id,
                o.TenantId,
                o.RestaurantBranchId,
                o.OrderNumber,
                o.TableNumberSnapshot,
                o.Status,
                o.PaymentStatus,
                o.CurrencyCode,
                o.TotalAmount,
                o.Items.Sum(i => i.Quantity),
                o.PlacedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<OrderDetailDto> GetSessionOrderDetailAsync(
        string rawSessionToken,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var context = await _sessionResolver.ResolveActiveSessionAsync(
            rawSessionToken,
            touchSession: false,
            cancellationToken);

        var order = await LoadOrderDetailQuery()
            .FirstOrDefaultAsync(
                o => o.Id == orderId && o.CustomerSessionId == context.Session.Id,
                cancellationToken)
            ?? throw new NotFoundException("Order", orderId);

        return MapToDetailDto(order);
    }

    public async Task<OrderDetailDto> CancelSessionOrderAsync(
        string rawSessionToken,
        Guid orderId,
        CancelOrderRequest request,
        CancellationToken cancellationToken)
    {
        var context = await _sessionResolver.ResolveActiveSessionAsync(
            rawSessionToken,
            touchSession: false,
            cancellationToken);

        var order = await _dbContext.Orders
            .Include(o => o.Items)
            .ThenInclude(i => i.Modifiers)
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(
                o => o.Id == orderId && o.CustomerSessionId == context.Session.Id,
                cancellationToken)
            ?? throw new NotFoundException("Order", orderId);

        var allowGuestCancel = context.Settings?.AllowGuestCancellationBeforeConfirm ?? true;
        OrderStateMachine.EnsureGuestCanCancel(order.Status, allowGuestCancel);

        var utcNow = _timeProvider.GetUtcNow();
        order.TransitionStatus(
            OrderStatus.Cancelled,
            "Guest",
            null,
            $"Table {context.Table.TableNumber}",
            string.IsNullOrWhiteSpace(request.Reason) ? "Cancelled by guest" : request.Reason,
            utcNow);

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Order {OrderId} cancelled by guest session {SessionId}", order.Id, context.Session.Id);
        var dto = MapToDetailDto(order);
        await _realtimeNotifier.NotifyOrderStatusChangedAsync(dto, order.CustomerSessionId, cancellationToken);
        return dto;
    }

    public async Task<PagedResultDto<OrderSummaryDto>> GetBranchOrdersAsync(
        Guid tenantId,
        Guid branchId,
        OrderStatus? status,
        string? search,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.TenantId == tenantId && o.RestaurantBranchId == branchId);

        if (status.HasValue)
        {
            query = query.Where(o => o.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(o =>
                o.OrderNumber.ToLower().Contains(term) ||
                o.TableNumberSnapshot.ToLower().Contains(term));
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(o => o.PlacedAtUtc >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(o => o.PlacedAtUtc <= toUtc.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(o => o.PlacedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OrderSummaryDto(
                o.Id,
                o.TenantId,
                o.RestaurantBranchId,
                o.OrderNumber,
                o.TableNumberSnapshot,
                o.Status,
                o.PaymentStatus,
                o.CurrencyCode,
                o.TotalAmount,
                o.Items.Sum(i => i.Quantity),
                o.PlacedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResultDto<OrderSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<OrderDetailDto> GetBranchOrderDetailAsync(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        var order = await LoadOrderDetailQuery()
            .FirstOrDefaultAsync(
                o => o.Id == orderId && o.TenantId == tenantId && o.RestaurantBranchId == branchId,
                cancellationToken)
            ?? throw new NotFoundException("Order", orderId);

        return MapToDetailDto(order);
    }

    public async Task<IReadOnlyList<OrderDetailDto>> GetKitchenQueueAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        var kitchenStatuses = new[] { OrderStatus.Confirmed, OrderStatus.Preparing, OrderStatus.Ready };

        var orders = await LoadOrderDetailQuery()
            .Where(o =>
                o.TenantId == tenantId &&
                o.RestaurantBranchId == branchId &&
                kitchenStatuses.Contains(o.Status))
            .OrderBy(o => o.PlacedAtUtc)
            .ToListAsync(cancellationToken);

        return orders.Select(MapToDetailDto).ToList();
    }

    public async Task<OrderDetailDto> TransitionOrderStatusAsync(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        TransitionOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        var order = await _dbContext.Orders
            .Include(o => o.Items)
            .ThenInclude(i => i.Modifiers)
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(
                o => o.Id == orderId && o.TenantId == tenantId && o.RestaurantBranchId == branchId,
                cancellationToken)
            ?? throw new NotFoundException("Order", orderId);

        OrderStateMachine.EnsureStaffCanTransition(order.Status, request.TargetStatus, _currentUser.Roles);

        var utcNow = _timeProvider.GetUtcNow();
        order.TransitionStatus(
            request.TargetStatus,
            "Staff",
            _currentUser.UserId,
            _currentUser.Email,
            request.Reason,
            utcNow);

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Order {OrderId} transitioned to {Status} by user {UserId}",
            order.Id,
            order.Status,
            _currentUser.UserId);

        var dto = MapToDetailDto(order);
        await _realtimeNotifier.NotifyOrderStatusChangedAsync(dto, order.CustomerSessionId, cancellationToken);
        return dto;
    }

    private IQueryable<Order> LoadOrderDetailQuery()
    {
        return _dbContext.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Items)
            .ThenInclude(i => i.Modifiers)
            .Include(o => o.StatusHistory);
    }

    private static OrderDetailDto MapToDetailDto(Order order)
    {
        var items = order.Items
            .OrderBy(i => i.CreatedAtUtc)
            .ThenBy(i => i.ItemNameSnapshot)
            .Select(i => new OrderItemDto(
                i.Id,
                i.MenuItemId,
                i.VariantId,
                i.ItemNameSnapshot,
                i.VariantNameSnapshot,
                i.UnitBasePrice,
                i.ModifiersUnitDelta,
                i.UnitEffectivePrice,
                i.Quantity,
                i.LineTaxAmount,
                i.LineTotal,
                i.SpecialInstructions,
                i.Modifiers
                    .OrderBy(m => m.ModifierNameSnapshot)
                    .Select(m => new OrderItemModifierDto(
                        m.Id,
                        m.ModifierId,
                        m.ModifierNameSnapshot,
                        m.PriceDelta))
                    .ToList()))
            .ToList();

        var history = order.StatusHistory
            .OrderBy(h => h.ChangedAtUtc)
            .Select(h => new OrderStatusHistoryDto(
                h.Id,
                h.FromStatus,
                h.ToStatus,
                h.ActorType,
                h.ActorDisplayName,
                h.Reason,
                h.ChangedAtUtc))
            .ToList();

        return new OrderDetailDto(
            order.Id,
            order.TenantId,
            order.RestaurantId,
            order.RestaurantBranchId,
            order.RestaurantTableId,
            order.OrderNumber,
            order.TableNumberSnapshot,
            order.Status,
            order.PaymentStatus,
            order.CurrencyCode,
            order.TaxRatePercent,
            order.ServiceChargePercent,
            order.Subtotal,
            order.DiscountAmount,
            order.ServiceChargeAmount,
            order.TaxAmount,
            order.TotalAmount,
            order.CustomerNotes,
            order.PlacedAtUtc,
            order.ConfirmedAtUtc,
            order.CompletedAtUtc,
            order.CancelledAtUtc,
            items,
            history);
    }

    private static string GenerateOrderNumber(DateTimeOffset utcNow)
    {
        Span<byte> randomBytes = stackalloc byte[6];
        RandomNumberGenerator.Fill(randomBytes);
        Span<char> code = stackalloc char[6];
        for (var i = 0; i < 6; i++)
        {
            code[i] = OrderCodeAlphabet[randomBytes[i] % OrderCodeAlphabet.Length];
        }

        return $"ORD-{utcNow:yyyyMMdd}-{new string(code)}";
    }

    private static string ComputeRequestHash(SubmitOrderRequest request)
    {
        var canonical = new
        {
            Notes = request.CustomerNotes?.Trim() ?? string.Empty,
            Items = request.Items.Select(i => new
            {
                i.MenuItemId,
                i.VariantId,
                Modifiers = i.ModifierIds.OrderBy(m => m).ToArray(),
                i.Quantity,
                Notes = i.SpecialInstructions?.Trim() ?? string.Empty
            })
        };

        var json = JsonSerializer.Serialize(canonical);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation;
    }
}
