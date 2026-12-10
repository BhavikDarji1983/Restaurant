using RestaurantOrdering.Domain.Common;
using RestaurantOrdering.Domain.Tables;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class QrCodeTokenAndSessionTests
{
    [Fact]
    public void QrCodeToken_IsActive_RespectsRevocationAndExpiry()
    {
        var now = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);
        var token = new QrCodeToken(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "sha256_hash_value",
            "abc123...",
            now.AddDays(30));

        Assert.True(token.IsActive(now));
        Assert.False(token.IsActive(now.AddDays(30)));

        token.Revoke(now.AddHours(1), "rotated");
        Assert.True(token.IsRevoked);
        Assert.False(token.IsActive(now.AddHours(1)));
        Assert.Equal("rotated", token.RevokedReason);
    }

    [Fact]
    public void CustomerSession_TouchAndClose_EnforceActiveState()
    {
        var now = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);
        var session = new CustomerSession(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "session_hash",
            now,
            now.AddHours(3));

        Assert.True(session.IsActive(now));
        session.Touch(now.AddMinutes(10));
        Assert.Equal(now.AddMinutes(10), session.LastActivityAtUtc);

        session.Close(now.AddMinutes(20));
        Assert.True(session.IsClosed);
        Assert.False(session.IsActive(now.AddMinutes(20)));
        Assert.Throws<DomainException>(() => session.Touch(now.AddMinutes(21)));
    }

    [Fact]
    public void RestaurantSettings_ValidatesCurrencyAndRates()
    {
        var settings = new RestaurantSettings(Guid.NewGuid(), Guid.NewGuid(), "inr", 5.5m, 2.5m, true, 120);
        Assert.Equal("INR", settings.CurrencyCode);
        Assert.Equal(5.50m, settings.TaxRatePercent);

        Assert.Throws<DomainException>(() =>
            settings.Update("US", 5m, 0m, true, 120));
        Assert.Throws<DomainException>(() =>
            settings.Update("USD", 105m, 0m, true, 120));
        Assert.Throws<DomainException>(() =>
            settings.Update("USD", 5m, 0m, true, 5));
    }

    [Fact]
    public void RestaurantTable_ValidatesCapacity()
    {
        Assert.Throws<DomainException>(() =>
            new RestaurantTable(Guid.NewGuid(), Guid.NewGuid(), "T-01", 0));

        var table = new RestaurantTable(Guid.NewGuid(), Guid.NewGuid(), " T-01 ", 4);
        Assert.Equal("T-01", table.TableNumber);
        Assert.True(table.IsActive);
    }
}
