namespace RestaurantOrdering.Application.Features.Tenants;

public sealed record BranchSummaryDto(
    Guid Id,
    Guid TenantId,
    Guid RestaurantId,
    string Name,
    string Code,
    string TimeZoneId,
    bool IsActive);

public sealed record StaffMemberDto(
    Guid UserId,
    string Email,
    string FullName,
    bool IsActive,
    IReadOnlyList<string> Roles,
    IReadOnlyList<Guid> AssignedBranchIds);

public sealed record CreateStaffUserRequest(
    string Email,
    string FullName,
    string Password,
    string Role,
    IReadOnlyList<Guid> BranchIds);

public sealed record UpdateBranchAssignmentRequest(bool IsActive);
