using RestaurantOrdering.Domain.Common;

namespace RestaurantOrdering.Domain.Tenants;

public sealed record BranchDayHours(
    DayOfWeek Day,
    bool IsClosed,
    string OpenTime,
    string CloseTime);

public sealed class RestaurantBranch : BaseEntity
{
    public Guid TenantId { get; private set; }
    public Guid RestaurantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public string TimeZoneId { get; private set; } = "UTC";
    public string? OperatingHoursJson { get; private set; }
    public bool IsActive { get; private set; } = true;

    private RestaurantBranch()
    {
    }

    public RestaurantBranch(
        Guid tenantId,
        Guid restaurantId,
        string name,
        string code,
        string timeZoneId = "UTC")
    {
        if (tenantId == Guid.Empty || restaurantId == Guid.Empty)
        {
            throw new DomainException("invalid_branch_scope", "TenantId and RestaurantId are required.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_branch_name", "Branch name is required.");
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            throw new DomainException("invalid_branch_code", "Branch code is required.");
        }

        TenantId = tenantId;
        RestaurantId = restaurantId;
        UpdateDetails(name, code, timeZoneId, true);
    }

    public void UpdateDetails(string name, string code, string timeZoneId, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("invalid_branch_name", "Branch name is required.");
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            throw new DomainException("invalid_branch_code", "Branch code is required.");
        }

        Name = name.Trim();
        Code = code.Trim().ToUpperInvariant();
        TimeZoneId = string.IsNullOrWhiteSpace(timeZoneId) ? "UTC" : timeZoneId.Trim();
        IsActive = isActive;
    }

    public void SetOperatingHoursJson(string? operatingHoursJson)
    {
        OperatingHoursJson = string.IsNullOrWhiteSpace(operatingHoursJson) ? null : operatingHoursJson;
    }
}
