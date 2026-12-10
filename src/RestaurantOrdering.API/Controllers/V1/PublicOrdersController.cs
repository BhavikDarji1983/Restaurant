using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantOrdering.API.Configuration;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Orders;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingPolicies.PublicOrdering)]
[Route("api/v{version:apiVersion}/public/orders")]
public sealed class PublicOrdersController : ControllerBase
{
    public const string IdempotencyHeaderName = "Idempotency-Key";

    private readonly IGuestOrderService _orderService;
    private readonly IValidator<SubmitOrderRequest> _submitValidator;
    private readonly IValidator<CancelOrderRequest> _cancelValidator;

    public PublicOrdersController(
        IGuestOrderService orderService,
        IValidator<SubmitOrderRequest> submitValidator,
        IValidator<CancelOrderRequest> cancelValidator)
    {
        _orderService = orderService;
        _submitValidator = submitValidator;
        _cancelValidator = cancelValidator;
    }

    [HttpPost]
    [ProducesResponseType(typeof(OrderDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(OrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDetailDto>> SubmitOrder(
        [FromBody] SubmitOrderRequest request,
        CancellationToken cancellationToken)
    {
        await _submitValidator.ValidateAndThrowAppAsync(request, cancellationToken);

        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault() ?? string.Empty;
        var idempotencyKey = Request.Headers[IdempotencyHeaderName].FirstOrDefault() ?? string.Empty;

        var result = await _orderService.SubmitOrderAsync(sessionToken, idempotencyKey, request, cancellationToken);
        return result.IsIdempotentReplay
            ? Ok(result.Order)
            : StatusCode(StatusCodes.Status201Created, result.Order);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<OrderSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OrderSummaryDto>>> GetOrders(
        CancellationToken cancellationToken)
    {
        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault() ?? string.Empty;
        return Ok(await _orderService.GetSessionOrdersAsync(sessionToken, cancellationToken));
    }

    [HttpGet("{orderId:guid}")]
    [ProducesResponseType(typeof(OrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDetailDto>> GetOrderDetail(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault() ?? string.Empty;
        return Ok(await _orderService.GetSessionOrderDetailAsync(sessionToken, orderId, cancellationToken));
    }

    [HttpPost("{orderId:guid}/cancel")]
    [ProducesResponseType(typeof(OrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderDetailDto>> CancelOrder(
        Guid orderId,
        [FromBody] CancelOrderRequest request,
        CancellationToken cancellationToken)
    {
        await _cancelValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault() ?? string.Empty;
        return Ok(await _orderService.CancelSessionOrderAsync(sessionToken, orderId, request, cancellationToken));
    }
}
