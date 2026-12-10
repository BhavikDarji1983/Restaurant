namespace RestaurantOrdering.Domain.Common;

/// <summary>
/// Base entity with UUID primary key and UTC audit timestamps.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void SetCreated(DateTimeOffset utcNow)
    {
        if (Id == Guid.Empty)
        {
            Id = Guid.NewGuid();
        }

        CreatedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
    }

    public void SetUpdated(DateTimeOffset utcNow)
    {
        UpdatedAtUtc = utcNow;
    }
}
