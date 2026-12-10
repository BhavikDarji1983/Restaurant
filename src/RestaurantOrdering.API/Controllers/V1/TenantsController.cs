using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Security;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Tenants;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = AuthPolicies.TenantMember)]
[Route("api/v{version:apiVersion}/tenants/{tenantId:guid}")]
public sealed class TenantsController : ControllerBase
{
    private readonly ITenantAccessService _tenantAccessService;
    private readonly IValidator<CreateStaffUserRequest> _createStaffValidator;

    public TenantsController(
        ITenantAccessService tenantAccessService,
        IValidator<CreateStaffUserRequest> createStaffValidator)
    {
        _tenantAccessService = tenantAccessService;
        _createStaffValidator = createStaffValidator;
    }

    [HttpGet("branches")]
    [ProducesResponseType(typeof(IReadOnlyList<BranchSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<BranchSummaryDto>>> GetBranches(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var branches = await _tenantAccessService.GetTenantBranchesAsync(tenantId, cancellationToken);
        return Ok(branches);
    }

    [HttpGet("branches/{branchId:guid}/staff")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(IReadOnlyList<StaffMemberDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<StaffMemberDto>>> GetBranchStaff(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        var staff = await _tenantAccessService.GetBranchStaffAsync(tenantId, branchId, cancellationToken);
        return Ok(staff);
    }

    [HttpPost("staff")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(StaffMemberDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffMemberDto>> CreateStaff(
        Guid tenantId,
        [FromBody] CreateStaffUserRequest request,
        CancellationToken cancellationToken)
    {
        await _createStaffValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _tenantAccessService.CreateStaffUserAsync(tenantId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("branches/{branchId:guid}/assignments/{userId:guid}")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateBranchAssignment(
        Guid tenantId,
        Guid branchId,
        Guid userId,
        [FromBody] UpdateBranchAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        await _tenantAccessService.UpdateBranchAssignmentAsync(
            tenantId,
            branchId,
            userId,
            request,
            cancellationToken);
        return NoContent();
    }
}
