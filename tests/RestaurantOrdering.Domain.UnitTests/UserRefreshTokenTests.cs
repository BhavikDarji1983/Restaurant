using RestaurantOrdering.Domain.Identity;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class UserRefreshTokenTests
{
    [Fact]
    public void IsActive_WhenUnrevokedAndNotExpired_ReturnsTrue()
    {
        var now = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var token = new UserRefreshToken(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "hash_abc123",
            now.AddDays(7));

        Assert.True(token.IsActive(now));
        Assert.False(token.IsRevoked);
        Assert.False(token.IsExpired(now));
    }

    [Fact]
    public void IsActive_WhenExpired_ReturnsFalse()
    {
        var now = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var token = new UserRefreshToken(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "hash_abc123",
            now.AddMinutes(5));

        Assert.False(token.IsActive(now.AddMinutes(5)));
        Assert.True(token.IsExpired(now.AddMinutes(5)));
    }

    [Fact]
    public void Revoke_MarksTokenRevokedAndPreservesOriginalReason()
    {
        var now = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var token = new UserRefreshToken(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "hash_abc123",
            now.AddDays(7));

        token.Revoke(now.AddMinutes(1), "rotated", "hash_next");
        token.Revoke(now.AddMinutes(2), "reuse_detected");

        Assert.True(token.IsRevoked);
        Assert.False(token.IsActive(now.AddMinutes(1)));
        Assert.Equal("rotated", token.RevokedReason);
        Assert.Equal("hash_next", token.ReplacedByTokenHash);
    }
}
