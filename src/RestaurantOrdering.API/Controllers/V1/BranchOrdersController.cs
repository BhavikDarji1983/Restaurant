using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Security;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Orders;
using RestaurantOrdering.Application.Features.Tables;
using RestaurantOrdering.Domain.Ordering;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Policy = AuthPolicies.TenantMember)]
[Route("api/v{version:apiVersion}/tenants/{tenantId:guid}/branches/{branchId:guid}/orders")]
public sealed class BranchOrdersController : ControllerBase
{
    private readonly IBranchOrderService _orderService;
    private readonly IValidator<TransitionOrderStatusRequest> _transitionValidator;

    public BranchOrdersController(
        IBranchOrderService orderService,
        IValidator<TransitionOrderStatusRequest> transitionValidator)
    {
        _orderService = orderService;
        _transitionValidator = transitionValidator;
    }

    [HttpGet]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(PagedResultDto<OrderSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<OrderSummaryDto>>> GetOrders(
        Guid tenantId,
        Guid branchId,
        [FromQuery] OrderStatus? status,
        [FromQuery] string? search,
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        return Ok(await _orderService.GetBranchOrdersAsync(
            tenantId,
            branchId,
            status,
            search,
            fromUtc,
            toUtc,
            page,
            pageSize,
            cancellationToken));
    }

    [HttpGet("{orderId:guid}")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(OrderDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDetailDto>> GetOrderDetail(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        return Ok(await _orderService.GetBranchOrderDetailAsync(tenantId, branchId, orderId, cancellationToken));
    }

    [HttpGet("kitchen-queue")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(IReadOnlyList<OrderDetailDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OrderDetailDto>>> GetKitchenQueue(
        Guid tenantId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        return Ok(await _orderService.GetKitchenQueueAsync(tenantId, branchId, cancellationToken));
    }

    [HttpPost("{orderId:guid}/transition")]
    [Authorize(Policy = AuthPolicies.StaffOrAbove)]
    [ProducesResponseType(typeof(OrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderDetailDto>> TransitionStatus(
        Guid tenantId,
        Guid branchId,
        Guid orderId,
        [FromBody] TransitionOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        await _transitionValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        return Ok(await _orderService.TransitionOrderStatusAsync(
            tenantId,
            branchId,
            orderId,
            request,
            cancellationToken));
    }
}
