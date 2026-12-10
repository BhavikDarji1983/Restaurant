using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Security;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Menu;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = AuthPolicies.TenantMember)]
[Route("api/v{version:apiVersion}/tenants/{tenantId:guid}/branches/{branchId:guid}/menu")]
public sealed class BranchMenuController : ControllerBase
{
    private readonly IBranchMenuAvailabilityService _availabilityService;
    private readonly IValidator<UpdateBranchMenuItemAvailabilityRequest> _validator;

    public BranchMenuController(
        IBranchMenuAvailabilityService availabilityService,
        IValidator<UpdateBranchMenuItemAvailabilityRequest> validator)
    {
        _availabilityService = availabilityService;
        _validator = validator;
    }

    [HttpGet("availability")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(IReadOnlyList<BranchMenuItemAvailabilityDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BranchMenuItemAvailabilityDto>>> GetAvailability(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        return Ok(await _availabilityService.GetBranchAvailabilityAsync(tenantId, branchId, cancellationToken));
    }

    [HttpPut("items/{menuItemId:guid}/availability")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(BranchMenuItemAvailabilityDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BranchMenuItemAvailabilityDto>> UpdateAvailability(
        Guid tenantId,
        Guid branchId,
        Guid menuItemId,
        [FromBody] UpdateBranchMenuItemAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _availabilityService.UpsertAvailabilityAsync(
            tenantId,
            branchId,
            menuItemId,
            request,
            cancellationToken));
    }
}
