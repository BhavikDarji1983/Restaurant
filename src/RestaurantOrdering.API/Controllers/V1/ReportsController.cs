using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Security;
using RestaurantOrdering.Application.Features.Reporting;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = AuthPolicies.BranchManagerOrOwner)]
[Route("api/v{version:apiVersion}/tenants/{tenantId:guid}/reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportingService _reportingService;

    public ReportsController(IReportingService reportingService)
    {
        _reportingService = reportingService;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(OrderRevenueReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<OrderRevenueReportDto>> GetSummary(
        Guid tenantId,
        [FromQuery] Guid? branchId,
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        CancellationToken cancellationToken)
    {
        return Ok(await _reportingService.GetOrderRevenueReportAsync(
            tenantId,
            branchId,
            fromUtc,
            toUtc,
            cancellationToken));
    }

    [HttpGet("orders/export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportOrdersCsv(
        Guid tenantId,
        [FromQuery] Guid? branchId,
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        CancellationToken cancellationToken)
    {
        var export = await _reportingService.ExportOrdersCsvAsync(
            tenantId,
            branchId,
            fromUtc,
            toUtc,
            cancellationToken);

        return File(export.Content, export.ContentType, export.FileName);
    }
}
