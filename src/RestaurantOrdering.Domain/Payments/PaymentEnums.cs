namespace RestaurantOrdering.Domain.Payments;

public enum PaymentMethod
{
    Cash = 0,
    OnlineRazorpay = 1,
    ManualCounter = 2
}

public enum PaymentProviderType
{
    Cash = 0,
    Manual = 1,
    Razorpay = 2
}

public enum PaymentState
{
    Pending = 0,
    Authorized = 1,
    Captured = 2,
    PartiallyRefunded = 3,
    Refunded = 4,
    Failed = 5,
    Cancelled = 6
}

public enum PaymentTransactionType
{
    CreateOrder = 0,
    Authorization = 1,
    Capture = 2,
    WebhookEvent = 3,
    Refund = 4,
    CashRecorded = 5,
    Failure = 6
}

public enum RefundStatus
{
    Pending = 0,
    Processed = 1,
    Failed = 2
}
