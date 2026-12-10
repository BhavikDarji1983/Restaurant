using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantOrdering.API.Configuration;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.PublicOrdering;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingPolicies.PublicOrdering)]
[Route("api/v{version:apiVersion}/public/cart")]
public sealed class PublicCartController : ControllerBase
{
    private readonly ICartValidationService _cartValidationService;
    private readonly IValidator<ValidateCartRequest> _validator;

    public PublicCartController(
        ICartValidationService cartValidationService,
        IValidator<ValidateCartRequest> validator)
    {
        _cartValidationService = cartValidationService;
        _validator = validator;
    }

    [HttpPost("validate")]
    [ProducesResponseType(typeof(ValidatedCartResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ValidatedCartResponseDto>> ValidateCart(
        [FromBody] ValidateCartRequest request,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAppAsync(request, cancellationToken);
        var sessionToken = Request.Headers[PublicQrSessionsController.SessionHeaderName].FirstOrDefault()
            ?? string.Empty;

        var result = await _cartValidationService.ValidateCartAsync(sessionToken, request, cancellationToken);
        return Ok(result);
    }
}
