using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Security;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Menu;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Tenants;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = AuthPolicies.TenantMember)]
[Route("api/v{version:apiVersion}/tenants/{tenantId:guid}/restaurants/{restaurantId:guid}/menu")]
public sealed class MenuController : ControllerBase
{
    private readonly IMenuManagementService _menuService;
    private readonly IMenuImportService _importService;
    private readonly IMenuBrochureService _brochureService;
    private readonly IValidator<CreateMenuCategoryRequest> _createCategoryValidator;
    private readonly IValidator<UpdateMenuCategoryRequest> _updateCategoryValidator;
    private readonly IValidator<CreateMenuItemRequest> _createItemValidator;
    private readonly IValidator<UpdateMenuItemRequest> _updateItemValidator;
    private readonly IValidator<CreateMenuItemVariantRequest> _createVariantValidator;
    private readonly IValidator<UpdateMenuItemVariantRequest> _updateVariantValidator;
    private readonly IValidator<CreateModifierGroupRequest> _createGroupValidator;
    private readonly IValidator<UpdateModifierGroupRequest> _updateGroupValidator;
    private readonly IValidator<CreateModifierRequest> _createModifierValidator;
    private readonly IValidator<UpdateModifierRequest> _updateModifierValidator;
    private readonly IValidator<ConfirmMenuImportRequest> _confirmImportValidator;
    private readonly IValidator<SaveMenuBrochureRequest> _saveBrochureValidator;
    private readonly IValidator<UpdateQrDisplayModeRequest> _qrDisplayModeValidator;

    public MenuController(
        IMenuManagementService menuService,
        IMenuImportService importService,
        IMenuBrochureService brochureService,
        IValidator<CreateMenuCategoryRequest> createCategoryValidator,
        IValidator<UpdateMenuCategoryRequest> updateCategoryValidator,
        IValidator<CreateMenuItemRequest> createItemValidator,
        IValidator<UpdateMenuItemRequest> updateItemValidator,
        IValidator<CreateMenuItemVariantRequest> createVariantValidator,
        IValidator<UpdateMenuItemVariantRequest> updateVariantValidator,
        IValidator<CreateModifierGroupRequest> createGroupValidator,
        IValidator<UpdateModifierGroupRequest> updateGroupValidator,
        IValidator<CreateModifierRequest> createModifierValidator,
        IValidator<UpdateModifierRequest> updateModifierValidator,
        IValidator<ConfirmMenuImportRequest> confirmImportValidator,
        IValidator<SaveMenuBrochureRequest> saveBrochureValidator,
        IValidator<UpdateQrDisplayModeRequest> qrDisplayModeValidator)
    {
        _menuService = menuService;
        _importService = importService;
        _brochureService = brochureService;
        _createCategoryValidator = createCategoryValidator;
        _updateCategoryValidator = updateCategoryValidator;
        _createItemValidator = createItemValidator;
        _updateItemValidator = updateItemValidator;
        _createVariantValidator = createVariantValidator;
        _updateVariantValidator = updateVariantValidator;
        _createGroupValidator = createGroupValidator;
        _updateGroupValidator = updateGroupValidator;
        _createModifierValidator = createModifierValidator;
        _updateModifierValidator = updateModifierValidator;
        _confirmImportValidator = confirmImportValidator;
        _saveBrochureValidator = saveBrochureValidator;
        _qrDisplayModeValidator = qrDisplayModeValidator;
    }

    [HttpGet("categories")]
    [ProducesResponseType(typeof(IReadOnlyList<MenuCategoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MenuCategoryDto>>> GetCategories(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        return Ok(await _menuService.GetCategoriesAsync(tenantId, restaurantId, cancellationToken));
    }

    [HttpPost("categories")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuCategoryDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuCategoryDto>> CreateCategory(
        Guid tenantId,
        Guid restaurantId,
        [FromBody] CreateMenuCategoryRequest request,
        CancellationToken cancellationToken)
    {
        await _createCategoryValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _menuService.CreateCategoryAsync(tenantId, restaurantId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("categories/{categoryId:guid}")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuCategoryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuCategoryDto>> UpdateCategory(
        Guid tenantId,
        Guid restaurantId,
        Guid categoryId,
        [FromBody] UpdateMenuCategoryRequest request,
        CancellationToken cancellationToken)
    {
        await _updateCategoryValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _menuService.UpdateCategoryAsync(tenantId, restaurantId, categoryId, request, cancellationToken));
    }

    [HttpGet("items")]
    [ProducesResponseType(typeof(PagedResultDto<MenuItemSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<MenuItemSummaryDto>>> GetItems(
        Guid tenantId,
        Guid restaurantId,
        [FromQuery] string? search,
        [FromQuery] Guid? categoryId,
        [FromQuery] bool? isActive,
        [FromQuery] bool? isVegetarian,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _menuService.GetItemsAsync(
            tenantId,
            restaurantId,
            search,
            categoryId,
            isActive,
            isVegetarian,
            page,
            pageSize,
            cancellationToken));
    }

    [HttpGet("items/{itemId:guid}")]
    [ProducesResponseType(typeof(MenuItemDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuItemDetailDto>> GetItemDetail(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        return Ok(await _menuService.GetItemDetailAsync(tenantId, restaurantId, itemId, cancellationToken));
    }

    [HttpPost("items")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuItemDetailDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuItemDetailDto>> CreateItem(
        Guid tenantId,
        Guid restaurantId,
        [FromBody] CreateMenuItemRequest request,
        CancellationToken cancellationToken)
    {
        await _createItemValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _menuService.CreateItemAsync(tenantId, restaurantId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("items/{itemId:guid}")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuItemDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuItemDetailDto>> UpdateItem(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        [FromBody] UpdateMenuItemRequest request,
        CancellationToken cancellationToken)
    {
        await _updateItemValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _menuService.UpdateItemAsync(tenantId, restaurantId, itemId, request, cancellationToken));
    }

    [HttpDelete("items/{itemId:guid}")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeactivateItem(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        await _menuService.DeactivateItemAsync(tenantId, restaurantId, itemId, cancellationToken);
        return NoContent();
    }

    [HttpPost("items/{itemId:guid}/image")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType(typeof(MenuItemDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuItemDetailDto>> UploadItemImage(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var updated = await _menuService.UploadItemImageAsync(
            tenantId,
            restaurantId,
            itemId,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            cancellationToken);
        return Ok(updated);
    }

    [HttpPost("items/{itemId:guid}/variants")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuItemVariantDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuItemVariantDto>> AddVariant(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        [FromBody] CreateMenuItemVariantRequest request,
        CancellationToken cancellationToken)
    {
        await _createVariantValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _menuService.AddVariantAsync(tenantId, restaurantId, itemId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("items/{itemId:guid}/variants/{variantId:guid}")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuItemVariantDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuItemVariantDto>> UpdateVariant(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        Guid variantId,
        [FromBody] UpdateMenuItemVariantRequest request,
        CancellationToken cancellationToken)
    {
        await _updateVariantValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _menuService.UpdateVariantAsync(tenantId, restaurantId, itemId, variantId, request, cancellationToken));
    }

    [HttpDelete("items/{itemId:guid}/variants/{variantId:guid}")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeactivateVariant(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        Guid variantId,
        CancellationToken cancellationToken)
    {
        await _menuService.DeactivateVariantAsync(tenantId, restaurantId, itemId, variantId, cancellationToken);
        return NoContent();
    }

    [HttpPost("items/{itemId:guid}/modifier-groups")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuItemModifierGroupDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuItemModifierGroupDto>> AddModifierGroup(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        [FromBody] CreateModifierGroupRequest request,
        CancellationToken cancellationToken)
    {
        await _createGroupValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _menuService.AddModifierGroupAsync(tenantId, restaurantId, itemId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("items/{itemId:guid}/modifier-groups/{groupId:guid}")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuItemModifierGroupDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuItemModifierGroupDto>> UpdateModifierGroup(
        Guid tenantId,
        Guid restaurantId,
        Guid itemId,
        Guid groupId,
        [FromBody] UpdateModifierGroupRequest request,
        CancellationToken cancellationToken)
    {
        await _updateGroupValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _menuService.UpdateModifierGroupAsync(tenantId, restaurantId, itemId, groupId, request, cancellationToken));
    }

    [HttpPost("modifier-groups/{groupId:guid}/modifiers")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuItemModifierDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<MenuItemModifierDto>> AddModifier(
        Guid tenantId,
        Guid restaurantId,
        Guid groupId,
        [FromBody] CreateModifierRequest request,
        CancellationToken cancellationToken)
    {
        await _createModifierValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _menuService.AddModifierAsync(tenantId, restaurantId, groupId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("modifier-groups/{groupId:guid}/modifiers/{modifierId:guid}")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuItemModifierDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuItemModifierDto>> UpdateModifier(
        Guid tenantId,
        Guid restaurantId,
        Guid groupId,
        Guid modifierId,
        [FromBody] UpdateModifierRequest request,
        CancellationToken cancellationToken)
    {
        await _updateModifierValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _menuService.UpdateModifierAsync(tenantId, restaurantId, groupId, modifierId, request, cancellationToken));
    }

    [HttpPost("import/preview")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [ProducesResponseType(typeof(MenuImportPreviewResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuImportPreviewResponseDto>> PreviewImport(
        Guid tenantId,
        Guid restaurantId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var preview = await _importService.PreviewImportAsync(
            tenantId,
            restaurantId,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            cancellationToken);
        return Ok(preview);
    }

    [HttpPost("import/confirm")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(ConfirmMenuImportResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConfirmMenuImportResultDto>> ConfirmImport(
        Guid tenantId,
        Guid restaurantId,
        [FromBody] ConfirmMenuImportRequest request,
        CancellationToken cancellationToken)
    {
        await _confirmImportValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _importService.ConfirmImportAsync(tenantId, restaurantId, request, cancellationToken));
    }

    [HttpGet("brochure")]
    [ProducesResponseType(typeof(MenuBrochureDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuBrochureDto>> GetBrochure(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        return Ok(await _brochureService.GetBrochureAsync(tenantId, restaurantId, cancellationToken));
    }

    [HttpPut("brochure")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuBrochureDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuBrochureDto>> SaveBrochure(
        Guid tenantId,
        Guid restaurantId,
        [FromBody] SaveMenuBrochureRequest request,
        CancellationToken cancellationToken)
    {
        await _saveBrochureValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _brochureService.SaveDraftAsync(tenantId, restaurantId, request, cancellationToken));
    }

    [HttpPost("brochure/publish")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuBrochureDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuBrochureDto>> PublishBrochure(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        return Ok(await _brochureService.PublishAsync(tenantId, restaurantId, cancellationToken));
    }

    [HttpPost("brochure/asset")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [ProducesResponseType(typeof(MenuBrochureDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuBrochureDto>> UploadBrochureAsset(
        Guid tenantId,
        Guid restaurantId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        return Ok(await _brochureService.UploadAssetAsync(
            tenantId,
            restaurantId,
            stream,
            file.FileName,
            file.ContentType,
            file.Length,
            cancellationToken));
    }

    [HttpDelete("brochure/asset")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuBrochureDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuBrochureDto>> DeleteBrochureAsset(
        Guid tenantId,
        Guid restaurantId,
        CancellationToken cancellationToken)
    {
        return Ok(await _brochureService.DeleteAssetAsync(tenantId, restaurantId, cancellationToken));
    }

    [HttpPut("qr-display-mode")]
    [Authorize(Policy = AuthPolicies.TenantOwnerOnly)]
    [ProducesResponseType(typeof(MenuBrochureDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MenuBrochureDto>> UpdateQrDisplayMode(
        Guid tenantId,
        Guid restaurantId,
        [FromBody] UpdateQrDisplayModeRequest request,
        CancellationToken cancellationToken)
    {
        await _qrDisplayModeValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var mode = Enum.Parse<QrDisplayMode>(request.QrDisplayMode.Trim(), ignoreCase: true);
        return Ok(await _brochureService.UpdateQrDisplayModeAsync(tenantId, restaurantId, mode, cancellationToken));
    }
}
