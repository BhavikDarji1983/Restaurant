using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tables;

public sealed class QrCodeToken : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantBranchId { get; private set; }
    public Guid RestaurantTableId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public string TokenHint { get; private set; } = string.Empty;
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string? RevokedReason { get; private set; }

    private QrCodeToken()
    {
    }

    public QrCodeToken(
        Guid tenantId,
        Guid restaurantBranchId,
        Guid restaurantTableId,
        string tokenHash,
        string tokenHint,
        DateTimeOffset? expiresAtUtc = null)
    {
        if (tenantId == Guid.Empty || restaurantBranchId == Guid.Empty || restaurantTableId == Guid.Empty)
        {
            throw new DomainException("invalid_qr_scope", "TenantId, BranchId, and TableId are required.");
        }

        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new DomainException("invalid_qr_hash", "TokenHash is required.");
        }

        if (string.IsNullOrWhiteSpace(tokenHint))
        {
            throw new DomainException("invalid_qr_hint", "TokenHint is required.");
        }

        TenantId = tenantId;
        RestaurantBranchId = restaurantBranchId;
        RestaurantTableId = restaurantTableId;
        TokenHash = tokenHash;
        TokenHint = tokenHint.Trim();
        ExpiresAtUtc = expiresAtUtc;
    }

    public bool IsRevoked => RevokedAtUtc.HasValue;

    public bool IsExpired(DateTimeOffset utcNow) =>
        ExpiresAtUtc.HasValue && utcNow >= ExpiresAtUtc.Value;

    public bool IsActive(DateTimeOffset utcNow) => !IsRevoked && !IsExpired(utcNow);

    public void Revoke(DateTimeOffset utcNow, string reason)
    {
        if (RevokedAtUtc.HasValue)
        {
            return;
        }

        RevokedAtUtc = utcNow;
        RevokedReason = string.IsNullOrWhiteSpace(reason) ? "revoked" : reason.Trim();
        SetUpdated(utcNow);
    }
}
