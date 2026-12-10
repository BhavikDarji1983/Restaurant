namespace RestaurantOrdering.Application.Features.Tenants;

public interface ITenantAccessService
{
    Task<IReadOnlyList<BranchSummaryDto>> GetTenantBranchesAsync(
        Guid tenantId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<StaffMemberDto>> GetBranchStaffAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken);

    Task<StaffMemberDto> CreateStaffUserAsync(
        Guid tenantId,
        CreateStaffUserRequest request,
        CancellationToken cancellationToken);

    Task UpdateBranchAssignmentAsync(
        Guid tenantId,
        Guid branchId,
        Guid userId,
        UpdateBranchAssignmentRequest request,
        CancellationToken cancellationToken);
}
