using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tenants;

public sealed class Tenant : BaseEntity
{
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    private Tenant()
    {
    }

    public Tenant(string name, string slug)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_tenant_name", "Tenant name is required.");
        }

        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new DomainException("invalid_tenant_slug", "Tenant slug is required.");
        }

        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        IsActive = true;
    }

    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;
}
