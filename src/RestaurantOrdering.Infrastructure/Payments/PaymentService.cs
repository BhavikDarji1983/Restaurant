using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using RestaurantOrdering.Application.Common.Exceptions;
using RestaurantOrdering.Application.Common.Interfaces;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Application.Features.Payments;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Ordering;
using RestaurantOrdering.Domain.Payments;
using RestaurantOrdering.Infrastructure.Ordering;
using RestaurantOrdering.Infrastructure.Persistence;
using RestaurantOrdering.Infrastructure.Tables;
using RestaurantOrdering.Infrastructure.Tenants;

namespace RestaurantOrdering.Infrastructure.Payments;

public sealed class PaymentService : IGuestPaymentService, IBranchPaymentService, IPaymentWebhookService
{
    private readonly AppDbContext _dbContext;
    private readonly IGuestSessionResolver _sessionResolver;
    private readonly ITenantScopeGuard _scopeGuard;
    private readonly ICurrentUserService _currentUser;
    private readonly IEnumerable<IPaymentGateway> _gateways;
    private readonly IOrderRealtimeNotifier _realtimeNotifier;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        AppDbContext dbContext,
        IGuestSessionResolver sessionResolver,
        ITenantScopeGuard scopeGuard,
        ICurrentUserService currentUser,
        IEnumerable<IPaymentGateway> gateways,
        IOrderRealtimeNotifier realtimeNotifier,
        TimeProvider timeProvider,
        ILogger<PaymentService> logger)
    {
        _dbContext = dbContext;
        _sessionResolver = sessionResolver;
        _scopeGuard = scopeGuard;
        _currentUser = currentUser;
        _gateways = gateways;
        _realtimeNotifier = realtimeNotifier;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<CreatePaymentResult> CreatePaymentIntentAsync(
        string rawSessionToken,
        Guid orderId,
        string idempotencyKey,
        CreateGuestPaymentIntentRequest request,
        CancellationToken cancellationToken)
    {
        var normalizedKey = ValidateIdempotencyKey(idempotencyKey);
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

        var payloadHash = ComputeHash(new { orderId, request.Method });

        var existingByKey = await LoadPaymentDetailQuery()
            .FirstOrDefaultAsync(
                p => p.OrderId == order.Id && p.IdempotencyKey == normalizedKey,
                cancellationToken);

        if (existingByKey is not null)
        {
            if (!string.Equals(existingByKey.RequestPayloadHash, payloadHash, StringComparison.Ordinal))
            {
                throw new ConflictException("Idempotency-Key was already used with a different payment method.");
            }

            return new CreatePaymentResult(
                MapToDto(existingByKey, order.OrderNumber, ResolvePublicKey(existingByKey.Provider)),
                IsIdempotentReplay: true);
        }

        EnsureOrderAcceptsPayment(order);

        var utcNow = _timeProvider.GetUtcNow();

        if (request.Method == PaymentMethod.Cash)
        {
            var cashPayment = new Payment(
                order.TenantId,
                order.RestaurantId,
                order.RestaurantBranchId,
                order.Id,
                PaymentMethod.Cash,
                PaymentProviderType.Cash,
                order.CurrencyCode,
                order.TotalAmount,
                normalizedKey,
                payloadHash,
                notes: $"Guest requested cash payment at Table {order.TableNumberSnapshot}");

            cashPayment.RecordIntentPending(
                "awaiting_cash_collection",
                JsonSerializer.Serialize(new { method = "Cash", orderNumber = order.OrderNumber, requestedAtUtc = utcNow }),
                utcNow);

            if (order.PaymentStatus == OrderPaymentStatus.Unpaid)
            {
                order.UpdatePaymentStatus(OrderPaymentStatus.Pending, utcNow);
            }

            await PersistNewPaymentAsync(cashPayment, cancellationToken);
            await NotifyPaymentUpdatedAsync(order, cancellationToken);

            return new CreatePaymentResult(
                MapToDto(cashPayment, order.OrderNumber, null),
                IsIdempotentReplay: false);
        }

        if (request.Method == PaymentMethod.OnlineRazorpay)
        {
            var gateway = ResolveGateway(PaymentProviderType.Razorpay);
            var payment = new Payment(
                order.TenantId,
                order.RestaurantId,
                order.RestaurantBranchId,
                order.Id,
                PaymentMethod.OnlineRazorpay,
                PaymentProviderType.Razorpay,
                order.CurrencyCode,
                order.TotalAmount,
                normalizedKey,
                payloadHash);

            var gatewayResult = await gateway.CreateOrderAsync(
                new GatewayCreateOrderRequest(
                    order.Id,
                    order.TenantId,
                    order.RestaurantBranchId,
                    order.OrderNumber,
                    order.TotalAmount,
                    order.CurrencyCode,
                    $"rcpt_{order.OrderNumber}"),
                cancellationToken);

            payment.AssignProviderOrder(
                gatewayResult.ProviderOrderId,
                gatewayResult.Status,
                gatewayResult.RawPayloadJson,
                utcNow);

            if (order.PaymentStatus == OrderPaymentStatus.Unpaid)
            {
                order.UpdatePaymentStatus(OrderPaymentStatus.Pending, utcNow);
            }

            await PersistNewPaymentAsync(payment, cancellationToken);
            await NotifyPaymentUpdatedAsync(order, cancellationToken);

            return new CreatePaymentResult(
                MapToDto(payment, order.OrderNumber, gatewayResult.PublicKeyId),
                IsIdempotentReplay: false);
        }

        throw new DomainException("unsupported_payment_method", $"Payment method '{request.Method}' is not supported for guest checkout.");
    }

    public async Task<IReadOnlyList<PaymentDto>> GetSessionOrderPaymentsAsync(
        string rawSessionToken,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var context = await _sessionResolver.ResolveActiveSessionAsync(
            rawSessionToken,
            touchSession: false,
            cancellationToken);

        var order = await _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderId && o.CustomerSessionId == context.Session.Id)
            .Select(o => new { o.Id, o.OrderNumber })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Order", orderId);

        var payments = await LoadPaymentDetailQuery()
            .Where(p => p.OrderId == order.Id)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return payments
            .Select(p => MapToDto(p, order.OrderNumber, ResolvePublicKey(p.Provider)))
            .ToList();
    }

    public async Task<PagedResultDto<PaymentDto>> GetBranchPaymentsAsync(
        Guid tenantId,
        Guid branchId,
        PaymentState? status,
        PaymentMethod? method,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId && p.RestaurantBranchId == branchId);

        if (status.HasValue)
        {
            query = query.Where(p => p.Status == status.Value);
        }

        if (method.HasValue)
        {
            query = query.Where(p => p.Method == method.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var pagedIds = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        if (pagedIds.Count == 0)
        {
            return new PagedResultDto<PaymentDto>([], totalCount, page, pageSize);
        }

        var payments = await LoadPaymentDetailQuery()
            .Where(p => pagedIds.Contains(p.Id))
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var orderIds = payments.Select(p => p.OrderId).Distinct().ToList();
        var orderNumbers = await _dbContext.Orders
            .AsNoTracking()
            .Where(o => orderIds.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o.OrderNumber, cancellationToken);

        var dtos = payments
            .Select(p => MapToDto(
                p,
                orderNumbers.GetValueOrDefault(p.OrderId, string.Empty),
                ResolvePublicKey(p.Provider)))
            .ToList();

        return new PagedResultDto<PaymentDto>(dtos, totalCount, page, pageSize);
    }

    public async Task<IReadOnlyList<PaymentDto>> GetOrderPaymentsAsync(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: false, cancellationToken);

        var order = await _dbContext.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderId && o.TenantId == tenantId && o.RestaurantBranchId == branchId)
            .Select(o => new { o.Id, o.OrderNumber })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Order", orderId);

        var payments = await LoadPaymentDetailQuery()
            .Where(p => p.OrderId == order.Id && p.TenantId == tenantId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return payments
            .Select(p => MapToDto(p, order.OrderNumber, ResolvePublicKey(p.Provider)))
            .ToList();
    }

    public async Task<CreatePaymentResult> RecordCashPaymentAsync(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        string? idempotencyKey,
        RecordCashPaymentRequest request,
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

        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey)
            ? null
            : ValidateIdempotencyKey(idempotencyKey);

        if (normalizedKey is not null)
        {
            var existingByKey = await LoadPaymentDetailQuery()
                .FirstOrDefaultAsync(p => p.OrderId == order.Id && p.IdempotencyKey == normalizedKey, cancellationToken);
            if (existingByKey is not null)
            {
                return new CreatePaymentResult(
                    MapToDto(existingByKey, order.OrderNumber, null),
                    IsIdempotentReplay: true);
            }
        }

        EnsureOrderAcceptsPayment(order);

        var utcNow = _timeProvider.GetUtcNow();
        var actorName = _currentUser.Email ?? _currentUser.UserId?.ToString() ?? "Staff";

        var pendingCash = await LoadPaymentDetailQuery()
            .OrderByDescending(p => p.CreatedAtUtc)
            .FirstOrDefaultAsync(
                p => p.OrderId == order.Id &&
                     p.Method == PaymentMethod.Cash &&
                     p.Status == PaymentState.Pending,
                cancellationToken);

        var rawJson = JsonSerializer.Serialize(new
        {
            collectedBy = actorName,
            notes = request.Notes,
            collectedAtUtc = utcNow
        });

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        Payment targetPayment;
        if (pendingCash is not null)
        {
            targetPayment = pendingCash;
            targetPayment.MarkCaptured(
                providerPaymentId: null,
                utcNow,
                _currentUser.UserId,
                actorName,
                PaymentTransactionType.CashRecorded,
                providerEventId: null,
                rawPayloadJson: rawJson);
        }
        else
        {
            var keyToUse = normalizedKey ?? $"cash-{order.Id:N}-{utcNow.ToUnixTimeMilliseconds()}";
            var payloadHash = ComputeHash(new { orderId, Method = PaymentMethod.Cash, request.Notes });

            targetPayment = new Payment(
                order.TenantId,
                order.RestaurantId,
                order.RestaurantBranchId,
                order.Id,
                PaymentMethod.Cash,
                PaymentProviderType.Cash,
                order.CurrencyCode,
                order.TotalAmount,
                keyToUse,
                payloadHash,
                request.Notes);

            targetPayment.MarkCaptured(
                providerPaymentId: null,
                utcNow,
                _currentUser.UserId,
                actorName,
                PaymentTransactionType.CashRecorded,
                providerEventId: null,
                rawPayloadJson: rawJson);

            _dbContext.Payments.Add(targetPayment);
        }

        order.UpdatePaymentStatus(targetPayment.ToOrderPaymentStatus(), utcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Cash payment {PaymentId} recorded for order {OrderId} by user {UserId}",
            targetPayment.Id,
            order.Id,
            _currentUser.UserId);

        await NotifyPaymentUpdatedAsync(order, cancellationToken);

        return new CreatePaymentResult(
            MapToDto(targetPayment, order.OrderNumber, null),
            IsIdempotentReplay: false);
    }

    public async Task<PaymentDto> RefundPaymentAsync(
        Guid tenantId,
        Guid branchId,
        Guid paymentId,
        RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        await _scopeGuard.EnsureBranchAccessAsync(tenantId, branchId, requireManagerOrAbove: true, cancellationToken);

        var payment = await LoadPaymentDetailQuery()
            .FirstOrDefaultAsync(
                p => p.Id == paymentId && p.TenantId == tenantId && p.RestaurantBranchId == branchId,
                cancellationToken)
            ?? throw new NotFoundException("Payment", paymentId);

        var order = await _dbContext.Orders
            .Include(o => o.Items)
            .ThenInclude(i => i.Modifiers)
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(o => o.Id == payment.OrderId, cancellationToken)
            ?? throw new NotFoundException("Order", payment.OrderId);

        var normalizedRefundKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
        if (normalizedRefundKey is not null)
        {
            var existingRefund = payment.Refunds.FirstOrDefault(r => r.IdempotencyKey == normalizedRefundKey);
            if (existingRefund is not null)
            {
                if (existingRefund.Amount != decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero) ||
                    !string.Equals(existingRefund.Reason, request.Reason.Trim(), StringComparison.Ordinal))
                {
                    throw new ConflictException("Refund IdempotencyKey was already used with different refund details.");
                }

                return MapToDto(payment, order.OrderNumber, ResolvePublicKey(payment.Provider));
            }
        }

        // Validate domain invariants before calling external payment gateway.
        if (payment.Status is not (PaymentState.Captured or PaymentState.PartiallyRefunded))
        {
            throw new DomainException("payment_not_refundable", $"Cannot refund payment in '{payment.Status}' status.");
        }

        var normalizedAmount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        var remaining = decimal.Round(payment.Amount - payment.RefundedAmount, 2, MidpointRounding.AwayFromZero);
        if (normalizedAmount <= 0m || normalizedAmount > remaining)
        {
            throw new DomainException(
                "refund_exceeds_balance",
                $"Refund amount {normalizedAmount:0.00} must be > 0 and <= remaining balance {remaining:0.00}.");
        }

        var utcNow = _timeProvider.GetUtcNow();
        var actorName = _currentUser.Email ?? _currentUser.UserId?.ToString() ?? "Manager";

        string? providerRefundId = null;
        var refundStatus = RefundStatus.Processed;
        string? rawPayloadJson;
        string? failureReason = null;

        if (payment.Provider is PaymentProviderType.Cash or PaymentProviderType.Manual)
        {
            providerRefundId = $"cash-rfnd-{Guid.NewGuid():N}"[..20];
            rawPayloadJson = JsonSerializer.Serialize(new
            {
                provider = payment.Provider.ToString(),
                amount = normalizedAmount,
                reason = request.Reason.Trim(),
                actor = actorName,
                processedAtUtc = utcNow
            });
        }
        else
        {
            if (string.IsNullOrWhiteSpace(payment.ProviderPaymentId))
            {
                throw new DomainException(
                    "missing_provider_payment_id",
                    "Online payment does not have a captured provider payment ID to refund.");
            }

            var gateway = ResolveGateway(payment.Provider);
            var gatewayRefund = await gateway.CreateRefundAsync(
                new GatewayRefundRequest(
                    payment.ProviderPaymentId,
                    normalizedAmount,
                    payment.CurrencyCode,
                    request.Reason.Trim(),
                    normalizedRefundKey),
                cancellationToken);

            providerRefundId = gatewayRefund.ProviderRefundId;
            refundStatus = gatewayRefund.Status;
            rawPayloadJson = gatewayRefund.RawPayloadJson;
            failureReason = gatewayRefund.FailureReason;
        }

        payment.RecordRefund(
            normalizedAmount,
            request.Reason,
            _currentUser.UserId,
            actorName,
            providerRefundId,
            normalizedRefundKey,
            refundStatus,
            failureReason,
            providerEventId: null,
            rawPayloadJson,
            utcNow);

        order.UpdatePaymentStatus(payment.ToOrderPaymentStatus(), utcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Refund of {Amount} {Currency} ({Status}) recorded for payment {PaymentId}",
            normalizedAmount,
            payment.CurrencyCode,
            refundStatus,
            payment.Id);

        await NotifyPaymentUpdatedAsync(order, cancellationToken);

        return MapToDto(payment, order.OrderNumber, ResolvePublicKey(payment.Provider));
    }

    public async Task<WebhookProcessingResult> ProcessWebhookAsync(
        PaymentProviderType provider,
        string rawBody,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken)
    {
        var gateway = ResolveGateway(provider);
        var parsed = gateway.VerifyAndParseWebhook(rawBody, headers);

        var alreadyProcessed = await _dbContext.PaymentTransactions
            .AsNoTracking()
            .AnyAsync(
                t => t.Provider == provider && t.ProviderEventId == parsed.EventId,
                cancellationToken);

        if (alreadyProcessed)
        {
            return new WebhookProcessingResult(
                Accepted: true,
                AlreadyProcessed: true,
                parsed.EventName,
                parsed.ProviderOrderId,
                parsed.ProviderPaymentId,
                PaymentId: null);
        }

        Payment? payment = null;
        if (!string.IsNullOrWhiteSpace(parsed.ProviderOrderId))
        {
            payment = await LoadPaymentDetailQuery()
                .FirstOrDefaultAsync(
                    p => p.Provider == provider && p.ProviderOrderId == parsed.ProviderOrderId,
                    cancellationToken);
        }

        if (payment is null && !string.IsNullOrWhiteSpace(parsed.ProviderPaymentId))
        {
            payment = await LoadPaymentDetailQuery()
                .FirstOrDefaultAsync(
                    p => p.Provider == provider && p.ProviderPaymentId == parsed.ProviderPaymentId,
                    cancellationToken);
        }

        if (payment is null)
        {
            _logger.LogWarning(
                "Verified {Provider} webhook event {EventId} ({EventName}) did not match any known payment (order={ProviderOrderId}, payment={ProviderPaymentId}).",
                provider,
                parsed.EventId,
                parsed.EventName,
                parsed.ProviderOrderId,
                parsed.ProviderPaymentId);

            return new WebhookProcessingResult(
                Accepted: true,
                AlreadyProcessed: false,
                parsed.EventName,
                parsed.ProviderOrderId,
                parsed.ProviderPaymentId,
                PaymentId: null);
        }

        var order = await _dbContext.Orders
            .Include(o => o.Items)
            .ThenInclude(i => i.Modifiers)
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(o => o.Id == payment.OrderId, cancellationToken)
            ?? throw new NotFoundException("Order", payment.OrderId);

        var utcNow = _timeProvider.GetUtcNow();
        var shouldNotify = false;

        try
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            switch (parsed.EventName.ToLowerInvariant())
            {
                case "payment.captured":
                case "order.paid":
                    ValidateWebhookAmountAndCurrency(payment, parsed);
                    shouldNotify = payment.MarkCaptured(
                        parsed.ProviderPaymentId,
                        utcNow,
                        actorUserId: null,
                        actorDisplayName: "Razorpay Webhook",
                        PaymentTransactionType.WebhookEvent,
                        parsed.EventId,
                        parsed.SanitizedPayloadJson);
                    order.UpdatePaymentStatus(payment.ToOrderPaymentStatus(), utcNow);
                    break;

                case "payment.failed":
                    shouldNotify = payment.MarkFailed(
                        parsed.ErrorCode,
                        parsed.ErrorDescription ?? "Payment failed at Razorpay.",
                        parsed.ProviderPaymentId,
                        parsed.EventId,
                        parsed.SanitizedPayloadJson,
                        utcNow);

                    var hasCapturedSibling = await _dbContext.Payments
                        .AsNoTracking()
                        .AnyAsync(
                            p => p.OrderId == order.Id &&
                                 p.Id != payment.Id &&
                                 (p.Status == PaymentState.Captured ||
                                  p.Status == PaymentState.PartiallyRefunded ||
                                  p.Status == PaymentState.Refunded),
                            cancellationToken);

                    if (!hasCapturedSibling && shouldNotify)
                    {
                        order.UpdatePaymentStatus(payment.ToOrderPaymentStatus(), utcNow);
                    }
                    break;

                case "refund.processed":
                    if (parsed.Amount.HasValue &&
                        !string.IsNullOrWhiteSpace(parsed.ProviderRefundId) &&
                        !payment.Refunds.Any(r => r.ProviderRefundId == parsed.ProviderRefundId) &&
                        payment.Status is PaymentState.Captured or PaymentState.PartiallyRefunded)
                    {
                        payment.RecordRefund(
                            parsed.Amount.Value,
                            parsed.RefundReason ?? "Processed by Razorpay",
                            actorUserId: null,
                            actorDisplayName: "Razorpay Webhook",
                            parsed.ProviderRefundId,
                            idempotencyKey: parsed.ProviderRefundId,
                            RefundStatus.Processed,
                            failureReason: null,
                            parsed.EventId,
                            parsed.SanitizedPayloadJson,
                            utcNow);
                        order.UpdatePaymentStatus(payment.ToOrderPaymentStatus(), utcNow);
                        shouldNotify = true;
                    }
                    else
                    {
                        payment.Transactions.Add(new PaymentTransaction(
                            payment.TenantId,
                            payment.Id,
                            payment.OrderId,
                            provider,
                            PaymentTransactionType.WebhookEvent,
                            parsed.EventId,
                            parsed.ProviderRefundId ?? parsed.ProviderPaymentId,
                            parsed.Amount ?? payment.Amount,
                            payment.CurrencyCode,
                            parsed.EventName,
                            parsed.SanitizedPayloadJson,
                            utcNow));
                    }
                    break;

                default:
                    payment.Transactions.Add(new PaymentTransaction(
                        payment.TenantId,
                        payment.Id,
                        payment.OrderId,
                        provider,
                        PaymentTransactionType.WebhookEvent,
                        parsed.EventId,
                        parsed.ProviderPaymentId ?? parsed.ProviderOrderId,
                        parsed.Amount ?? payment.Amount,
                        payment.CurrencyCode,
                        parsed.EventName,
                        parsed.SanitizedPayloadJson,
                        utcNow));
                    break;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            _logger.LogInformation(
                "Concurrent webhook delivery ignored cleanly for {Provider} event {EventId}",
                provider,
                parsed.EventId);
            return new WebhookProcessingResult(
                Accepted: true,
                AlreadyProcessed: true,
                parsed.EventName,
                parsed.ProviderOrderId,
                parsed.ProviderPaymentId,
                payment.Id);
        }

        if (shouldNotify)
        {
            await NotifyPaymentUpdatedAsync(order, cancellationToken);
        }

        return new WebhookProcessingResult(
            Accepted: true,
            AlreadyProcessed: false,
            parsed.EventName,
            parsed.ProviderOrderId,
            parsed.ProviderPaymentId,
            payment.Id);
    }

    private IQueryable<Payment> LoadPaymentDetailQuery() =>
        _dbContext.Payments
            .Include(p => p.Transactions.OrderByDescending(t => t.OccurredAtUtc))
            .Include(p => p.Refunds.OrderByDescending(r => r.CreatedAtUtc));

    private async Task PersistNewPaymentAsync(Payment payment, CancellationToken cancellationToken)
    {
        try
        {
            _dbContext.Payments.Add(payment);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            throw new ConflictException("Duplicate payment request detected.");
        }
    }

    private Task NotifyPaymentUpdatedAsync(Order order, CancellationToken cancellationToken)
    {
        var orderDto = MapOrderToDetailDto(order);
        return _realtimeNotifier.NotifyOrderPaymentUpdatedAsync(orderDto, order.CustomerSessionId, cancellationToken);
    }

    private IPaymentGateway ResolveGateway(PaymentProviderType provider) =>
        _gateways.FirstOrDefault(g => g.ProviderType == provider)
        ?? throw new DomainException("payment_provider_unavailable", $"No gateway registered for provider '{provider}'.");

    private string? ResolvePublicKey(PaymentProviderType provider) =>
        _gateways.FirstOrDefault(g => g.ProviderType == provider)?.PublicKeyId;

    private static void EnsureOrderAcceptsPayment(Order order)
    {
        if (order.Status is OrderStatus.Cancelled or OrderStatus.Rejected)
        {
            throw new DomainException(
                "order_not_payable",
                $"Cannot pay for an order in '{order.Status}' status.");
        }

        if (order.PaymentStatus == OrderPaymentStatus.Paid)
        {
            throw new ConflictException("Order has already been paid.");
        }
    }

    private static void ValidateWebhookAmountAndCurrency(Payment payment, ParsedWebhookEvent parsed)
    {
        if (parsed.Amount.HasValue && parsed.Amount.Value != payment.Amount)
        {
            throw new DomainException(
                "payment_amount_mismatch",
                $"Webhook amount {parsed.Amount.Value:0.00} does not match expected payment amount {payment.Amount:0.00}.");
        }

        if (!string.IsNullOrWhiteSpace(parsed.CurrencyCode) &&
            !string.Equals(parsed.CurrencyCode, payment.CurrencyCode, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException(
                "payment_currency_mismatch",
                $"Webhook currency '{parsed.CurrencyCode}' does not match expected '{payment.CurrencyCode}'.");
        }
    }

    private static string ValidateIdempotencyKey(string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) ||
            idempotencyKey.Trim().Length < 8 ||
            idempotencyKey.Trim().Length > 128)
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["IdempotencyKey"] = ["Idempotency-Key header is required and must be 8 to 128 characters."]
            });
        }

        return idempotencyKey.Trim();
    }

    private static string ComputeHash(object payload)
    {
        var json = JsonSerializer.Serialize(payload);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException pgEx && pgEx.SqlState == PostgresErrorCodes.UniqueViolation;

    private static PaymentDto MapToDto(Payment payment, string orderNumber, string? publicKeyId)
    {
        PaymentCheckoutPayloadDto? checkout = null;
        if (payment.Method == PaymentMethod.OnlineRazorpay &&
            payment.Status == PaymentState.Pending &&
            !string.IsNullOrWhiteSpace(payment.ProviderOrderId))
        {
            checkout = new PaymentCheckoutPayloadDto(
                "Razorpay",
                payment.ProviderOrderId,
                publicKeyId,
                Convert.ToInt64(decimal.Round(payment.Amount * 100m, 0, MidpointRounding.AwayFromZero)),
                payment.CurrencyCode,
                orderNumber,
                $"Order {orderNumber}");
        }

        return new PaymentDto(
            payment.Id,
            payment.OrderId,
            orderNumber,
            payment.Method,
            payment.Provider,
            payment.Status,
            payment.CurrencyCode,
            payment.Amount,
            payment.RefundedAmount,
            payment.ProviderOrderId,
            payment.ProviderPaymentId,
            payment.FailureCode,
            payment.FailureReason,
            payment.Notes,
            payment.RecordedByDisplayName,
            payment.CreatedAtUtc,
            payment.PaidAtUtc,
            checkout,
            payment.Transactions
                .OrderByDescending(t => t.OccurredAtUtc)
                .Select(t => new PaymentTransactionDto(
                    t.Id,
                    t.Provider,
                    t.Type,
                    t.ProviderEventId,
                    t.ProviderReferenceId,
                    t.Amount,
                    t.CurrencyCode,
                    t.Status,
                    t.OccurredAtUtc))
                .ToList(),
            payment.Refunds
                .OrderByDescending(r => r.CreatedAtUtc)
                .Select(r => new RefundDto(
                    r.Id,
                    r.Provider,
                    r.ProviderRefundId,
                    r.Amount,
                    r.CurrencyCode,
                    r.Status,
                    r.Reason,
                    r.FailureReason,
                    r.RequestedByDisplayName,
                    r.CreatedAtUtc,
                    r.ProcessedAtUtc))
                .ToList());
    }

    private static OrderDetailDto MapOrderToDetailDto(Order order) =>
        new(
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
            order.Items
                .OrderBy(i => i.CreatedAtUtc)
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
                        .Select(m => new OrderItemModifierDto(
                            m.Id,
                            m.ModifierId,
                            m.ModifierNameSnapshot,
                            m.PriceDelta))
                        .ToList()))
                .ToList(),
            order.StatusHistory
                .OrderBy(h => h.ChangedAtUtc)
                .Select(h => new OrderStatusHistoryDto(
                    h.Id,
                    h.FromStatus,
                    h.ToStatus,
                    h.ActorType,
                    h.ActorDisplayName,
                    h.Reason,
                    h.ChangedAtUtc))
                .ToList());
}
