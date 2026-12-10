using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Security;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Restaurants;
using RestaurantOrdering.Application.Features.Tenants;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = AuthPolicies.TenantMember)]
[Route("api/v{version:apiVersion}/tenants/{tenantId:guid}")]
public sealed class RestaurantsController : ControllerBase
{
    private readonly IRestaurantManagementService _restaurantService;
    private readonly IValidator<CreateRestaurantRequest> _createRestaurantValidator;
    private readonly IValidator<UpdateRestaurantSettingsRequest> _updateSettingsValidator;
    private readonly IValidator<CreateBranchRequest> _createBranchValidator;
    private readonly IValidator<UpdateBranchRequest> _updateBranchValidator;

    public RestaurantsController(
        IRestaurantManagementService restaurantService,
        IValidator<CreateRestaurantRequest> createRestaurantValidator,
        IValidator<UpdateRestaurantSettingsRequest> updateSettingsValidator,
        IValidator<CreateBranchRequest> createBranchValidator,
        IValidator<UpdateBranchRequest> updateBranchValidator)
    {
        _restaurantService = restaurantService;
        _createRestaurantValidator = createRestaurantValidator;
        _updateSettingsValidator = updateSettingsValidator;
        _createBranchValidator = createBranchValidator;
        _updateBranchValidator = updateBranchValidator;
    }

    [HttpGet("restaurants")]
    [ProducesResponseType(typeof(IReadOnlyList<RestaurantDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RestaurantDto>>> GetRestaurants(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        var items = await _restaurantService.GetRestaurantsAsync(tenantId, cancellationToken);
        return Ok(items);
    }

    [HttpPost("restaurants")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(RestaurantDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<RestaurantDto>> CreateRestaurant(
        Guid tenantId,
        [FromBody] CreateRestaurantRequest request,
        CancellationToken cancellationToken)
    {
        await _createRestaurantValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _restaurantService.CreateRestaurantAsync(tenantId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("restaurants/{restaurantId:guid}/settings")]
    [ProducesResponseType(typeof(RestaurantSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RestaurantSettingsDto>> GetSettings(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        var settings = await _restaurantService.GetSettingsAsync(tenantId, restaurantId, cancellationToken);
        return Ok(settings);
    }

    [HttpPut("restaurants/{restaurantId:guid}/settings")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(RestaurantSettingsDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RestaurantSettingsDto>> UpdateSettings(
        Guid tenantId,
        Guid restaurantId,
        [FromBody] UpdateRestaurantSettingsRequest request,
        CancellationToken cancellationToken)
    {
        await _updateSettingsValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var updated = await _restaurantService.UpdateSettingsAsync(tenantId, restaurantId, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("restaurants/{restaurantId:guid}/branches")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(BranchSummaryDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<BranchSummaryDto>> CreateBranch(
        Guid tenantId,
        Guid restaurantId,
        [FromBody] CreateBranchRequest request,
        CancellationToken cancellationToken)
    {
        await _createBranchValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _restaurantService.CreateBranchAsync(tenantId, restaurantId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("branches/{branchId:guid}")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(BranchSummaryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BranchSummaryDto>> UpdateBranch(
        Guid tenantId,
        Guid branchId,
        [FromBody] UpdateBranchRequest request,
        CancellationToken cancellationToken)
    {
        await _updateBranchValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var updated = await _restaurantService.UpdateBranchAsync(tenantId, branchId, request, cancellationToken);
        return Ok(updated);
    }
}
