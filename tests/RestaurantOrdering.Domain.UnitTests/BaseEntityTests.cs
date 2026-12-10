using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.UnitTests;

public sealed class BaseEntityTests
{
    private sealed class TestEntity : BaseEntity
    {
    }

    [Fact]
    public void SetCreated_AssignsTimestampsAndNonEmptyGuid()
    {
        var entity = new TestEntity();
        var createdAt = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

        entity.SetCreated(createdAt);

        Assert.NotEqual(Guid.Empty, entity.Id);
        Assert.Equal(createdAt, entity.CreatedAtUtc);
        Assert.Equal(createdAt, entity.UpdatedAtUtc);
    }

    [Fact]
    public void SetUpdated_UpdatesOnlyUpdatedAtUtc()
    {
        var entity = new TestEntity();
        var createdAt = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
        var updatedAt = createdAt.AddMinutes(15);

        entity.SetCreated(createdAt);
        entity.SetUpdated(updatedAt);

        Assert.Equal(createdAt, entity.CreatedAtUtc);
        Assert.Equal(updatedAt, entity.UpdatedAtUtc);
    }

    [Fact]
    public void DomainException_PreservesErrorCodeAndMessage()
    {
        var ex = new DomainException("invalid_state", "Transition is not allowed.");

        Assert.Equal("invalid_state", ex.ErrorCode);
        Assert.Equal("Transition is not allowed.", ex.Message);
    }
}
