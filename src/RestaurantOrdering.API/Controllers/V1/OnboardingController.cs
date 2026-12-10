using Asp.Versioning;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Application.Common.Validation;
using RestaurantOrdering.Application.Features.Auth;
using RestaurantOrdering.Application.Features.Onboarding;

namespace RestaurantOrdering.API.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/onboarding")]
public sealed class OnboardingController : ControllerBase
{
    private readonly IOnboardingService _onboardingService;
    private readonly IValidator<RegisterTenantRequest> _validator;

    public OnboardingController(
        IOnboardingService onboardingService,
        IValidator<RegisterTenantRequest> validator)
    {
        _onboardingService = onboardingService;
        _validator = validator;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponseDto>> Register(
        [FromBody] RegisterTenantRequest request,
        CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAppAsync(request, cancellationToken);
        var response = await _onboardingService.RegisterTenantAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
