using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tables;

public sealed class CustomerSession : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid RestaurantTableId { get; private set; }
    public Guid QrCodeTokenId { get; private set; }
    public string SessionTokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset LastActivityAtUtc { get; private set; }
    public DateTimeOffset? ClosedAtUtc { get; private set; }

    private CustomerSession()
    {
    }

    public CustomerSession(
        Guid tenantId,
        Guid restaurantId,
        Guid restaurantBranchId,
        Guid restaurantTableId,
        Guid qrCodeTokenId,
        string sessionTokenHash,
        DateTimeOffset utcNow,
        DateTimeOffset expiresAtUtc)
    {
        if (tenantId == Guid.Empty ||
            restaurantId == Guid.Empty ||
            restaurantBranchId == Guid.Empty ||
            restaurantTableId == Guid.Empty ||
            qrCodeTokenId == Guid.Empty)
        {
            throw new DomainException("invalid_session_scope", "All session scope IDs are required.");
        }

        if (string.IsNullOrWhiteSpace(sessionTokenHash))
        {
            throw new DomainException("invalid_session_hash", "SessionTokenHash is required.");
        }

        if (expiresAtUtc <= utcNow)
        {
            throw new DomainException("invalid_session_expiry", "Session expiry must be in the future.");
        }

        TenantId = tenantId;
        RestaurantId = restaurantId;
        RestaurantBranchId = restaurantBranchId;
        RestaurantTableId = restaurantTableId;
        QrCodeTokenId = qrCodeTokenId;
        SessionTokenHash = sessionTokenHash;
        LastActivityAtUtc = utcNow;
        ExpiresAtUtc = expiresAtUtc;
    }

    public bool IsClosed => ClosedAtUtc.HasValue;

    public bool IsExpired(DateTimeOffset utcNow) => utcNow >= ExpiresAtUtc;

    public bool IsActive(DateTimeOffset utcNow) => !IsClosed && !IsExpired(utcNow);

    public void Touch(DateTimeOffset utcNow)
    {
        if (!IsActive(utcNow))
        {
            throw new DomainException("session_inactive", "Cannot touch an inactive customer session.");
        }

        LastActivityAtUtc = utcNow;
        SetUpdated(utcNow);
    }

    public void Close(DateTimeOffset utcNow)
    {
        if (ClosedAtUtc.HasValue)
        {
            return;
        }

        ClosedAtUtc = utcNow;
        SetUpdated(utcNow);
    }
}
