namespace RestaurantOrdering.Application.Common.Interfaces;

public interface ICurrentUserService
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    Guid? TenantId { get; }
    string? Email { get; }
    IReadOnlyCollection<string> Roles { get; }
    bool IsPlatformAdmin { get; }
    bool IsTenantOwner { get; }
}
