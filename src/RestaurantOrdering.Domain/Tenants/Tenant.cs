using System.Text.RegularExpressions;
using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tenants;

public sealed partial class Tenant : BaseEntity
{
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    public string? BrandDisplayName { get; private set; }
    public string? PrimaryColorHex { get; private set; }
    public string? LogoUrl { get; private set; }
    public string? SupportEmail { get; private set; }
    public string? SupportPhone { get; private set; }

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

    public void UpdateBranding(
        string? brandDisplayName,
        string? primaryColorHex,
        string? logoUrl,
        string? supportEmail,
        string? supportPhone)
    {
        var normalizedColor = string.IsNullOrWhiteSpace(primaryColorHex) ? null : primaryColorHex.Trim();
        if (normalizedColor is not null && !HexColorRegex().IsMatch(normalizedColor))
        {
            throw new DomainException("invalid_brand_color", "Primary color must be a 6-digit hex code like #B45309.");
        }

        BrandDisplayName = string.IsNullOrWhiteSpace(brandDisplayName) ? null : brandDisplayName.Trim();
        PrimaryColorHex = normalizedColor?.ToUpperInvariant();
        LogoUrl = string.IsNullOrWhiteSpace(logoUrl) ? null : logoUrl.Trim();
        SupportEmail = string.IsNullOrWhiteSpace(supportEmail) ? null : supportEmail.Trim();
        SupportPhone = string.IsNullOrWhiteSpace(supportPhone) ? null : supportPhone.Trim();
    }

    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColorRegex();
}
