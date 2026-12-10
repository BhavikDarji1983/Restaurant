using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Security;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Tables;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = AuthPolicies.TenantMember)]
[Route("api/v{version:apiVersion}/tenants/{tenantId:guid}/branches/{branchId:guid}")]
public sealed class TablesController : ControllerBase
{
    private readonly ITableQrService _tableQrService;
    private readonly IValidator<CreateDiningAreaRequest> _createAreaValidator;
    private readonly IValidator<UpdateDiningAreaRequest> _updateAreaValidator;
    private readonly IValidator<CreateTableRequest> _createTableValidator;
    private readonly IValidator<UpdateTableRequest> _updateTableValidator;
    private readonly IValidator<GenerateQrTokenRequest> _generateQrValidator;

    public TablesController(
        ITableQrService tableQrService,
        IValidator<CreateDiningAreaRequest> createAreaValidator,
        IValidator<UpdateDiningAreaRequest> updateAreaValidator,
        IValidator<CreateTableRequest> createTableValidator,
        IValidator<UpdateTableRequest> updateTableValidator,
        IValidator<GenerateQrTokenRequest> generateQrValidator)
    {
        _tableQrService = tableQrService;
        _createAreaValidator = createAreaValidator;
        _updateAreaValidator = updateAreaValidator;
        _createTableValidator = createTableValidator;
        _updateTableValidator = updateTableValidator;
        _generateQrValidator = generateQrValidator;
    }

    [HttpGet("areas")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(IReadOnlyList<DiningAreaDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DiningAreaDto>>> GetAreas(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        var areas = await _tableQrService.GetDiningAreasAsync(tenantId, branchId, cancellationToken);
        return Ok(areas);
    }

    [HttpPost("areas")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(DiningAreaDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<DiningAreaDto>> CreateArea(
        Guid tenantId,
        Guid branchId,
        [FromBody] CreateDiningAreaRequest request,
        CancellationToken cancellationToken)
    {
        await _createAreaValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _tableQrService.CreateDiningAreaAsync(tenantId, branchId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("areas/{areaId:guid}")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(DiningAreaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DiningAreaDto>> UpdateArea(
        Guid tenantId,
        Guid branchId,
        Guid areaId,
        [FromBody] UpdateDiningAreaRequest request,
        CancellationToken cancellationToken)
    {
        await _updateAreaValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var updated = await _tableQrService.UpdateDiningAreaAsync(tenantId, branchId, areaId, request, cancellationToken);
        return Ok(updated);
    }

    [HttpGet("tables")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(PagedResultDto<RestaurantTableDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<RestaurantTableDto>>> GetTables(
        Guid tenantId,
        Guid branchId,
        [FromQuery] string? search,
        [FromQuery] Guid? areaId,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var result = await _tableQrService.GetTablesAsync(
            tenantId,
            branchId,
            search,
            areaId,
            isActive,
            page,
            pageSize,
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("tables")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(RestaurantTableDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<RestaurantTableDto>> CreateTable(
        Guid tenantId,
        Guid branchId,
        [FromBody] CreateTableRequest request,
        CancellationToken cancellationToken)
    {
        await _createTableValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var created = await _tableQrService.CreateTableAsync(tenantId, branchId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("tables/{tableId:guid}")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(RestaurantTableDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RestaurantTableDto>> UpdateTable(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        [FromBody] UpdateTableRequest request,
        CancellationToken cancellationToken)
    {
        await _updateTableValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var updated = await _tableQrService.UpdateTableAsync(tenantId, branchId, tableId, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("tables/{tableId:guid}")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeactivateTable(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        CancellationToken cancellationToken)
    {
        await _tableQrService.DeactivateTableAsync(tenantId, branchId, tableId, cancellationToken);
        return NoContent();
    }

    [HttpGet("tables/{tableId:guid}/qr-tokens")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(IReadOnlyList<QrTokenSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<QrTokenSummaryDto>>> GetQrTokens(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        CancellationToken cancellationToken)
    {
        var tokens = await _tableQrService.GetQrTokensAsync(tenantId, branchId, tableId, cancellationToken);
        return Ok(tokens);
    }

    [HttpPost("tables/{tableId:guid}/qr-tokens")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(typeof(GeneratedQrTokenDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<GeneratedQrTokenDto>> GenerateQrToken(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        [FromBody] GenerateQrTokenRequest request,
        CancellationToken cancellationToken)
    {
        await _generateQrValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var generated = await _tableQrService.GenerateQrTokenAsync(tenantId, branchId, tableId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, generated);
    }

    [HttpPost("tables/{tableId:guid}/qr-tokens/{tokenId:guid}/revoke")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeQrToken(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        Guid tokenId,
        CancellationToken cancellationToken)
    {
        await _tableQrService.RevokeQrTokenAsync(tenantId, branchId, tableId, tokenId, cancellationToken);
        return NoContent();
    }

    [HttpPost("tables/{tableId:guid}/qr-tokens/export-svg")]
    [Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
    [Produces("image/svg+xml")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportQrSvg(
        Guid tenantId,
        Guid branchId,
        Guid tableId,
        CancellationToken cancellationToken)
    {
        var svg = await _tableQrService.RotateAndExportSvgAsync(tenantId, branchId, tableId, cancellationToken);
        return Content(svg, "image/svg+xml; charset=utf-8");
    }
}
