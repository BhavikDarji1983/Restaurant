using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Ordering;

public sealed class Order : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid RestaurantTableId { get; private set; }
    public Guid CustomerSessionId { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string RequestPayloadHash { get; private set; } = string.Empty;

    public OrderStatus Status { get; private set; } = OrderStatus.Pending;
    public OrderPaymentStatus PaymentStatus { get; private set; } = OrderPaymentStatus.Unpaid;

    public string CurrencyCode { get; private set; } = "INR";
    public decimal TaxRatePercent { get; private set; }
    public decimal ServiceChargePercent { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal ServiceChargeAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal TotalAmount { get; private set; }

    public string TableNumberSnapshot { get; private set; } = string.Empty;
    public string? CustomerNotes { get; private set; }

    public DateTimeOffset PlacedAtUtc { get; private set; }
    public DateTimeOffset? ConfirmedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }

    public ICollection<OrderItem> Items { get; private set; } = new List<OrderItem>();
    public ICollection<OrderStatusHistory> StatusHistory { get; private set; } = new List<OrderStatusHistory>();

    private Order()
    {
    }

    public Order(
        Guid tenantId,
        Guid restaurantId,
        Guid restaurantBranchId,
        Guid restaurantTableId,
        Guid customerSessionId,
        string orderNumber,
        string idempotencyKey,
        string requestPayloadHash,
        string currencyCode,
        decimal taxRatePercent,
        decimal serviceChargePercent,
        PricingSummary pricing,
        string tableNumberSnapshot,
        string? customerNotes,
        DateTimeOffset placedAtUtc)
    {
        if (tenantId == Guid.Empty ||
            restaurantId == Guid.Empty ||
            restaurantBranchId == Guid.Empty ||
            restaurantTableId == Guid.Empty ||
            customerSessionId == Guid.Empty)
        {
            throw new DomainException("invalid_order_scope", "All order scope IDs are required.");
        }

        if (string.IsNullOrWhiteSpace(orderNumber) ||
            string.IsNullOrWhiteSpace(idempotencyKey) ||
            string.IsNullOrWhiteSpace(requestPayloadHash))
        {
            throw new DomainException("invalid_order_identifiers", "OrderNumber, IdempotencyKey, and RequestPayloadHash are required.");
        }

        TenantId = tenantId;
        RestaurantId = restaurantId;
        RestaurantBranchId = restaurantBranchId;
        RestaurantTableId = restaurantTableId;
        CustomerSessionId = customerSessionId;
        OrderNumber = orderNumber.Trim();
        IdempotencyKey = idempotencyKey.Trim();
        RequestPayloadHash = requestPayloadHash;
        Status = OrderStatus.Pending;
        PaymentStatus = OrderPaymentStatus.Unpaid;
        CurrencyCode = currencyCode.Trim().ToUpperInvariant();
        TaxRatePercent = taxRatePercent;
        ServiceChargePercent = serviceChargePercent;
        Subtotal = pricing.Subtotal;
        DiscountAmount = 0m;
        ServiceChargeAmount = pricing.ServiceChargeAmount;
        TaxAmount = pricing.TaxAmount;
        TotalAmount = pricing.TotalAmount;
        TableNumberSnapshot = tableNumberSnapshot.Trim();
        CustomerNotes = string.IsNullOrWhiteSpace(customerNotes) ? null : customerNotes.Trim();
        PlacedAtUtc = placedAtUtc;

        StatusHistory.Add(new OrderStatusHistory(
            tenantId,
            Id,
            null,
            OrderStatus.Pending,
            "Guest",
            null,
            $"Table {TableNumberSnapshot}",
            "Order placed",
            placedAtUtc));
    }

    public void AddItem(OrderItem item)
    {
        Items.Add(item);
    }

    public void TransitionStatus(
        OrderStatus nextStatus,
        string actorType,
        Guid? actorUserId,
        string? actorDisplayName,
        string? reason,
        DateTimeOffset utcNow)
    {
        if (!OrderStateMachine.IsValidTransition(Status, nextStatus))
        {
            throw new DomainException(
                "invalid_order_transition",
                $"Cannot transition order from '{Status}' to '{nextStatus}'.");
        }

        var previousStatus = Status;
        Status = nextStatus;

        switch (nextStatus)
        {
            case OrderStatus.Confirmed:
                ConfirmedAtUtc ??= utcNow;
                break;
            case OrderStatus.Completed:
                CompletedAtUtc ??= utcNow;
                break;
            case OrderStatus.Rejected:
            case OrderStatus.Cancelled:
                CancelledAtUtc ??= utcNow;
                break;
        }

        SetUpdated(utcNow);
        StatusHistory.Add(new OrderStatusHistory(
            TenantId,
            Id,
            previousStatus,
            nextStatus,
            actorType,
            actorUserId,
            actorDisplayName,
            reason,
            utcNow));
    }

    public void UpdatePaymentStatus(OrderPaymentStatus paymentStatus, DateTimeOffset utcNow)
    {
        PaymentStatus = paymentStatus;
        SetUpdated(utcNow);
    }
}

public sealed class OrderItem : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid MenuItemId { get; private set; }
    public Guid? VariantId { get; private set; }

    public string ItemNameSnapshot { get; private set; } = string.Empty;
    public string? VariantNameSnapshot { get; private set; }
    public decimal UnitBasePrice { get; private set; }
    public decimal ModifiersUnitDelta { get; private set; }
    public decimal UnitEffectivePrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal LineTaxAmount { get; private set; }
    public decimal LineTotal { get; private set; }
    public string? SpecialInstructions { get; private set; }

    public ICollection<OrderItemModifier> Modifiers { get; private set; } = new List<OrderItemModifier>();

    private OrderItem()
    {
    }

    public OrderItem(
        Guid tenantId,
        Guid orderId,
        Guid menuItemId,
        Guid? variantId,
        string itemNameSnapshot,
        string? variantNameSnapshot,
        decimal unitBasePrice,
        decimal modifiersUnitDelta,
        int quantity,
        decimal taxRatePercent,
        string? specialInstructions)
    {
        TenantId = tenantId;
        OrderId = orderId;
        MenuItemId = menuItemId;
        VariantId = variantId;
        ItemNameSnapshot = itemNameSnapshot.Trim();
        VariantNameSnapshot = string.IsNullOrWhiteSpace(variantNameSnapshot) ? null : variantNameSnapshot.Trim();
        UnitBasePrice = decimal.Round(unitBasePrice, 2, MidpointRounding.AwayFromZero);
        ModifiersUnitDelta = decimal.Round(modifiersUnitDelta, 2, MidpointRounding.AwayFromZero);
        UnitEffectivePrice = decimal.Round(UnitBasePrice + ModifiersUnitDelta, 2, MidpointRounding.AwayFromZero);
        Quantity = quantity;
        LineTotal = OrderPricingCalculator.CalculateLineTotal(UnitBasePrice, ModifiersUnitDelta, quantity);
        LineTaxAmount = decimal.Round(LineTotal * (taxRatePercent / 100m), 2, MidpointRounding.AwayFromZero);
        SpecialInstructions = string.IsNullOrWhiteSpace(specialInstructions) ? null : specialInstructions.Trim();
    }

    public void AddModifier(OrderItemModifier modifier)
    {
        Modifiers.Add(modifier);
    }
}

public sealed class OrderItemModifier : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid OrderItemId { get; private set; }
    public Guid ModifierId { get; private set; }
    public string ModifierNameSnapshot { get; private set; } = string.Empty;
    public decimal PriceDelta { get; private set; }

    private OrderItemModifier()
    {
    }

    public OrderItemModifier(
        Guid tenantId,
        Guid orderItemId,
        Guid modifierId,
        string modifierNameSnapshot,
        decimal priceDelta)
    {
        TenantId = tenantId;
        OrderItemId = orderItemId;
        ModifierId = modifierId;
        ModifierNameSnapshot = modifierNameSnapshot.Trim();
        PriceDelta = decimal.Round(priceDelta, 2, MidpointRounding.AwayFromZero);
    }
}

public sealed class OrderStatusHistory : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid OrderId { get; private set; }
    public OrderStatus? FromStatus { get; private set; }
    public OrderStatus ToStatus { get; private set; }
    public string ActorType { get; private set; } = string.Empty;
    public Guid? ActorUserId { get; private set; }
    public string? ActorDisplayName { get; private set; }
    public string? Reason { get; private set; }
    public DateTimeOffset ChangedAtUtc { get; private set; }

    private OrderStatusHistory()
    {
    }

    public OrderStatusHistory(
        Guid tenantId,
        Guid orderId,
        OrderStatus? fromStatus,
        OrderStatus toStatus,
        string actorType,
        Guid? actorUserId,
        string? actorDisplayName,
        string? reason,
        DateTimeOffset changedAtUtc)
    {
        TenantId = tenantId;
        OrderId = orderId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        ActorType = actorType.Trim();
        ActorUserId = actorUserId;
        ActorDisplayName = string.IsNullOrWhiteSpace(actorDisplayName) ? null : actorDisplayName.Trim();
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        ChangedAtUtc = changedAtUtc;
    }
}
