using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Identity;

public sealed class UserRefreshToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid FamilyId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    public string? RevokedReason { get; private set; }

    private UserRefreshToken()
    {
    }

    public UserRefreshToken(
        Guid userId,
        Guid? tenantId,
        Guid familyId,
        string tokenHash,
        DateTimeOffset expiresAtUtc)
    {
        if (userId == Guid.Empty || familyId == Guid.Empty)
        {
            throw new DomainException("invalid_refresh_token", "UserId and FamilyId are required.");
        }

        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new DomainException("invalid_refresh_token", "TokenHash is required.");
        }

        UserId = userId;
        TenantId = tenantId;
        FamilyId = familyId;
        TokenHash = tokenHash;
        ExpiresAtUtc = expiresAtUtc;
    }

    public bool IsRevoked => RevokedAtUtc.HasValue;

    public bool IsExpired(DateTimeOffset utcNow) => utcNow >= ExpiresAtUtc;

    public bool IsActive(DateTimeOffset utcNow) => !IsRevoked && !IsExpired(utcNow);

    public void Revoke(DateTimeOffset utcNow, string reason, string? replacedByTokenHash = null)
    {
        if (RevokedAtUtc.HasValue)
        {
            return;
        }

        RevokedAtUtc = utcNow;
        RevokedReason = reason;
        ReplacedByTokenHash = replacedByTokenHash;
        SetUpdated(utcNow);
    }
}
