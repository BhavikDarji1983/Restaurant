using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tenants;

public sealed class Restaurant : BaseEntity
{
    public Guid TenantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    private Restaurant()
    {
    }

    public Restaurant(Guid tenantId, string name, string slug)
    {
        if (tenantId == Guid.Empty)
        {
            throw new DomainException("invalid_tenant", "TenantId is required.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_restaurant_name", "Restaurant name is required.");
        }

        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new DomainException("invalid_restaurant_slug", "Restaurant slug is required.");
        }

        TenantId = tenantId;
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        IsActive = true;
    }
}
