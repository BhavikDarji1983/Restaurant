using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantOrdering.API.Configuration;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.PublicSessions;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingPolicies.PublicOrdering)]
[Route("api/v{version:apiVersion}/public")]
public sealed class PublicQrSessionsController : ControllerBase
{
    public const string SessionHeaderName = "X-Guest-Session-Token";

    private readonly IPublicQrSessionService _sessionService;
    private readonly IValidator<ResolveQrRequest> _resolveValidator;

    public PublicQrSessionsController(
        IPublicQrSessionService sessionService,
        IValidator<ResolveQrRequest> resolveValidator)
    {
        _sessionService = sessionService;
        _resolveValidator = resolveValidator;
    }

    [HttpPost("qr/resolve")]
    [ProducesResponseType(typeof(QrResolveResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<QrResolveResponseDto>> ResolveQr(
        [FromBody] ResolveQrRequest request,
        CancellationToken cancellationToken)
    {
        await _resolveValidator.ValidateAndThrowAppAsync(request, cancellationToken);
        var resolved = await _sessionService.ResolveQrAsync(request, cancellationToken);
        return Ok(resolved);
    }

    [HttpGet("sessions/current")]
    [ProducesResponseType(typeof(GuestSessionInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<GuestSessionInfoDto>> GetCurrentSession(
        CancellationToken cancellationToken)
    {
        var rawToken = Request.Headers[SessionHeaderName].FirstOrDefault() ?? string.Empty;
        var session = await _sessionService.GetCurrentSessionAsync(rawToken, cancellationToken);
        return Ok(session);
    }

    [HttpPost("sessions/close")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CloseSession(CancellationToken cancellationToken)
    {
        var rawToken = Request.Headers[SessionHeaderName].FirstOrDefault() ?? string.Empty;
        await _sessionService.CloseSessionAsync(rawToken, cancellationToken);
        return NoContent();
    }
}
