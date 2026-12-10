using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantOrdering.API.Configuration;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Payments;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingPolicies.PublicOrdering)]
[Route("api/v{version:apiVersion}/public/orders/{orderId:guid}/payments")]
public sealed class PublicPaymentsController : ControllerBase
{
    private readonly IGuestPaymentService _paymentService;
    private readonly IValidator<CreateGuestPaymentIntentRequest> _createValidator;

    public PublicPaymentsController(
        IGuestPaymentService paymentService,
        IValidator<CreateGuestPaymentIntentRequest> createValidator)
    {
        _paymentService = paymentService;
        _createValidator = createValidator;
    }

    [HttpPost]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(PaymentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PaymentDto>> CreatePaymentIntent(
        Guid orderId,
        [FromBody] CreateGuestPaymentIntentRequest request,
        CancellationToken cancellationToken)
    {
        await _createValidator.ValidateAndThrowAppAsync(request, cancellationToken);

        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault() ?? string.Empty;
        var idempotencyKey = Request.Headers[PublicOrdersController.IdempotencyHeaderName].FirstOrDefault() ?? string.Empty;

        var result = await _paymentService.CreatePaymentIntentAsync(
            sessionToken,
            orderId,
            idempotencyKey,
            request,
            cancellationToken);

        return result.IsIdempotentReplay
            ? Ok(result.Payment)
            : StatusCode(StatusCodes.Status201Created, result.Payment);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PaymentDto>>> GetOrderPayments(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault() ?? string.Empty;
        return Ok(await _paymentService.GetSessionOrderPaymentsAsync(sessionToken, orderId, cancellationToken));
    }
}
