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
    private readonly IValidator<UpdateBranchHoursRequest> _updateHoursValidator;
    private readonly IValidator<UpdateTenantBrandingRequest> _updateBrandingValidator;

    public RestaurantsController(
        IRestaurantManagementService restaurantService,
        IValidator<CreateRestaurantRequest> createRestaurantValidator,
        IValidator<UpdateRestaurantSettingsRequest> updateSettingsValidator,
        IValidator<CreateBranchRequest> createBranchValidator,
        IValidator<UpdateBranchRequest> updateBranchValidator,
        IValidator<UpdateBranchHoursRequest> updateHoursValidator,
        IValidator<UpdateTenantBrandingRequest> updateBrandingValidator)
    {
        _restaurantService = restaurantService;
        _createRestaurantValidator = createRestaurantValidator;
        _updateSettingsValidator = updateSettingsValidator;
        _createBranchValidator = createBranchValidator;
        _updateBranchValidator = updateBranchValidator;
        _updateHoursValidator = updateHoursValidator;
        _updateBrandingValidator = updateBrandingValidator;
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

    [HttpGet("branches/{branchId:guid}/hours")]
    [ProducesResponseType(typeof(IReadOnlyList<BranchOperatingHoursDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BranchOperatingHoursDto>>> GetBranchHours(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        return Ok(await _restaurantService.GetBranchHoursAsync(tenantId, branchId, cancellationToken));
    }

    [HttpPut("branches/{branchId:guid}/hours")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(IReadOnlyList<BranchOperatingHoursDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BranchOperatingHoursDto>>> UpdateBranchHours(
        Guid tenantId,
        Guid branchId,
        [FromBody] UpdateBranchHoursRequest request,
        CancellationToken cancellationToken)
    {
        await _updateHoursValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _restaurantService.UpdateBranchHoursAsync(tenantId, branchId, request, cancellationToken));
    }

    [HttpGet("branding")]
    [ProducesResponseType(typeof(TenantBrandingDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantBrandingDto>> GetBranding(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        return Ok(await _restaurantService.GetBrandingAsync(tenantId, cancellationToken));
    }

    [HttpPut("branding")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(TenantBrandingDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantBrandingDto>> UpdateBranding(
        Guid tenantId,
        [FromBody] UpdateTenantBrandingRequest request,
        CancellationToken cancellationToken)
    {
        await _updateBrandingValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _restaurantService.UpdateBrandingAsync(tenantId, request, cancellationToken));
    }

    [HttpPost("branding/logo")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType(typeof(TenantBrandingDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TenantBrandingDto>> UploadBrandingLogo(
        Guid tenantId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var updated = await _restaurantService.UploadBrandingLogoAsync(
            tenantId,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            cancellationToken);
        return Ok(updated);
    }
}
